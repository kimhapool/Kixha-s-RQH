using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Kixha
{
    public sealed partial class Plugin
    {
        bool nativeLinks;

        // A linked card is an effect, not a second pick. Use the installed game's
        // application routine on a private donor, leaving the original method alone.
        void PrepareNativeLinks()
        {
            try
            {
                Harmony.ReversePatch(
                    AccessTools.Method(typeof(ApplyCardStats), "ApplyStats"),
                    new HarmonyMethod(typeof(Plugin), nameof(ApplyOriginalStats)),
                    AccessTools.Method(typeof(Plugin), nameof(EffectInstructions)),
                    null
                );
                nativeLinks = true;
                Logger.LogInfo("Original card links ready");
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Using component-based stock effects: " + ex);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ApplyOriginalStats(ApplyCardStats donor) =>
            throw new InvalidOperationException("Original effect binding failed");

        static IEnumerable<CodeInstruction> EffectInstructions(
            IEnumerable<CodeInstruction> instructions
        )
        {
            int slots = 0,
                revives = 0;
            foreach (var op in instructions)
            {
                if (
                    op.operand is MethodInfo method
                    && (op.opcode == OpCodes.Callvirt || op.opcode == OpCodes.Call)
                )
                {
                    bool add =
                        method.DeclaringType == typeof(List<CardInfo>) && method.Name == "Add";
                    bool revive =
                        method.DeclaringType == typeof(HealthHandler) && method.Name == "Revive";
                    if (add || revive)
                    {
                        if (method.IsStatic || method.ReturnType != typeof(void))
                            throw new NotSupportedException(method.Name);
                        if (add)
                            slots++;
                        else
                            revives++;
                        op.opcode = OpCodes.Pop;
                        op.operand = null;
                        yield return op;
                        foreach (var arg in method.GetParameters())
                            yield return new CodeInstruction(OpCodes.Pop);
                        continue;
                    }
                }
                yield return op;
            }
            if (slots != 1 || revives != 1)
                throw new NotSupportedException("Unexpected card application layout");
        }

        void ApplyOriginal(Component stockCard, Player owner)
        {
            var donor = Instantiate(stockCard.gameObject, root.transform, false);
            try
            {
                var stats = donor.GetComponent<ApplyCardStats>()
                    ?? donor.AddComponent<ApplyCardStats>();
                Put(stats, "playerToUpgrade", owner);
                Put(stats, "myGunStats", donor.GetComponent<Gun>());
                Put(stats, "myPlayerStats", donor.GetComponent<CharacterStatModifiers>());
                Put(stats, "myBlock", donor.GetComponentInChildren<Block>(true));
                Put(stats, "cardAudio", donor.GetComponent<CardAudioModifier>());
                var d = owner.data;
                float before = d.maxHealth,
                    hp = d.health;
                ApplyOriginalStats(stats);
                // Preserve the fraction of health on delayed triggers. Never revive.
                if (before > 0 && hp > 0 && d.maxHealth != before)
                    d.health = hp * d.maxHealth / before;
            }
            finally
            {
                Destroy(donor);
            }
        }
    }
}
