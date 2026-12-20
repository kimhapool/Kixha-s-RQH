using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kixha
{
    [BepInPlugin("dev.kixha.roundscardedit", "Card Editor", "0.4.0")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        static Plugin self;
        readonly Studio ui = new Studio();
        readonly Harmony patch = new Harmony("dev.kixha.roundscardedit");
        readonly Dictionary<string, Design> custom = new Dictionary<string, Design>();
        readonly Dictionary<string, Design> edits = new Dictionary<string, Design>();
        readonly Dictionary<string, string> strings = new Dictionary<string, string>();
        readonly List<Component> created = new List<Component>();
        Gallery gallery = new Gallery();
        Component choice;
        GameObject root,
            menu;
        bool drainingInput;
        int closedFrame;
        Pack active = new Pack();
        Array stock;
        IDictionary pool;
        string path;
        bool open,
            ready;
        int sceneId;
        static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

        static Type Ty(string name)
        {
            if (!types.TryGetValue(name, out var t))
                types[name] = t = Type.GetType(name + ", Assembly-CSharp", false)
                    ?? AccessTools.TypeByName(name)
                    ?? throw new TypeLoadException(name);
            return t;
        }

        const BindingFlags Members =
            BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.Static
            | BindingFlags.Instance
            | BindingFlags.FlattenHierarchy;

        static object Get(object instance, string name)
        {
            if (instance == null)
                return null;
            Type t = instance as Type ?? instance.GetType();
            object target = instance is Type ? null : instance;
            var f = t.GetField(name, Members);
            if (f != null)
                return f.GetValue(target);
            return t.GetProperty(name, Members)?.GetValue(target, null);
        }

        static void Put(object obj, string name, object value)
        {
            var t = obj.GetType();
            var f = AccessTools.Field(t, name);
            if (f != null)
            {
                f.SetValue(obj, value);
                return;
            }
            var p = AccessTools.Property(t, name);
            if (p == null)
                throw new MissingMemberException(t.Name, name);
            p.SetValue(obj, value, null);
        }

        static Component Part(Component obj, string name) => obj.GetComponent(Ty(name));

        static string Key(GameObject go) => go.name.Replace("(Clone)", "").Trim();

        void Hook(string type, string name, string method, bool before = false)
        {
            var orig = AccessTools.Method(Ty(type), name)
                ?? throw new MissingMethodException(type, name);
            var h = new HarmonyMethod(typeof(Plugin), method);
            patch.Patch(orig, prefix: before ? h : null, postfix: before ? null : h);
        }

        void Awake()
        {
            self = this;
            path = Path.Combine(Paths.ConfigPath, "Kixha.Active.cardpack");
            ui.Apply = p => Install(p, true);
            ui.Close = Leave;
            ui.Data = new Pack();
            try
            {
                patch.Patch(
                    Ty("CardChoice").GetMethod("GetRandomCard", Members)
                        ?? Ty("CardChoice").GetMethod("GetRanomCard", Members)
                        ?? throw new MissingMethodException("CardChoice", "GetRanomCard"),
                    prefix: new HarmonyMethod(typeof(Plugin), nameof(Draw)),
                    finalizer: new HarmonyMethod(typeof(Plugin), nameof(Restore))
                );
                Hook("CardChoice", "GetCardPath", nameof(CardPath), true);
                Hook("CardInfo", "Awake", nameof(Prepare), true);
                Hook("CardInfo", "Awake", nameof(LocalFont));
                Hook("ApplyCardStats", "ApplyStats", nameof(Obtained));
                PatchSignedStats();
                Hook("Gun", "BulletInit", nameof(ProjectileCreated));
                Hook("ProjectileHit", "RPCA_DoHit", nameof(ProjectileImpact), true);
                Hook("Player", "FullReset", nameof(ResetPlayer), true);
                Hook(
                    "Block",
                    Ty("Block").GetMethod("OnBlock", Members) != null ? "OnBlock" : "RPCA_DoBlock",
                    nameof(Event)
                );
                Hook("CharacterStatModifiers", "DealtDamage", nameof(Event));
                Hook("CharacterStatModifiers", "WasDealtDamage", nameof(Event));
                Hook("CharacterStatModifiers", "OnReload", nameof(Event));
                Hook("Gun", "DoAttack", nameof(Event));
                if (Ty("CardInfo").GetMethod("get_CardName", Members) != null)
                    Hook("CardInfo", "get_CardName", nameof(Title), true);
                var loc = Type.GetType("UILocalizedString, Assembly-CSharp", false);
                if (loc != null && AccessTools.Method(loc, "SetReference") != null)
                    Hook("UILocalizedString", "SetReference", nameof(Translate), true);
                // Old Unity keeps processing the cached input module even when disabled.
                patch.Patch(
                    AccessTools.Method(typeof(EventSystem), "Update"),
                    prefix: new HarmonyMethod(typeof(Plugin), nameof(AllowInput))
                );
                patch.Patch(
                    AccessTools.Method(typeof(EventSystem), "RaycastAll"),
                    prefix: new HarmonyMethod(typeof(Plugin), nameof(AllowRaycast))
                );
                foreach (
                    var type in new[]
                    {
                        "GoBack",
                        "MenuControllerHandler",
                        "EscapeMenuHandler",
                        "SkipIntro",
                    }
                )
                    Hook(type, "Update", nameof(AllowInput), true);
                ready = true;
            }
            catch (Exception e)
            {
                patch.UnpatchSelf();
                Logger.LogError(e);
                return;
            }
            if (File.Exists(path))
                try
                {
                    active = Pack.Load(path);
                }
                catch (Exception e)
                {
                    Logger.LogWarning(e);
                }
            ui.Data = active.Copy();
            Logger.LogInfo("Card Editor initialized");
        }

        static bool AllowInput() => !self || (!self.open && !self.drainingInput);

        static bool AllowRaycast(PointerEventData __0, List<RaycastResult> __1)
        {
            if (
                AllowInput()
                && !(
                    self
                    && self.menu
                    && self.menu.activeInHierarchy
                    && self.choice
                    && Studio.OverLauncher(__0.position)
                )
            )
                return true;
            __1.Clear();
            return false;
        }

        void LateUpdate()
        {
            // Discard the closing click / Escape including its release frame.
            if (drainingInput && Time.frameCount > closedFrame && !Input.anyKey)
                drainingInput = false;
        }

        void Leave()
        {
            if (!open)
                return;
            open = false;
            drainingInput = true;
            closedFrame = Time.frameCount;
            Logger.LogInfo("Closed Card Editor");
            Input.imeCompositionMode = priorIME;
        }

        IMECompositionMode priorIME;

        void Enter()
        {
            if (open)
                return;
            drainingInput = false;
            priorIME = Input.imeCompositionMode;
            Input.imeCompositionMode = IMECompositionMode.On;
            open = true;
            Logger.LogInfo("Opened Card Editor");
            ui.Page = 0;
        }

        void Update()
        {
            if (!ready)
                return;
            if (open && (!menu || !menu.activeInHierarchy))
                Leave();
            if (menu && menu.activeInHierarchy && Input.GetKeyDown(KeyCode.F8) && !open)
                Enter();
            if (open)
                ui.TickPreview(Time.unscaledDeltaTime);
            if (players.Count != 0)
                TickPlayers(Convert.ToSingle(Get(Ty("TimeHandler"), "deltaTime")));
            if (Time.frameCount % 20 != 0)
                return;
            try
            {
                var scene = Get(Ty("CardChoice"), "instance") as Component;
                if (!scene)
                    return;
                if (scene.GetInstanceID() != sceneId || choice != scene)
                {
                    var cards = Get(scene, "cards") as Array;
                    if (cards == null || cards.Length == 0)
                        return;
                    choice = scene;
                    stock = cards;
                    sceneId = scene.GetInstanceID();
                    ReadLibrary();
                    UpgradeSources(ui.Data, ui.Library);
                    Install(active, false);
                }
                if (!menu)
                {
                    var handler = Get(Ty("MainMenuHandler"), "instance") as Component;
                    if (handler)
                        menu = handler.transform.Find("Canvas/ListSelector/Main/Group")?.gameObject
                            ?? (Get(handler, "MainMenu") as Component)
                                ?.transform.GetChild(0)
                                .gameObject;
                    if (!menu)
                        menu = GameObject.Find(
                            "Game/UI/UI_MainMenu/Canvas/ListSelector/Main/Group"
                        );
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex);
                ui.Error(ex);
            }
        }

        void OnGUI()
        {
            if (!ready)
                return;
            if (open)
            {
                ui.Draw();
                return;
            }
            if (!menu || !menu.activeInHierarchy || !choice)
                return;
            if (ui.Launcher())
                Enter();
        }

        void OnDestroy()
        {
            if (open)
                Leave();
            ui.Dispose();
            patch.UnpatchSelf();
            gallery.Clear();
            if (root)
                Destroy(root);
        }

        void ReadLibrary()
        {
            ui.Library.Clear();
            foreach (Component card in stock)
            {
                if (!card || card.name.StartsWith("__"))
                    continue;
                string title = null;
                try
                {
                    title = (Get(card, "cardName") ?? Get(card, "CardName")) as string;
                }
                catch (Exception) { }
                if (string.IsNullOrWhiteSpace(title) || title.Length > 48 || title.Contains("<"))
                    title = card.name;
                var item = new Original { Title = title, Id = Key(card.gameObject) };
                for (int i = 0; i < Stat.All.Length; i++)
                {
                    var st = Stat.All[i];
                    var component = Part(card, st.Group);
                    if (!component)
                        continue;
                    var val = Get(component, st.Key);
                    if (val is float || val is int)
                        item.Values[i] = Convert.ToSingle(val);
                }
                item.Rarity = Convert.ToInt32(Get(card, "rarity"));
                CollectFeatures(card, item);
                item.Capture();
                ExpandStock(card, item);
                ui.Library.Add(item);
            }
            try
            {
                string file = Path.Combine(Paths.ConfigPath, "Kixha.Stock.0.4.0.cardpack");
                if (!File.Exists(file))
                    File.WriteAllBytes(
                        file,
                        new Pack
                        {
                            Title = "기본 카드",
                            Custom = 0,
                            Edits = ui.Library.Select(o => o.Template).ToList(),
                        }.Encode()
                    );
            }
            catch (Exception e)
            {
                Logger.LogWarning(e);
            }
        }

        static void WriteValues(Component card, Design d)
        {
            var values = d.Values();
            if (d.Source != "")
                BindStock(card, d, values);
            foreach (var pair in values)
            {
                var st = Stat.All[pair.Key];
                var part = Part(card, st.Group);
                if (!part)
                    part = card.gameObject.AddComponent(Ty(st.Group));
                var original = Get(part, st.Key);
                if (original is float)
                    Put(part, st.Key, SafeStat(st.Key, pair.Value));
                else if (original is int)
                    Put(part, st.Key, Mathf.RoundToInt(pair.Value));
                else
                    throw new MissingFieldException(st.Group, st.Key);
            }
        }

        static object Localized(string key)
        {
            var t = Ty("UnityEngine.Localization.LocalizedString");
            var ctor = t.GetConstructors()
                .First(c =>
                    c.GetParameters().Length == 2
                    && (
                        c.GetParameters()[0].ParameterType.Name == "TableReference"
                        || c.GetParameters()[0].ParameterType == typeof(string)
                    )
                );
            var args = ctor.GetParameters();
            Func<int, string, object> reference = (i, s) =>
            {
                var type = args[i].ParameterType;
                return type == typeof(string)
                    ? (object)s
                    : AccessTools
                        .Method(type, "op_Implicit", new[] { typeof(string) })
                        .Invoke(null, new object[] { s });
            };
            return ctor.Invoke(new[] { reference(0, "StringTableCards"), reference(1, key) });
        }

        static void SetText(
            Component card,
            string field,
            string legacy,
            string key,
            string value,
            Dictionary<string, string> map
        )
        {
            if (card.GetType().GetField(field, Members) != null)
            {
                map[key] = value;
                Put(card, field, Localized(key));
            }
            else
                Put(card, legacy, value);
        }

        static void Describe(
            Component info,
            Design d,
            string id,
            Dictionary<string, string> map,
            bool isNew
        )
        {
            if (isNew)
                SetText(info, "m_localizedCardName", "cardName", id + "_name", d.Title, map);
            var values = d.Values();
            if (!isNew && d.Source == "")
            {
                var original = self.ui.Library.Find(o => o.Id == d.Id);
                if (original != null)
                    foreach (var item in original.Values)
                        if (
                            !values.ContainsKey(item.Key)
                            && Math.Abs(item.Value - Stat.All[item.Key].Default) > .0001f
                        )
                            values.Add(item.Key, item.Value);
            }
            var lines = values
                .Select(pair => Stat.All[pair.Key].Name + " " + Stat.All[pair.Key].Show(pair.Value))
                .Concat(
                    d.Code?.Initial()
                        .Where(b => b.Kind == Op.Native || b.Kind == Op.Bundle)
                        .Select(b => Flow.NativeNames[b.Code])
                        ?? Enumerable.Empty<string>()
                )
                .Concat(
                    d.Code != null
                        ? d.Code.Summaries()
                        : d.Steps.Where(s => s.When != 0).Select(s => s.Summary)
                )
                .ToList();
            string desc =
                (!string.IsNullOrEmpty(d.Text) ? d.Text + "\n" : "")
                + string.Join("\n", lines.Take(5));
            if (lines.Count > 5)
                desc += "\n+ " + (lines.Count - 5);
            SetText(info, "m_localizedCardDescription", "cardDestription", id + "_desc", desc, map);
            Put(info, "cardStats", Array.CreateInstance(Ty("CardInfoStat"), 0));
        }

        Component Build(Design d, GameObject parent, Gallery art, Dictionary<string, string> map)
        {
            var template = Resources.Load<GameObject>("0 Cards/0. PlainCard");
            if (!template)
                throw new InvalidOperationException("PlainCard를 찾을 수 없습니다.");
            var go = Instantiate(template, parent.transform, false);
            go.name = "__Kixha__" + d.Id;
            var info = go.GetComponent(Ty("CardInfo"));
            foreach (
                string name in new[] { "Gun", "CharacterStatModifiers", "Block", "ApplyCardStats" }
            )
                if (!Part(info, name))
                    go.AddComponent(Ty(name));
            Put(info, "allowMultiple", true);
            Put(info, "sourceCard", info);
            Put(info, "rarity", Enum.ToObject(Get(info, "rarity").GetType(), d.Rarity));
            WriteValues(info, d);
            Describe(info, d, go.name, map, true);
            var graphic = new GameObject(
                go.name + "_Art",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(RawImage),
                typeof(AspectRatioFitter)
            );
            graphic.transform.SetParent(parent.transform, false);
            var image = graphic.GetComponent<RawImage>();
            image.texture = art.Get(d);
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(730, 730);
            var fit = graphic.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)image.texture.width / image.texture.height;
            Put(info, "cardArt", graphic);
            return info;
        }

        void Install(Pack next, bool persist)
        {
            UpgradeSources(next, ui.Library);
            var bytes = next.EditorBytes();
            if (!choice || stock == null)
                throw new InvalidOperationException("카드 목록을 준비 중입니다.");
            // Old ROUNDS matches cards by title when checking duplicates during a pick.
            if (Ty("CardInfo").GetField("cardName", Members) != null)
            {
                var names = new HashSet<string>(
                    ui.Library.Select(o => o.Title),
                    StringComparer.OrdinalIgnoreCase
                );
                foreach (var c in next.Cards)
                    if (!names.Add(c.Title.Trim()))
                        throw new InvalidOperationException(
                            "중복된 카드 이름을 변경하세요   " + c.Title
                        );
            }
            foreach (var d in next.Edits)
            {
                var src = ui.Library.Find(o => o.Id == d.Id);
                if (src == null || d.Steps.Any(s => !src.Values.ContainsKey(s.Id)))
                    throw new InvalidOperationException(
                        "호환되지 않는 카드 또는 특성   " + d.Title
                    );
            }
            foreach (var d in next.Cards.Concat(next.Edits).Where(c => c.Source != ""))
            {
                var origin = ui.Library.Find(o => o.Id == d.Source);
                if (
                    origin == null
                    || d.Code.Scripts.SelectMany(h => h.Walk())
                        .Any(n => n.Kind == Op.Native && !origin.Features.Contains(n.Code))
                )
                    throw new InvalidOperationException(
                        "원본 카드 효과를 찾을 수 없습니다   " + d.Title
                    );
            }
            var temp = new GameObject("Kixha Card Templates");
            temp.SetActive(false);
            DontDestroyOnLoad(temp);
            var art = new Gallery();
            var map = new Dictionary<string, string>();
            var newCards = new List<Component>();
            var previousBuilt = built;
            var cache =
                Get(Get(Ty("Photon.Pun.PhotonNetwork"), "PrefabPool"), "ResourceCache")
                as IDictionary;
            try
            {
                if (cache == null && next.Cards.Count != 0)
                    throw new InvalidOperationException("Photon 기본 프리팹 풀이 필요합니다.");
                built = next
                    .Cards.Concat(next.Edits)
                    .Where(x => x.Source != "")
                    .ToDictionary(
                        x => x.Id,
                        x =>
                            CompileStock(x, ui.Library.First(o => o.Id == x.Source), temp.transform)
                    );
                foreach (var c in next.Cards)
                    newCards.Add(Build(c, temp, art, map));
                var all = Array.CreateInstance(Ty("CardInfo"), stock.Length + newCards.Count);
                Array.Copy(stock, all, stock.Length);
                for (int i = 0; i < newCards.Count; i++)
                    all.SetValue(newCards[i], stock.Length + i);
                if (persist)
                    Pack.Save(path, bytes);
                if (pool != null)
                    foreach (var old in created)
                        if (old)
                            pool.Remove(old.name);
                pool = cache;
                custom.Clear();
                edits.Clear();
                strings.Clear();
                created.Clear();
                created.AddRange(newCards);
                foreach (var item in map)
                    strings.Add(item.Key, item.Value);
                for (int i = 0; i < newCards.Count; i++)
                {
                    var c = newCards[i];
                    custom[c.name] = next.Cards[i];
                    pool[c.name] = c.gameObject;
                }
                foreach (var c in next.Edits)
                    if (c.Steps.Count > 0 || c.Code != null)
                        edits.Add(c.Id, c);
                Put(choice, "cards", all);
                var previous = root;
                root = temp;
                if (previous)
                    Destroy(previous);
                gallery.Clear();
                gallery = art;
                active = next;
                players.Clear();
                targets.Clear();
                ui.ActiveCode = BitConverter.ToString(bytes, bytes.Length - 32, 6).Replace("-", "");
                Logger.LogInfo(
                    $"Pack {ui.ActiveCode}: {stock.Length} stock, {newCards.Count} custom, {edits.Count} edits"
                );
            }
            catch
            {
                built = previousBuilt;
                Destroy(temp);
                art.Clear();
                throw;
            }
        }

        static bool CardPath(GameObject __0, ref string __result)
        {
            if (self.custom.Count == 0 || !__0 || !self.custom.ContainsKey(Key(__0)))
                return true;
            __result = Key(__0);
            return false;
        }

        static bool Title(Component __instance, ref string __result)
        {
            if (
                self.custom.Count == 0
                || !self.custom.TryGetValue(Key(__instance.gameObject), out var card)
            )
                return true;
            __result = card.Title;
            return false;
        }

        static bool Translate(Component __instance, object __0)
        {
            if (self.strings.Count == 0)
                return true;
            var key = Get(Get(__0, "TableEntryReference"), "Key") as string;
            if (key == null || !self.strings.TryGetValue(key, out var text))
                return true;
            AccessTools
                .Method(__instance.GetType(), "LocalizedStringChanged")
                .Invoke(__instance, new object[] { text });
            return false;
        }

        // Old ROUNDS ships with a Latin-only card font. Keep the game's other text unchanged.
        static TMPro.TMP_FontAsset korean;

        static void LocalFont(Component __instance)
        {
            string id = Key(__instance.gameObject);
            if (!self.custom.ContainsKey(id) && !self.edits.ContainsKey(id))
                return;
            try
            {
                var baseCard = Get(__instance, "cardBase") as GameObject;
                if (!baseCard)
                    return;
                var view = baseCard.GetComponent(Ty("CardInfoDisplayer"));
                foreach (string key in new[] { "nameText", "effectText" })
                {
                    var text = Get(view, key) as TMPro.TextMeshProUGUI;
                    if (!text || !text.text.Any(c => c > 127))
                        continue;
                    if (!korean)
                    {
                        var font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 48);
                        korean = TMPro.TMP_FontAsset.CreateFontAsset(font);
                        if (!korean)
                            return;
                        korean.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    }
                    text.font = korean;
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 16;
                }
            }
            catch (Exception ex)
            {
                self.Logger.LogWarning(ex.Message);
            }
        }

        static void Prepare(Component __instance)
        {
            if (self.edits.Count == 0 && self.custom.Count == 0)
                return;
            string k = Key(__instance.gameObject);
            if (self.edits.TryGetValue(k, out var d))
            {
                WriteValues(__instance, d);
                string id = "KixhaEdit" + self.active.Edits.IndexOf(d);
                // Keep the original card's artwork and special behavior.
                Describe(__instance, d, id, self.strings, false);
            }
            else if (self.custom.TryGetValue(k, out var customCard))
            {
                WriteValues(__instance, customCard);
                if (self.pool?[k] is GameObject src)
                    Put(__instance, "sourceCard", Part(src.transform, "CardInfo"));
            }
        }

        static bool Draw(Component __instance, ref GameObject __result, ref Array __state)
        {
            if (self.created.Count == 0 || __instance != self.choice)
                return true;
            var used = new HashSet<string>();
            if (Get(__instance, "spawnedCards") is IEnumerable spawned)
                foreach (var obj in spawned)
                    if (obj is GameObject g && g)
                        used.Add(Key(g));
            var candidates = self.created.Where(c => c && !used.Contains(c.name)).ToArray();
            if (
                !Pack.Choose(
                    self.active.Custom,
                    UnityEngine.Random.value,
                    self.stock.Length,
                    candidates.Length
                )
            )
            {
                __state = (Array)Get(__instance, "cards");
                Put(__instance, "cards", self.stock);
                return true;
            }
            int Weight(Component c) => new[] { 8, 4, 1 }[self.custom[c.name].Rarity];
            int roll = UnityEngine.Random.Range(0, candidates.Sum(Weight));
            __result = candidates.First(c => (roll -= Weight(c)) < 0).gameObject;
            return false;
        }

        static void Restore(Component __instance, Array __state)
        {
            if (__state != null)
                Put(__instance, "cards", __state);
        }

        sealed class Effects
        {
            public Component Player,
                Data,
                Gun,
                Ammo,
                Health,
                Block,
                Stats;
            public List<Machine> Rules = new List<Machine>();
            public bool Busy;
            public Action<Machine> Refresh;
        }

        readonly Dictionary<int, Effects> players = new Dictionary<int, Effects>();
        readonly Dictionary<int, Effects> targets = new Dictionary<int, Effects>();

        static void ResetPlayer(Component __instance)
        {
            if (!self.players.TryGetValue(__instance.GetInstanceID(), out var group))
                return;
            foreach (var k in self.targets.Where(p => p.Value == group).Select(p => p.Key).ToList())
                self.targets.Remove(k);
            self.players.Remove(__instance.GetInstanceID());
        }

        static void Obtained(Component __instance)
        {
            if (
                (
                    !self.custom.TryGetValue(Key(__instance.gameObject), out var d)
                    && !self.edits.TryGetValue(Key(__instance.gameObject), out d)
                ) || (d.Code == null && !d.Steps.Any(s => s.When != 0))
            )
                return;
            var player = Get(__instance, "playerToUpgrade") as Component;
            if (!player)
                return;
            var id = player.GetInstanceID();
            if (!self.players.TryGetValue(id, out var group) || group.Player != player)
            {
                var held = Get(Part(player, "Holding"), "holdable") as Component;
                var gun = held ? Part(held, "Gun") : null;
                group = new Effects
                {
                    Player = player,
                    Data = Part(player, "CharacterData"),
                    Gun = gun,
                    Ammo = gun ? gun.GetComponentInChildren(Ty("GunAmmo"), true) : null,
                    Health = Part(player, "HealthHandler"),
                    Block = Part(player, "Block"),
                    Stats = Part(player, "CharacterStatModifiers"),
                };
                group.Refresh = m => ReadInputs(group, m);
                self.players[id] = group;
                foreach (var part in new[] { group.Block, group.Gun, group.Stats })
                    if (part)
                        self.targets[part.GetInstanceID()] = group;
            }
            var runner = new Machine(d.Code ?? Flow.ConvertLegacy(d.Steps));
            runner.CardId = d.Id;
            runner.Act = (id, value) => ApplyAction(group, runner, id, value);
            runner.Modify = (key, v) => ModifyRuntime(group, key, v);
            runner.ReadValue = key => key < Flow.Bullet ? AccessStat(group, key) : 0;
            runner.WriteValue = (key, v) =>
            {
                if (key < Flow.Bullet)
                    AccessStat(group, key, v);
            };
            foreach (
                var id0 in runner
                    .Program.Scripts.SelectMany(h => h.Walk())
                    .Where(n => Flow.IsValue(n.Kind) && n.Code < Flow.Bullet)
                    .Select(n => n.Code)
                    .Distinct()
            )
                runner.ReadStat(id0, true);
            var attached = new HashSet<int>();
            runner.Attach = key =>
            {
                if (attached.Add(key))
                    AttachRuntime(group, d, key);
            };
            group.Rules.Add(runner);
            if (!group.Busy)
            {
                group.Busy = true;
                try
                {
                    Run(group, runner, 0);
                }
                catch (Exception e)
                {
                    self.Logger.LogWarning(e);
                }
                finally
                {
                    group.Busy = false;
                }
            }
        }

        static void ApplyAction(Effects group, Machine m, int id, float value)
        {
            switch (id)
            {
                case 0:
                case 3:
                    AccessTools
                        .Method(group.Health.GetType(), "Heal")
                        .Invoke(
                            group.Health,
                            new object[] { id == 0 ? value : m.Inputs[2] * value / 100 }
                        );
                    break;
                case 10:
                case 1:
                    if (group.Block)
                    {
                        if (id == 10)
                            Put(group.Block, "sinceBlock", 0f);
                        if (
                            !(bool)Get(group.Block, "active")
                            || (float)Get(group.Block, "counter") < 1000f
                        )
                        {
                            Put(
                                group.Block,
                                "counter",
                                Math.Max(
                                    1000f,
                                    (float)
                                        AccessTools
                                            .Method(group.Block.GetType(), "Cooldown")
                                            .Invoke(group.Block, null) + 1
                                )
                            );
                            Put(group.Block, "active", true);
                        }
                    }
                    break;
                case 2:
                    if (group.Ammo)
                        AccessTools
                            .Method(group.Ammo.GetType(), "ReloadAmmo")
                            .Invoke(group.Ammo, new object[] { true });
                    break;
                case 6:
                    Put(group.Data, "currentJumps", (int)m.Inputs[5]);
                    break;
                default:
                    var pv = Get(group.Data, "playerVel");
                    if (pv != null)
                        Put(pv, "velocity", new Vector2(m.Inputs[6], m.Inputs[7]));
                    break;
            }
        }

        // The game keeps the player while choosing cards and between points.
        // Freeze clocks there, during death and during the game's own pauses.
        void TickPlayers(float dt)
        {
            if (!(dt > 0))
                return;
            foreach (var group in players.Values)
            {
                if (
                    group.Busy
                    || !group.Player
                    || !group.Player.gameObject.activeInHierarchy
                    || !group.Data
                )
                    continue;
                bool playing = false;
                foreach (var m in group.Rules)
                {
                    if (m.Running == 0)
                        continue;
                    if (!playing)
                    {
                        if (
                            !(Get(group.Data, "isPlaying") is bool active && active)
                            || Get(group.Data, "dead") is bool dead && dead
                            || Convert.ToSingle(Get(group.Data, "health")) <= 0
                            || Get(Get(group.Data, "playerVel"), "simulated") is bool moving
                                && !moving
                        )
                            break;
                        playing = true;
                    }
                    group.Busy = true;
                    try
                    {
                        m.Tick(dt, group.Refresh);
                    }
                    catch (Exception e)
                    {
                        Logger.LogWarning(e);
                    }
                    finally
                    {
                        group.Busy = false;
                    }
                }
            }
        }

        static void Run(Effects group, Machine m, int when)
        {
            ReadInputs(group, m);
            // Cards may be granted while their owner is still waiting to respawn.
            if (when == 0 || (m.Inputs[1] > 0 && m.Inputs[2] > 0))
                m.Fire(when);
        }

        static void ReadInputs(Effects group, Machine m)
        {
            var a = m.Inputs;
            a[1] = Convert.ToSingle(Get(group.Data, "health") ?? 100f);
            a[2] = Convert.ToSingle(
                Get(group.Data, "MaxHealth") ?? Get(group.Data, "maxHealth") ?? 100f
            );
            a[3] = Convert.ToSingle(Get(group.Ammo, "currentAmmo") ?? 0);
            a[4] = Convert.ToSingle(Get(group.Ammo, "maxAmmo") ?? 0);
            a[5] = Convert.ToSingle(Get(group.Data, "currentJumps") ?? 0);
            if (Get(Get(group.Data, "playerVel"), "velocity") is Vector2 v)
            {
                a[6] = v.x;
                a[7] = v.y;
            }
            a[15] = Convert.ToSingle(Get(group.Stats, "sinceDealtDamage") ?? 100f);
            a[10] = Get(group.Data, "isGrounded") is bool grounded && grounded ? 1 : 0;
        }

        static void Event(Component __instance, MethodBase __originalMethod)
        {
            if (
                !self.targets.TryGetValue(__instance.GetInstanceID(), out var group)
                || group.Busy
                || !group.Player
            )
                return;
            int when = Array.IndexOf(
                new[] { "", "OnBlock", "DealtDamage", "WasDealtDamage", "OnReload", "DoAttack" },
                __originalMethod.Name == "RPCA_DoBlock" ? "OnBlock" : __originalMethod.Name
            );
            group.Busy = true;
            try
            {
                foreach (var m in group.Rules)
                    Run(group, m, when);
            }
            catch (Exception e)
            {
                self.Logger.LogWarning(e);
            }
            finally
            {
                group.Busy = false;
            }
        }
    }
}
