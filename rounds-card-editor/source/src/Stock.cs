using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Kixha
{
    public sealed partial class Plugin
    {
        // Stable feature indices. A pack cannot supply a member name, type, or prefab.
        static readonly string[] FeatureKeys =
        {
            "objectsToSpawn",
            "objectsToSpawn",
            "AddObjectToPlayer",
            "projectiles",
            "unblockable",
            "ignoreWalls",
            "useCharge",
            "lockGunToDefault",
            "dontAllowAutoFire",
            "refreshOnDamage",
            "automaticReload",
            "autoBlock",
            "projectileColor",
        };

        static string Family(int i) =>
            i == 1 || i == 11 ? "Block"
            : i == 2 || i == 9 || i == 10 ? "CharacterStatModifiers"
            : "Gun";

        static void CollectFeatures(Component card, Original item)
        {
            for (int i = 0; i < FeatureKeys.Length; i++)
            {
                var v = Get(Part(card, Family(i)), FeatureKeys[i]);
                if (
                    v is ICollection items ? items.Count > 0
                    : v is bool flag ? flag != (i == 10)
                    : v is Color color ? color != Color.black
                    : v is UnityEngine.Object o && o
                )
                    item.Features.Add(i);
            }
        }

        static Component SourceCard(string id) =>
            self.stock.Cast<Component>().First(c => c && Key(c.gameObject) == id);

        static object FeatureValue(Component source, int i) =>
            Get(Part(source, Family(i)), FeatureKeys[i]);

        static void BindStock(Component target, Design d, Dictionary<int, float> values)
        {
            var original = self.ui.Library.First(o => o.Id == d.Source);
            var source = SourceCard(d.Source);
            var enabled = new HashSet<int>(
                d.Code.Initial()
                    .Where(n => n.Kind == Op.Native || n.Kind == Op.Bundle)
                    .Select(n => n.Code)
            );
            foreach (var p in original.Values)
            {
                var st = Stat.All[p.Key];
                if (
                    !values.ContainsKey(p.Key)
                    && (p.Value != st.Default || d.Id != d.Source && Part(target, st.Group))
                )
                    values[p.Key] = st.Default;
            }
            foreach (int i in original.Features)
            {
                var part = Part(target, Family(i)) ?? target.gameObject.AddComponent(Ty(Family(i)));
                var v = Configured(d, source, i);
                bool use = enabled.Contains(i);
                if (v is Array array)
                    v = use
                        ? (Array)array.Clone()
                        : Array.CreateInstance(array.GetType().GetElementType(), 0);
                else if (v is IList list)
                {
                    var copy = (IList)Activator.CreateInstance(v.GetType());
                    if (use)
                        foreach (var x in list)
                            copy.Add(x);
                    v = copy;
                }
                else if (!use)
                {
                    if (v is bool)
                        v = i == 10;
                    else if (v is Color)
                        v = Color.black;
                    else
                        v = null;
                }
                Put(part, FeatureKeys[i], v);
            }
        }

        // Resolve only the installed, immutable stock template. No secondary card pick,
        // slot in currentCards, revival or recursive invocation of a pack edit.
        void ApplyStockCall(Effects group, Node call)
        {
            var item = ui.Library.First(o => o.Id == call.StockId);
            var source = SourceCard(item.Id);
            if (
                call.Code == 0
                && nativeLinks
                && group.Player is Player player
                && group.Gun
                && group.Stats
                && group.Data
            )
            {
                ApplyOriginal(source, player);
                return;
            }
            var gun = Part(source, "Gun");
            bool copiedGun = call.Code == 0 && gun && group.Gun;
            if (copiedGun)
            {
                // ROUNDS mutates stack counters on gun effects. Keep source prefabs pristine.
                var instance = Instantiate(source.gameObject, root.transform, false);
                try
                {
                    var donor = instance.GetComponent(Ty("Gun"));
                    AccessTools
                        .Method(Ty("ApplyCardStats"), "CopyGunStats")
                        .Invoke(null, new object[] { donor, group.Gun });
                }
                finally
                {
                    Destroy(instance);
                }
            }
            if (call.Code != 1)
            {
                foreach (var pair in item.Values)
                {
                    var st = Stat.All[pair.Key];
                    if (pair.Value == st.Default)
                        continue;
                    if (
                        copiedGun
                        && st.Group == "Gun"
                        && st.Key != "ammo"
                        && st.Key != "ammoReg"
                        && st.Key != "reloadTime"
                        && st.Key != "reloadTimeAdd"
                        && st.Key != "forceSpecificAttackSpeed"
                    )
                        continue;
                    float hp = st.Key == "health" ? AccessStat(group, Flow.Health) : 0;
                    ModifyRuntime(group, pair.Key, pair.Value);
                    if (hp > 0)
                        AccessStat(group, Flow.Health, hp * pair.Value);
                }
            }
            if (call.Code != 2)
            {
                foreach (var i in item.Features)
                {
                    if (copiedGun && (i == 0 || i == 4 || i == 5 || i == 6 || i == 8 || i == 12))
                        continue;
                    AttachRuntime(group, item.Template, i, true);
                }
            }
            if (group.Stats)
                AccessTools.Method(group.Stats.GetType(), "WasUpdated")?.Invoke(group.Stats, null);
        }

        static void AttachRuntime(Effects group, Design d, int i, bool original = false)
        {
            var part =
                Family(i) == "Gun" ? group.Gun
                : Family(i) == "Block" ? group.Block
                : group.Stats;
            if (!part)
                return;
            var value = original
                ? FeatureValue(SourceCard(d.Source), i)
                : Configured(d, SourceCard(d.Source), i);
            var key = FeatureKeys[i];
            if (i == 2)
            {
                var t = group.Player.transform;
                ((IList)Get(part, "objectsAddedToPlayer")).Add(
                    Instantiate((GameObject)value, t.position, t.rotation, t)
                );
            }
            else if (i == 1)
            {
                var list = (IList)Get(part, key);
                foreach (var obj in (IList)value)
                    list.Add(obj);
            }
            else if (i == 0)
            {
                var from = (Array)value;
                var to = (Array)Get(part, key);
                var joined = Array.CreateInstance(
                    from.GetType().GetElementType(),
                    from.Length + to.Length
                );
                to.CopyTo(joined, 0);
                for (int j = 0; j < from.Length; j++)
                {
                    var entry = from.GetValue(j);
                    joined.SetValue(
                        entry == null
                            ? null
                            : typeof(object)
                                .GetMethod(
                                    "MemberwiseClone",
                                    System.Reflection.BindingFlags.Instance
                                        | System.Reflection.BindingFlags.NonPublic
                                )
                                .Invoke(entry, null),
                        to.Length + j
                    );
                }
                Put(part, key, joined);
            }
            else
                Put(part, key, value is Array a ? a.Clone() : value);
        }

        // Negative health raises a negative base to fractional powers in ConfigureMassAndSize.
        static float SafeStat(string key, float value) =>
            key == "health" || key == "maxHealth" || key == "sizeMultiplier"
                ? Math.Max(.001f, Math.Abs(value))
                : value;

        static void ModifyRuntime(Effects g, int id, float amount) =>
            AccessStat(g, id, amount, false);

        static float AccessStat(Effects g, int id, float? change = null, bool absolute = true)
        {
            if (id == Flow.Health)
            {
                if (!g.Data)
                    return 0;
                if (change.HasValue)
                    Put(g.Data, "health", Mathf.Clamp(change.Value, .001f, 100000));
                return Convert.ToSingle(Get(g.Data, "health"));
            }
            float amount = change ?? 0;
            var st = Stat.All[id];
            var target =
                st.Group == "Gun" ? g.Gun
                : st.Group == "Block" ? g.Block
                : g.Stats;
            string k = st.Key;
            switch (k)
            {
                case "health":
                    target = g.Data;
                    k = "maxHealth";
                    break;
                case "numberOfJumps":
                    target = g.Data;
                    k = "jumps";
                    break;
                case "gravity":
                    if (st.Group != "Gun")
                    {
                        target = Part(g.Player, "Gravity");
                        k = "gravityForce";
                    }
                    break;
                case "regen":
                    target = g.Health;
                    k = "regeneration";
                    break;
                case "ammo":
                    target = g.Ammo;
                    k = "maxAmmo";
                    break;
                case "ammoReg":
                case "reloadTimeAdd":
                    target = g.Ammo;
                    break;
                case "reloadTime":
                    target = g.Ammo;
                    k = "reloadTimeMultiplier";
                    break;
                case "recoilMuiltiplier":
                    k = "bodyRecoil";
                    break;
                case "forceSpecificAttackSpeed":
                    k = "defaultCooldown";
                    break;
            }
            if (!target)
                return 0;
            var current = Get(target, k);
            if (current == null)
                return 0;
            float value = Convert.ToSingle(current);
            if (!change.HasValue)
                return value;
            value =
                absolute ? amount
                : st.Multiply ? value * amount
                : k == "destroyBulletAfter" || k == "defaultCooldown" ? amount
                : value + amount;
            float top =
                k == "maxAmmo" ? 90
                : k == "numberOfProjectiles" || k == "bursts" || k == "additionalBlocks" ? 100
                : 100000;
            value = SafeStat(k, Mathf.Clamp(value, k == "maxAmmo" ? 1 : -100000, top));
            if (current is int)
                Put(target, k, Mathf.RoundToInt(value));
            else
                Put(target, k, value);
            if (k == "maxHealth" || k == "sizeMultiplier")
                AccessTools.Method(g.Stats.GetType(), "ConfigureMassAndSize").Invoke(g.Stats, null);
            return value;
        }

        void PatchSignedStats()
        {
            patch.Patch(
                AccessTools.Method(Ty("Gun"), "getShootRotation"),
                prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeAim)),
                finalizer: new HarmonyMethod(typeof(Plugin), nameof(AfterAim))
            );
            patch.Patch(
                AccessTools.Method(Ty("ApplyCardStats"), "CopyGunStats"),
                prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeDamage)),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterDamage))
            );
        }

        // Spread depends on the magnitude. Restore the sign before the projectile receives its force.
        static void BeforeAim(ref float ___projectileSpeed, out float __state)
        {
            __state = ___projectileSpeed;
            ___projectileSpeed = Math.Abs(__state);
        }

        static void AfterAim(ref float ___projectileSpeed, float __state)
        {
            ___projectileSpeed = __state;
        }

        static void BeforeDamage(Component __0, Component __1, out float? __state)
        {
            float value = (float)Get(__0, "damage"),
                current = (float)Get(__1, "damage");
            __state = value < 0 || current < 0 ? (float?)(value * current) : null;
        }

        static void AfterDamage(Component __1, float? __state)
        {
            if (__state.HasValue)
                Put(__1, "damage", __state.Value);
        }
    }
}
