using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Kixha
{
    internal sealed partial class Studio
    {
        static readonly string[] rarities = { "일반", "고급", "희귀" };
        static readonly Color[] rColors = { white, mint, purple };
        static readonly string[] cats =
        {
            "이벤트",
            "특성",
            "효과",
            "제어",
            "감지",
            "연산",
            "변수",
            "값",
            "탐색",
            "충돌",
            "기본 카드",
        };
        static readonly Color[] paint =
        {
            C(0xFFBD4A),
            C(0x80ABFF),
            C(0x48DCC0),
            C(0xFF9060),
            C(0x66D8FE),
            C(0x96D975),
            C(0xD4A1FF),
            C(0x77E1D9),
            C(0x6FE6A2),
            C(0xFF99AB),
            C(0xFFC58B),
        };
        static readonly Rect board = new Rect(318, 161, 853, 668);
        readonly List<Zone> zones = new List<Zone>(),
            targets = new List<Zone>();

        sealed class Zone
        {
            public Node N,
                Parent,
                Hat;
            public List<Node> List;
            public int Index,
                Slot;
            public Rect Area;
            public bool Append;
            public bool Input,
                Palette;
            public Vector2 Origin;
        }

        class Payload
        {
            public Node Head;
            public List<Node> Chain;
            public Flow Original;
            public Vector2 Offset;
            public bool FromPalette;
        }

        Zone press;
        Node selected;
        Payload dragging;
        Vector2 start,
            pan,
            scroll;
        float zoom = 1;
        int category,
            sub;
        bool moving;
        string search = "";
        Machine sim;
        bool paused;

        public void TickPreview(float seconds)
        {
            if (Page == 1 && side == 1 && popup == 0 && dragging == null && !paused && sim != null)
            {
                sim.Tick(seconds);
                StepPreview(seconds);
            }
        }

        Node touched;
        float flash;
        readonly Dictionary<Node, float> lit = new Dictionary<Node, float>();
        readonly List<string> report = new List<string>();
        Design viewing;
        Design Card =>
            stockEditing == null
                ? Data.Cards[index]
                : Data.Edits.FirstOrDefault(c => c.Id == stockEditing.Id && c.Code != null)
                    ?? stockDraft;
        Flow FlowNow => Card.Open();

        void ResetBoard()
        {
            pan = Vector2.zero;
            zoom = 1;
            category = sub = side = 0;
            scroll = Vector2.zero;
            sim = null;
            selected = null;
            reveal = null;
            press = null;
            dragging = null;
            moving = false;
            search = "";
            viewing = null;
            previewShot = null;
            picking = false;
            folded.Clear();
            report.Clear();
            lit.Clear();
            popup = 0;
        }

        string Unique(string name)
        {
            string candidate = name;
            int j = 2;
            while (
                Data.Cards.Any(c => c.Title == candidate) || Library.Any(o => o.Title == candidate)
            )
                candidate = name.Substring(0, Math.Min(20, name.Length)) + " " + j++;
            return candidate;
        }

        void NewCard(int kind)
        {
            if (Data.Cards.Count >= 100)
            {
                Msg("한 팩에 최대 100장입니다.");
                return;
            }
            var d =
                kind >= 2 ? Pack.Sample().Cards[kind - 2]
                : kind == 1
                    ? new Design
                    {
                        Title = "에너지 회로",
                        Art = 3,
                        Rarity = 2,
                        Text = "세 번 명중하면 방어를 충전합니다.",
                        Code = Flow.Combo(),
                    }
                : new Design { Art = Data.Cards.Count % 6 };
            Checkpoint();
            d.Title = Unique(d.Title);
            Data.Cards.Add(d);
            index = Data.Cards.Count - 1;
            ResetBoard();
            if (kind == 1)
            {
                category = 3;
                zoom = .88f;
            }
        }

        void Custom()
        {
            if (stockEditing == null && Data.Cards.Count == 0)
            {
                T(R(346, 124, 828, 72), "어떤 카드로 시작할까요?", 34, white, true, Mid);
                for (int i = 0; i < 3; i++)
                {
                    var r = R(113 + 439 * i, 235, 416, 462);
                    var a = new[] { white, purple, mint }[i];
                    float f = Animate("start" + i, Hot(r));
                    r.y -= 6 * f;
                    Stroke(r, Color.Lerp(line, a, f), panel, 21, 2);
                    if (i == 0)
                        HeroArt(0, r.center.x, r.y + 165, a, f);
                    else
                    {
                        var m = GUI.matrix;
                        for (int j = i == 1 ? 0 : -1; j <= (i == 1 ? 0 : 1); j++)
                        {
                            Rotate(j * 18, new Vector2(r.center.x, r.y + 307));
                            Stroke(R(r.center.x - 90, r.y + 49, 180, 222), a, bg, 12, 2);
                            GUI.DrawTexture(
                                R(r.center.x - 80, r.y + 80, 160, 160),
                                gallery.Get(new Design { Art = i == 1 ? 3 : j + 1 })
                            );
                            GUI.matrix = m;
                        }
                    }
                    T(
                        R(r.x + 25, r.y + 311, 366, 56),
                        new[] { "빈 카드", "에너지 회로", "예제 카드 3장" }[i],
                        28,
                        a,
                        true,
                        Mid
                    );
                    T(
                        R(r.x + 22, r.y + 368, 372, 52),
                        new[] { "직접 만들기", "변수와 조건문", "특성과 발동 조건" }[i],
                        17,
                        muted,
                        false,
                        Mid
                    );
                    if (Tap(r))
                    {
                        if (i < 2)
                            NewCard(i);
                        else
                        {
                            Checkpoint();
                            Data.Cards.AddRange(Pack.Sample().Cards);
                            index = 0;
                            ResetBoard();
                        }
                        return;
                    }
                }
                return;
            }
            if (stockEditing == null)
                index = Mathf.Clamp(index, 0, Data.Cards.Count - 1);
            var flow = FlowNow;
            if (viewing != Card)
            {
                viewing = Card;
                if (Origin != null)
                {
                    foreach (
                        var mod in flow
                            .Scripts.SelectMany(n => n.Walk())
                            .Where(n =>
                                n.Kind == Op.Module
                                && n.Body.Count > 0
                                && n.Body.All(child => child.Kind != Op.Signal)
                                && n.Body.Count >= 6
                            )
                    )
                        folded.Add(mod);
                }
                if (zoom == 1)
                {
                    var extent = flow
                        .Scripts.Select(root =>
                            root.Y
                            + root.Walk()
                                .Where(b => !b.Expr)
                                .Sum(b =>
                                    b.Kind == Op.If ? 164f
                                    : b.Kind == Op.Forever ? 126f
                                    : b.Kind == Op.Repeat ? 104f
                                    : 49f
                                )
                        )
                        .DefaultIfEmpty(0)
                        .Max();
                    zoom = Mathf.Clamp((board.height - 30) / Math.Max(1, extent), .76f, 1f);
                }
            }
            if (stockEditing != null)
            {
                if (B(R(23, 100, 134, 45), "수치 수정", soft))
                {
                    ReturnStock();
                    return;
                }
                B(R(163, 100, 140, 45), "코드 수정", orange);
            }
            else
            {
                if (B(R(23, 100, 190, 45), "카드 목록   " + (index + 1) + " / " + Data.Cards.Count))
                {
                    popup = 4;
                    left.y = index * 86;
                }
                if (B(R(221, 100, 82, 45), "+ 추가", mint))
                    popup = 5;
            }
            T(R(329, 94, 334, 54), Card.Title, 23, white, true);
            if (selected != null)
            {
                if (B(R(687, 101, 75, 41), "수정"))
                {
                    EditSelected();
                }
                if (B(R(769, 101, 75, 41), "복제"))
                    Duplicate();
                if (B(R(851, 101, 75, 41), "삭제", C(0x673445)))
                    DeleteNode();
            }
            if (B(R(938, 101, 59, 41), "정렬", soft, 14))
                Arrange();
            if (B(R(1005, 101, 41, 41), "−", soft, 20))
                Scale(zoom - .1f, board.center);
            if (B(R(1050, 101, 74, 41), Mathf.RoundToInt(zoom * 100) + "%", soft, 14))
            {
                zoom = 1;
                pan = Vector2.zero;
            }
            if (B(R(1128, 101, 41, 41), "+", soft, 20))
                Scale(zoom + .1f, board.center);
            for (int j = 0; j < 2; j++)
                if (
                    B(
                        R(1186 + j * 157, 100, 151, 45),
                        j == 0
                            ? (stockEditing == null ? "카드 설정" : "기본 카드")
                            : "▶  실행 테스트",
                        side == j ? (j == 0 ? white : mint) : soft
                    )
                )
                    side = j;
            if (side == 0 && stockEditing != null)
            {
                if (StockInspector())
                    return;
            }
            else if (side == 0)
                Inspector();
            else
                Simulator();
            zones.Clear();
            targets.Clear();
            Palette();
            Canvas();
        }

        void Inspector()
        {
            var c = Card;
            Round(R(1186, 161, 310, 668), panel, 16);
            Edit(R(1201, 178, 280, 43), c.Title, 32, "title", v => c.Title = v, 19);
            Color ac = rColors[c.Rarity];
            Stroke(R(1202, 235, 278, 218), Color.Lerp(bg, ac, .48f), bg, 14, 2);
            GUI.DrawTexture(R(1210, 243, 262, 202), gallery.Get(c), ScaleMode.ScaleToFit);
            if (B(R(1202, 464, 150, 37), "이미지 선택", soft, 15))
            {
                var p = Files.Pick(true);
                if (p != null)
                {
                    var bytes = Files.ImportArt(p);
                    Checkpoint();
                    c.Picture = bytes;
                    gallery.Clear();
                }
            }
            if (B(R(1360, 464, 119, 37), "다음 그림", soft, 15))
            {
                Checkpoint();
                c.Art = (c.Art + 1) % 6;
                c.Picture = Array.Empty<byte>();
            }
            T(R(1203, 509, 254, 33), "카드 설명", 14, muted, true);
            Edit(R(1202, 545, 278, 40), c.Text, 120, "desc", v => c.Text = v, 15);
            for (int i = 0; i < 3; i++)
                if (
                    B(
                        R(1202 + i * 95, 598, 88, 37),
                        rarities[i],
                        i == c.Rarity ? rColors[i] : soft,
                        15
                    )
                )
                {
                    Checkpoint();
                    c.Rarity = i;
                }
            var vls = c.Values();
            T(R(1203, 642, 265, 36), "합산 특성    " + vls.Count, 15, muted, true);
            right = GUI.BeginScrollView(
                R(1200, 681, 283, 76),
                right,
                R(0, 0, 258, Math.Max(75, 30 * vls.Count))
            );
            int j = 0;
            foreach (var v in vls)
            {
                T(R(4, j * 30, 164, 29), Stat.All[v.Key].Name, 15, white);
                T(R(170, j++ * 30, 88, 29), Stat.All[v.Key].Show(v.Value), 15, mint, true, End);
            }
            if (vls.Count == 0)
                T(
                    R(4, 0, 250, 34),
                    "이벤트  " + FlowNow.Scripts.Count(n => n.Kind == Op.Hat) + "개",
                    15,
                    white
                );
            GUI.EndScrollView();
            if (B(R(1202, 771, 135, 41), "카드 복제", soft, 15))
            {
                if (Data.Cards.Count >= 100)
                {
                    Msg("카드가 가득 찼습니다.");
                    return;
                }
                var cp = c.Copy();
                cp.Id = Guid.NewGuid().ToString("N");
                cp.Title = Unique(cp.Title);
                Checkpoint();
                Data.Cards.Add(cp);
                index = Data.Cards.Count - 1;
                ResetBoard();
            }
            if (B(R(1345, 771, 135, 41), "카드 삭제", C(0x593042), 15))
                Ask(c.Title + " 카드를 삭제할까요?", () =>
                {
                    Checkpoint();
                    Data.Cards.Remove(c);
                    index = 0;
                    ResetBoard();
                    gallery.Clear();
                });
        }

        void Simulator()
        {
            Round(R(1186, 161, 310, 668), panel, 16);
            if (sim == null || previewSource != FlowNow)
            {
                paused = false;
                PrepareStockPreview();
                previewShot = null;
                range = null;
                spatialPreview = sim.Program.Scripts.Any(h =>
                    h.Walk().Any(n => n.Kind == Op.Space || n.Kind == Op.Measure)
                );
                showRange = spatialPreview;
                if (spatialPreview)
                    AttachAimPreview();
                sim.Inputs[1] = 40;
                sim.Inputs[3] = 1;
                sim.Inputs[6] = 8;
                report.Clear();
                lit.Clear();
                sim.Visit = n =>
                    lit[previewLinks.TryGetValue(n, out var real) ? real : n] =
                        Time.realtimeSinceStartup;
                sim.UseStock = n => Trace(StockName(n));
                sim.WriteValue = (id, v) => Trace(Flow.TargetName(id) + "  " + Stat.F(v));
                sim.Modify = (id, v) => Trace(Stat.All[id].Name + "  " + Stat.All[id].Show(v));
                sim.Attach = id => Trace(Flow.NativeNames[id]);
                sim.Act = (id, v) =>
                    Trace(Flow.Actions[id] + (Flow.HasAmount(id) ? "  " + Stat.F(v) : ""));
            }
            if (spatialPreview)
            {
                if (
                    B(
                        R(1203, 173, 180, 37),
                        showRange ? "탄도 실험실   ⇄" : "모의 플레이어   ⇄",
                        soft,
                        16
                    )
                )
                    showRange = !showRange;
            }
            else
                T(R(1203, 172, 180, 40), "모의 플레이어", 18, white, true);
            if (B(R(1394, 177, 84, 33), "초기화", soft, 14))
            {
                sim = null;
                return;
            }
            if (showRange)
                DrawRange();
            else
            {
                var a = sim.Inputs;
                T(R(1204, 217, 95, 37), "HP", 16, mint, true);
                a[1] = Number(R(1293, 217, 185, 35), a[1], "hp", v => Mathf.Clamp(v, 1, 100), 10);
                Round(R(1204, 264, 274, 8), soft, 4);
                Round(R(1204, 264, 274 * a[1] / 100, 8), mint, 4);
                T(R(1204, 284, 88, 36), "탄약", 16, blue, true);
                a[3] = Number(
                    R(1293, 284, 185, 35),
                    a[3],
                    "ammo",
                    v => Mathf.Clamp(Mathf.Round(v), 0, a[4]),
                    1
                );
                T(
                    R(1204, 329, 274, 30),
                    "속도  " + Stat.F(a[6]) + " , " + Stat.F(a[7]) + "     점프  " + a[5],
                    15,
                    muted,
                    true
                );
            }
            Monitor();
            Box(R(1204, 667, 274, 1), line);
            for (int i = 0; i < report.Count; i++)
                T(R(1204, 679 + i * 26, 275, 26), report[i], 14, i == 0 ? mint : muted, i == 0);
        }

        void Trace(string text)
        {
            report.Insert(0, text);
            if (report.Count > 5)
                report.RemoveAt(5);
        }

        int Category(Node n)
        {
            if (n.Kind == Op.Stock)
                return 10;
            if (n.Kind == Op.Space || n.Kind == Op.Measure)
                return Mechanics.Target(n) ? 8 : 9;
            if (Flow.IsValue(n.Kind) || n.Kind == Op.Property)
                return 7;
            if (Flow.IsVariable(n.Kind))
                return 6;
            if (n.Kind == Op.Signal)
                return 0;
            if (n.Kind == Op.Module)
                return 3;
            if (n.Kind == Op.Bundle)
                return 1;
            if (n.Kind == Op.Call || n.Kind == Op.Trail)
                return 2;
            switch (n.Kind)
            {
                case Op.Hat:
                    return 0;
                case Op.Native:
                case Op.Trait:
                    return 1;
                case Op.Effect:
                    return 2;
                case Op.If:
                case Op.Repeat:
                case Op.Forever:
                case Op.Wait:
                case Op.Stop:
                    return 3;
                case Op.Sensor:
                    return 4;
                case Op.Assign:
                case Op.Add:
                case Op.Read:
                    return 6;
                default:
                    return 5;
            }
        }

        string Name(Node n)
        {
            int c = n.Code;
            if (n.Kind == Op.Stock)
                return StockName(n);
            if (n.Kind == Op.Space)
                return Mechanics.Commands[c];
            if (n.Kind == Op.Measure)
                return Mechanics.Sensors[c];
            if (Flow.IsValue(n.Kind))
                return ValueName(n);
            if (Flow.Graph(n.Kind))
                return GraphName(n);
            if (n.Kind == Op.Trail)
                return "피해량으로 궤적 갱신";
            if (n.Kind == Op.VarReset)
                return FlowNow.Names[c] + " 초기화";
            if (n.Kind == Op.VarScale)
                return FlowNow.Names[c] + " 곱하기";
            switch (n.Kind)
            {
                case Op.Hat:
                    return Flow.Events[c];
                case Op.Native:
                    return Flow.NativeNames[c];
                case Op.Trait:
                    return Stat.All[c].Name;
                case Op.If:
                    return "만약";
                case Op.Repeat:
                    return "반복";
                case Op.Forever:
                    return "항상 반복하기";
                case Op.Wait:
                    return "초 기다리기";
                case Op.Effect:
                    return Flow.Actions[c];
                case Op.Assign:
                    return FlowNow.Names[c] + " 정하기";
                case Op.Add:
                    return FlowNow.Names[c] + " 더하기";
                case Op.Stop:
                    return "이 스크립트 멈추기";
                case Op.Num:
                    return Stat.F(n.Value);
                case Op.Sensor:
                    return Flow.Inputs[c];
                case Op.Read:
                    return FlowNow.Names[c];
                case Op.Math:
                    return Flow.MathOps[c];
                case Op.Compare:
                    return Flow.Tests[c];
                case Op.Logic:
                    return Flow.LogicOps[c];
                default:
                    return "";
            }
        }

        IEnumerable<Node> PaletteItems()
        {
            if (category == 10)
            {
                foreach (var o in Library.OrderBy(o => o.Title, StringComparer.OrdinalIgnoreCase))
                    if (sub == 0 || sub == o.Rarity + 1)
                        yield return Node.Card(o.Id);
                yield break;
            }
            if (category >= 8)
            {
                foreach (int ev in category == 8 ? new[] { 7, 10, 1 } : new[] { 9, 8, 10 })
                    yield return Node.Make(Op.Hat, ev);
                foreach (var kind in new[] { Op.Space, Op.Measure })
                {
                    int length =
                        kind == Op.Space ? Mechanics.Commands.Length : Mechanics.Sensors.Length;
                    for (int j = 0; j < length; j++)
                    {
                        var node = Node.Make(kind, j);
                        if (Mechanics.Target(node) != (category == 8))
                            continue;
                        if (
                            kind == Op.Space
                            && (
                                j == (int)Operation.PlayerAt
                                || j == (int)Operation.ContactAt
                                || j == (int)Operation.ObstacleAt
                            )
                        )
                            node.A = new Node(Op.Sensor, 9);
                        yield return node;
                    }
                }
                for (int j = 13; j < Flow.BulletNames.Length; j++)
                {
                    yield return Node.Make(Op.Current, 100 + j);
                    yield return Node.Make(Op.Set, 100 + j);
                }
                yield break;
            }
            if (category == 7)
            {
                foreach (var k in values)
                {
                    var n = Node.Make(k, valueTarget);
                    if (n.A != null)
                        n.A = Node.N(
                            k == Op.Set && valueTarget < Stat.All.Length
                                ? Stat.All[valueTarget].Default
                                : 1
                        );
                    yield return n;
                }
                yield return Node.Make(Op.Trail);
                yield break;
            }
            if (category == 6)
            {
                variableIndex = Mathf.Clamp(variableIndex, 0, FlowNow.Names.Length - 1);
                foreach (
                    int j in Enumerable
                        .Range(0, FlowNow.Names.Length)
                        .OrderBy(i => i == variableIndex ? 0 : 1)
                )
                foreach (var k in new[] { Op.Read, Op.Assign, Op.Add, Op.VarScale, Op.VarReset })
                    yield return Node.Make(k, j);
                yield break;
            }
            if (category == 1 && sub == 4)
            {
                var source = Origin;
                if (source == null)
                    yield break;
                foreach (int key in source.Features)
                {
                    if (!source.Recipes.TryGetValue(key, out var recipe))
                    {
                        yield return Node.Make(Op.Native, key);
                        continue;
                    }
                    if (recipe.Kind == Op.Hat)
                        continue;
                    foreach (var item in recipe.Walk().Where(x => Flow.Graph(x.Kind)))
                        yield return item.Copy();
                }
                yield break;
            }
            int total = new[]
            {
                Flow.Events.Length,
                Stat.All.Length,
                Flow.Actions.Length,
                5,
                Flow.Inputs.Length,
                9 + Flow.MathOps.Length,
                12,
            }[category];
            for (int j = 0; j < total; j++)
            {
                if (
                    category == 1
                    && sub != 0
                    && Stat.All[j].Group
                        != new[] { "", "Gun", "CharacterStatModifiers", "Block" }[sub]
                )
                    continue;
                switch (category)
                {
                    case 0:
                        yield return Node.Make(Op.Hat, j);
                        break;
                    case 1:
                        yield return Node.Make(Op.Trait, j);
                        break;
                    case 2:
                        yield return Node.Make(
                            Op.Effect,
                            j == 2 ? 10
                                : j > 2 ? j - 1
                                : j
                        );
                        break;
                    case 3:
                        yield return Node.Make(
                            new[] { Op.If, Op.Repeat, Op.Forever, Op.Wait, Op.Stop }[j]
                        );
                        break;
                    case 4:
                        yield return Node.Make(Op.Sensor, j);
                        break;
                    case 5:
                        yield return j == 0 ? Node.N(1)
                        : j <= Flow.MathOps.Length ? Node.Make(Op.Math, j - 1)
                        : j <= Flow.MathOps.Length + 6
                            ? Node.Make(Op.Compare, j - Flow.MathOps.Length - 1)
                        : Node.Make(Op.Logic, j - Flow.MathOps.Length - 7);
                        break;
                    case 6:
                        yield return Node.Make(new[] { Op.Read, Op.Assign, Op.Add }[j % 3], j / 3);
                        break;
                }
            }
        }

        void AddPreset(int preset)
        {
            try
            {
                var f = FlowNow.Copy();
                if (
                    (preset == 1 || preset == 3)
                    && !f
                        .Scripts.SelectMany(h => h.Walk())
                        .Any(b =>
                            b.Kind == Op.Trait && b.Code == 6
                            || Flow.IsValue(b.Kind) && b.Code == 117 && !b.Expr
                        )
                )
                {
                    var init = f.Scripts.FirstOrDefault(h => h.Kind == Op.Hat && h.Code == 0);
                    if (init == null)
                    {
                        foreach (var root in f.Scripts)
                            root.Y = Math.Min(49999, root.Y + 175);
                        f.Scripts.Insert(0, init = Node.Make(Op.Hat).At(44, 48));
                    }
                    init.Body.Insert(0, new Node(Op.Trait, 6, 3));
                }
                var n = Mechanics.Insert(f, preset);
                Commit(f, n);
            }
            catch (Exception e)
            {
                Msg(e.Message);
            }
        }

        void Palette()
        {
            Round(R(23, 161, 280, 668), panel, 16);
            for (int j = 0; j < 10; j++)
            {
                var r = R(35 + j % 5 * 52, 175 + j / 5 * 40, 48, 35);
                if (B(r, cats[j], category == j ? paint[j] : soft, 13))
                {
                    category = j;
                    search = "";
                    sub = 0;
                    scroll = Vector2.zero;
                }
                if (j != category)
                    Round(R(r.center.x - 9, r.yMax - 3, 18, 3), paint[j], 1);
            }
            if (
                B(
                    R(36, 256, 253, 34),
                    "기본 카드    " + Library.Count,
                    category == 10 ? paint[10] : soft,
                    15
                )
            )
            {
                category = 10;
                sub = 0;
                search = "";
                scroll = Vector2.zero;
                GUI.FocusControl(null);
            }
            string q = Field(R(36, 299, 253, 38), search, 25, "find", 15);
            if (search == "" && GUI.GetNameOfFocusedControl() != "find")
                T(
                    R(47, 299, 222, 38),
                    category == 10 ? "카드 이름 검색" : cats[category] + " 블록 검색",
                    14,
                    muted
                );
            if (q != search)
            {
                search = q;
                scroll.y = 0;
            }
            int top = 351;
            if (category == 10)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (
                        B(
                            R(36 + k * 64, 347, 60, 34),
                            k == 0 ? "전체" : rarities[k - 1],
                            sub == k ? paint[10] : soft,
                            14
                        )
                    )
                    {
                        sub = k;
                        scroll.y = 0;
                    }
                }
                top = 394;
            }
            if (category == 8 || category == 9)
            {
                int count = category == 8 ? 3 : 2;
                int span = 256 / count;
                for (int i = 0; i < count; i++)
                {
                    int index = i == 2 ? 4 : (category - 8) * 2 + i;
                    if (
                        B(
                            R(36 + i * span, 347, span - 6, 39),
                            "+ " + Mechanics.Presets[index],
                            paint[category],
                            index == 1 ? 12 : 14
                        )
                    )
                    {
                        AddPreset(index);
                        return;
                    }
                }
                top = 395;
            }
            if (category == 7)
            {
                if (B(R(36, 347, 249, 39), Flow.TargetName(valueTarget) + "   ▾", paint[7], 15))
                    BeginPicker(null);
                top = 396;
            }
            if (category == 6)
            {
                if (B(R(36, 347, 249, 39), "+  변수 만들기  ·  관리", purple, 15))
                    BeginVariables();
                top = 395;
            }
            if (category == 1)
            {
                int groups = Origin == null ? 4 : 5;
                if (sub >= groups)
                    sub = 0;
                for (int j = 0; j < groups; j++)
                    if (
                        B(
                            R(36 + j * (256 / groups), 349, 256 / groups - 4, 33),
                            new[] { "전체", "무기", "캐릭터", "방어", "고유" }[j],
                            sub == j ? blue : soft,
                            14
                        )
                    )
                    {
                        sub = j;
                        scroll.y = 0;
                    }
                top = 395;
            }
            var items = PaletteItems()
                .Where(n =>
                    (
                        n.Kind == Op.Stock ? StockKeywords(n)
                        : n.Kind == Op.Wait ? "몇 초 기다리기"
                        : Name(n)
                    ).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                )
                .ToList();
            var view = R(34, top, 261, 809 - top);
            if (category == 10 && items.Count == 0)
                T(R(37, 428, 243, 52), "검색 결과 없음", 16, muted, true, Mid);
            scroll = GUI.BeginScrollView(
                view,
                scroll,
                R(0, 0, 236, Math.Max(items.Count * 62, view.height - 1))
            );
            for (int i = 0; i < items.Count; i++)
            {
                var n = items[i];
                float y = i * 62 + 10;
                var r = R(4, y, 225, 42);
                var fill = paint[Category(n)];
                if (Hot(r))
                    fill = Color.Lerp(fill, white, .18f);
                if (n.Expr)
                {
                    if (n.Bool)
                        Hex(r, fill);
                    else
                        Round(r, fill, 22);
                }
                else
                {
                    Round(r, fill, 8);
                    Round(R(28, y + 38, 34, 10), fill, 5);
                    if (n.Kind != Op.Hat)
                        Round(R(28, y - 4, 34, 10), panel, 5);
                    else
                        Round(R(12, y - 7, 84, 19), fill, 10);
                    if (n.Branch)
                        Round(R(4, y + 28, 15, 26), fill, 6);
                }
                string name = Name(n);
                if (n.Kind == Op.Trait)
                    name += "   " + Stat.All[n.Code].Show(n.Value);
                if (n.Kind == Op.If)
                    name = "만약  ◇  이라면 / 아니면";
                if (n.Kind == Op.Repeat)
                    name = "( 3 ) 번 반복하기";
                if (n.Kind == Op.Forever)
                    name = "항상 반복하기     ∞";
                if (n.Kind == Op.Wait)
                    name = "( 1 )  초 기다리기";
                if (n.WidthArgs == 2)
                    name = "(   )     " + name + "     (   )";
                if (n.Kind == Op.Num)
                    name = "숫자    ( 1 )";
                if (n.Kind == Op.Space && n.A != null)
                    name += n.A.Kind == Op.Sensor ? "  (순서)" : "  (1)";
                if (Flow.IsValue(n.Kind) && category == 7)
                    name =
                        valueTitles[(int)n.Kind - (int)Op.Set]
                        + (n.A != null ? "   ( " + Stat.F(n.A.Value) + " )" : "");
                if (n.Kind == Op.Stock)
                    DrawStockTile(n, y);
                else
                    T(R(10, y, 214, 42), name, name.Length > 14 ? 13 : 16, bg, true, Mid);
                var hit = R(view.x + 4, view.y + y - scroll.y, 225, 42);
                if (hit.center.y >= view.y - 20 && hit.center.y <= view.yMax + 20)
                    zones.Add(
                        new Zone
                        {
                            N = n,
                            Area = hit,
                            Origin = hit.position,
                            Palette = true,
                        }
                    );
            }
            GUI.EndScrollView();
            if (dragging != null)
            {
                Round(R(35, 745, 253, 68), C(0x823954), 11);
                T(R(35, 745, 253, 68), "여기로 끌어 삭제", 17, white, true, Mid);
            }
        }

        void Hex(Rect r, Color c)
        {
            float d = Math.Min(r.width / 4, r.height / 2);
            Box(R(r.x + d - 1, r.y, r.width - 2 * d + 2, r.height), c);
            Tex(R(r.x, r.y, 2 * d, r.height), diamond, c);
            Tex(R(r.xMax - 2 * d, r.y, 2 * d, r.height), diamond, c);
        }

        float z;
        Vector2 origin;

        Rect S(float x, float y, float w, float h) =>
            R(origin.x + x * z, origin.y + y * z, w * z, h * z);

        Rect ScreenRect(Rect r)
        {
            r.position += board.position;
            return r;
        }

        float Size(string text, int px = 16)
        {
            label.fontSize = px;
            label.fontStyle = FontStyle.Bold;
            return label.CalcSize(new GUIContent(text)).x + 4;
        }

        float EW(Node n)
        {
            if (n == null)
                return 0;
            if (n.WidthArgs == 0)
                return Mathf.Max(n.Kind == Op.Num ? 47 : 74, Size(Name(n), 15) + 29);
            return EW(n.A) + EW(n.B) + Size(Name(n)) + 50;
        }

        float EH(Node n) =>
            n == null ? 0
            : n.WidthArgs == 0 ? 29
            : Math.Max(EH(n.A), EH(n.B)) + 9;

        void Write(Rect r, string text, Color col, int px = 16) =>
            T(r, text, Math.Max(10, Mathf.RoundToInt(px * z)), col, true, Mid);

        bool ghost;
        Node reveal;

        void Lit(Node n, Rect r)
        {
            if (ghost)
                return;
            if (lit.TryGetValue(n, out float when) && Time.realtimeSinceStartup - when < 1.35f)
                Round(Inset(r, -4), Fade(gold, .95f), 10 * z);
            else if (selected == n)
                Round(Inset(r, -3), white, 10 * z);
        }

        void Expression(Node n, float x, float cy, Node parent, int slot)
        {
            float w = EW(n),
                h = EH(n);
            var r = S(x, cy - h / 2, w, h);
            if (!ghost)
            {
                var zone = new Zone
                {
                    N = n,
                    Parent = parent,
                    Slot = slot,
                    Area = ScreenRect(r),
                    Input = parent != null,
                    Origin = ScreenRect(r).position,
                };
                zones.Add(zone);
                if (parent != null)
                    targets.Add(zone);
            }
            var col = n.Kind == Op.Num ? white : paint[Category(n)];
            Lit(n, r);
            if (n.Bool)
            {
                Hex(Inset(r, -1), Fade(bg, .46f));
                Hex(r, col);
            }
            else
                Stroke(r, Color.Lerp(col, bg, .42f), col, r.height / 2, 1.5f);
            if (n.A == null)
                Write(Inset(r, 2), Name(n), bg, 15);
            else
            {
                float l = x + 14,
                    mid = l + EW(n.A),
                    end = x + w - 14 - EW(n.B);
                Expression(n.A, l, cy, n, 1);
                Write(S(mid, cy - 14, end - mid, 28), Name(n), bg);
                Expression(n.B, end, cy, n, 2);
            }
        }

        void Socket(List<Node> list, int i, Node hat, float x, float y)
        {
            if (!ghost)
                targets.Add(
                    new Zone
                    {
                        List = list,
                        Index = i,
                        Hat = hat,
                        Area = ScreenRect(S(x, y - 3, 199, 6)),
                    }
                );
        }

        float Stack(List<Node> list, Node hat, float x, float y)
        {
            Socket(list, 0, hat, x, y);
            for (int i = 0; i < list.Count; i++)
            {
                y = Shape(list[i], hat, list, i, x, y);
                if (list[i].Kind != Op.Forever)
                    Socket(list, i + 1, hat, x, y);
            }
            return y;
        }

        float Shape(Node n, Node hat, List<Node> list, int i, float x, float y)
        {
            bool top = n.Kind == Op.Hat;
            float h = top ? 53 : Math.Max(45, EH(n.A) + 15);
            var color = paint[Category(n)];
            var darker = Color.Lerp(color, bg, .28f);
            string name = Name(n);
            if (n.Kind == Op.Bundle || n.Kind == Op.Module && n.Body.Count > 0)
                name = (folded.Contains(n) ? "▶  " : "▼  ") + name;
            bool every = top && n.Code != 0 && n.Value != 1;
            string val =
                n.Kind == Op.Trait ? Stat.All[n.Code].Show(n.Value)
                : every ? n.Value + "회마다"
                : "";
            float labelW = n.Kind == Op.Wait ? 20 : Size(name) + 32;
            float valueW = val != "" ? Math.Max(Size(val, 15) + 22, 74) : EW(n.A);
            float w = Math.Max(
                top ? 256
                    : n.Branch ? 226
                    : 176,
                labelW
                    + valueW
                    + (
                        n.Kind == Op.Wait ? Size(name) + 32
                        : n.Kind == Op.If ? 80
                        : n.Kind == Op.Repeat ? 67
                        : 20
                    )
            );
            var r = S(x, y, w, h);
            if (!ghost)
                zones.Add(
                    new Zone
                    {
                        N = n,
                        List = list,
                        Index = i,
                        Hat = hat,
                        Area = ScreenRect(r),
                        Origin = ScreenRect(r).position,
                    }
                );
            Lit(n, r);
            if (top)
            {
                Round(S(x + 8, y - 11, 111, 34), color, 17 * z);
                Round(S(x + 134, y - 4, 43, 14), color, 7 * z);
            }
            Round(S(x, y + 3, w, h), darker, 8 * z);
            Round(r, color, 8 * z);
            if (!top)
            {
                Round(S(x + 23, y - 5, 37, 12), darker, 5 * z);
                Round(
                    S(x + 24, y - 6, 35, 11),
                    i > 0 ? paint[Category(list[i - 1])]
                        : hat != null && hat.Kind == Op.Hat && list == hat.Body ? paint[0]
                        : hat != null && hat.Kind == Op.Loose ? bg
                        : paint[3],
                    5 * z
                );
            }
            if (n.Kind == Op.Wait)
            {
                float start = x + labelW + valueW;
                Write(S(start + 4, y + 1, w - labelW - valueW - 10, h), name, bg);
                float elapsed = side == 1 && sim != null ? sim.Progress(n) : -1;
                if (elapsed >= 0)
                {
                    Round(
                        S(start + 10, y + h - 7, w - labelW - valueW - 22, 4),
                        Fade(bg, .26f),
                        2 * z
                    );
                    Round(
                        S(start + 10, y + h - 7, (w - labelW - valueW - 22) * elapsed, 4),
                        bg,
                        2 * z
                    );
                }
            }
            else
                Write(S(x + 7, y + 1, labelW - 8, h), name, bg);
            if (val != "")
            {
                var v = S(x + labelW, y + (h - 30) / 2, valueW, 30);
                Round(v, Fade(white, .88f), 15 * z);
                Write(v, val, bg, 15);
            }
            if (n.A != null)
            {
                Expression(n.A, x + labelW, y + h / 2, n, 1);
                if (n.Branch)
                    Write(
                        S(x + labelW + valueW + 4, y + 1, w - labelW - valueW - 8, h),
                        n.Kind == Op.If ? "이라면" : "번",
                        bg
                    );
            }
            float bottom = y + h;
            if (
                (n.Branch || top)
                && !folded.Contains(n)
                && !(n.Kind == Op.Module && n.Body.Count == 0)
            )
            {
                int reps = n.Kind == Op.If ? 2 : 1;
                for (int branch = 0; branch < reps; branch++)
                {
                    var body = branch == 0 ? n.Body : n.Else;
                    float u = x + (top ? 0 : 24);
                    Round(S(u + 24, bottom - 5, 35, 12), color, 5 * z);
                    float after = Stack(body, hat, u, bottom);
                    if (body.Count == 0 || n.Kind == Op.Forever && body.Last().Kind != Op.Forever)
                    {
                        var drop = S(u + 6, after + 8, 195, 32);
                        Round(drop, Fade(color, .12f), 7 * z);
                        Write(drop, "+  블록 연결", Color.Lerp(color, white, .2f), 14);
                        if (!ghost && n.Kind == Op.Forever)
                            zones.Add(
                                new Zone
                                {
                                    N = n,
                                    Hat = hat,
                                    List = list,
                                    Index = i,
                                    Area = ScreenRect(drop),
                                    Origin = ScreenRect(r).position,
                                    Append = true,
                                }
                            );
                        after += 48;
                    }
                    if (top)
                        return after;
                    Box(S(x, bottom - 6, 24, after - bottom + 11), color);
                    float foot =
                        branch == 0 && reps == 2 ? 36
                        : n.Kind == Op.Forever ? 30
                        : 21;
                    var rim = S(x, after, Math.Max(180, w * .74f), foot);
                    Round(rim, color, 7 * z);
                    Round(
                        S(u + 24, after - 5, 35, 11),
                        body.Count == 0 ? bg : paint[Category(body.Last())],
                        5 * z
                    );
                    if (n.Kind == Op.Forever)
                    {
                        Write(S(x + 137, after + 2, 33, 26), "∞", bg, 20);
                        float progress = side == 1 && sim != null ? sim.Progress(n) : -1;
                        if (progress >= 0)
                        {
                            Round(S(x + 17, after + 13, 111, 6), Fade(bg, .25f), 3 * z);
                            Round(S(x + 17, after + 13, 111 * progress, 6), bg, 3 * z);
                        }
                    }
                    else if (foot > 22)
                        Write(S(x + 17, after + 1, 91, 33), "아니면", bg, 15);
                    if (!ghost)
                        zones.Add(
                            new Zone
                            {
                                N = n,
                                List = list,
                                Index = i,
                                Hat = hat,
                                Area = ScreenRect(rim),
                                Origin = ScreenRect(r).position,
                            }
                        );
                    bottom = after + foot;
                }
            }
            if (n.Kind != Op.Forever)
                Round(S(x + 24, bottom - 5, 35, 12), color, 5 * z);
            return bottom;
        }

        void Render(Node n)
        {
            if (n.Kind == Op.Loose)
            {
                Write(S(n.X, n.Y - 28, 149, 23), "연결되지 않음", muted, 13);
                Stack(n.Body, n, n.X, n.Y);
            }
            else if (n.Expr)
                Expression(n, n.X, n.Y + EH(n) / 2, null, 0);
            else
                Shape(n, n, null, 0, n.X, n.Y);
        }

        void Scale(float next, Vector2 pivot)
        {
            next = Mathf.Clamp(next, .45f, 1.55f);
            var p = pivot - board.position;
            pan = p - (p - pan) * next / zoom;
            zoom = next;
        }

        void Arrange()
        {
            Checkpoint();
            float y = 48;
            foreach (var n in FlowNow.Scripts)
            {
                n.At(44, y);
                float h = 0;
                foreach (var b in n.Walk())
                    if (!b.Expr)
                        h +=
                            Mathf.Max(48, EH(b.A) + 16)
                            + (
                                b.Kind == Op.If ? 121
                                : b.Kind == Op.Forever ? 78
                                : b.Kind == Op.Repeat ? 55
                                : 0
                            );
                y += Math.Max(100, h + 60);
            }
            pan = Vector2.zero;
            zoom = Mathf.Clamp(635 / Mathf.Max(y, 1), .64f, 1);
        }

        Zone Match(Vector2 pos)
        {
            if (dragging == null || !board.Contains(pos))
                return null;
            Node n = dragging.Head;
            float best = float.MaxValue;
            Zone pick = null;
            foreach (var t in targets)
            {
                if (t.Input != n.Expr)
                    continue;
                float distance;
                if (n.Expr)
                {
                    if (n.Bool != t.N.Bool || !Inset(t.Area, -8).Contains(pos))
                        continue;
                    distance = t.Area.width * t.Area.height;
                }
                else
                {
                    if (n.Root)
                        continue;
                    var p = pos - dragging.Offset;
                    float dx = Mathf.Abs(t.Area.x - p.x),
                        dy = Mathf.Abs(t.Area.center.y - p.y);
                    if (pos.x >= t.Area.x - 12 && pos.x <= t.Area.xMax + 60)
                        dx = Math.Min(dx, 55);
                    dy = Math.Min(dy, Mathf.Abs(pos.y - t.Area.center.y - 19 * zoom));
                    if (dx > 130 || dy > 38)
                        continue;
                    distance = dy + dx * .1f;
                }
                if (distance < best)
                {
                    best = distance;
                    pick = t;
                }
            }
            return pick;
        }

        void Canvas()
        {
            var ev = Event.current;
            Vector2 mouse = ev.mousePosition;
            if (dragging != null && ev.type == EventType.Repaint && board.Contains(mouse))
            {
                float dy = mouse.y - board.y;
                pan.y +=
                    Mathf.Clamp((32 - dy) / 32, 0, 1) * 8
                    - Mathf.Clamp((dy - board.height + 32) / 32, 0, 1) * 8;
            }
            Round(board, C(0x101523), 15);
            GUI.BeginGroup(board);
            try
            {
                z = zoom;
                origin = pan;
                var old = GUI.color;
                GUI.color = Fade(C(0x8196BF), .31f);
                GUI.DrawTextureWithTexCoords(
                    R(0, 0, board.width, board.height),
                    stars,
                    R(
                        -pan.x / (32 * z),
                        (pan.y - board.height) / (32 * z),
                        board.width / (32 * z),
                        board.height / (32 * z)
                    )
                );
                GUI.color = old;
                foreach (var n in FlowNow.Scripts)
                    Render(n);
                if (FlowNow.Scripts.Count == 0)
                    T(
                        R(0, 279, board.width, 76),
                        "이벤트 블록을 끌어 시작하세요",
                        22,
                        muted,
                        true,
                        Mid
                    );
                if (dragging != null)
                {
                    var pick = Match(mouse);
                    if (pick != null)
                    {
                        Rect q = pick.Area;
                        q.position -= board.position;
                        if (pick.Input)
                            Stroke(Inset(q, -4), white, Fade(mint, .22f), 12, 3);
                        else
                        {
                            Round(q, white, 3);
                            Circle(q.x, q.center.y, 6, mint);
                        }
                    }
                }
            }
            finally
            {
                GUI.EndGroup();
            }
            if (reveal != null && ev.type == EventType.Repaint)
            {
                var area = zones.FirstOrDefault(t => !t.Palette && t.N == reveal);
                if (area != null)
                {
                    if (area.N.Kind == Op.Hat)
                        pan.x += board.x + 32 - area.Area.x;
                    if (
                        area.N.Kind == Op.Space
                        || area.N.Kind == Op.Assign
                        || area.N.Kind == Op.Repeat
                    )
                        pan.x += board.x + 50 - area.Area.x;
                    float gap = area.Area.yMax + 68 * zoom - board.yMax;
                    if (
                        area.N.Kind == Op.Module
                        || area.N.Kind == Op.Signal
                        || area.N.Kind == Op.Hat
                    )
                        pan.y += board.y + 42 - area.Area.y;
                    else if (gap > 0)
                        pan.y -= gap;
                    else if (area.Area.y < board.y)
                        pan.y += board.y - area.Area.y + 25;
                }
                reveal = null;
            }
            if (popup != 0)
            {
                press = null;
                moving = false;
                return;
            }
            if (dragging != null)
            {
                ghost = true;
                origin = mouse - dragging.Offset;
                try
                {
                    var n = dragging.Head;
                    if (n.Expr)
                        Expression(n, 0, EH(n) / 2, null, 0);
                    else if (n.Root)
                        Shape(n, n, null, 0, 0, 0);
                    else
                        Stack(dragging.Chain, null, 0, 0);
                }
                finally
                {
                    ghost = false;
                }
                if (ev.rawType == EventType.MouseUp)
                {
                    Drop(mouse);
                    if (ev.type != EventType.Used)
                        ev.Use();
                }
                return;
            }
            if (!GUI.enabled)
                return;
            if (ev.type == EventType.ScrollWheel && board.Contains(mouse))
            {
                if (ev.control)
                    Scale(zoom - Mathf.Sign(ev.delta.y) * .1f, mouse);
                else if (ev.shift)
                    pan.x -= ev.delta.y * 17;
                else
                    pan.y -= ev.delta.y * 17;
                ev.Use();
                return;
            }
            if (
                ev.type == EventType.MouseDown
                && (board.Contains(mouse) || R(24, 310, 275, 510).Contains(mouse))
            )
            {
                press = zones.LastOrDefault(t =>
                    t.Area.Contains(mouse) && (t.Palette != board.Contains(mouse))
                );
                if (press == null && !board.Contains(mouse))
                    return;
                GUI.FocusControl(null);
                start = mouse;
                moving = press == null || ev.button == 2;
                if (moving)
                {
                    press = null;
                    selected = null;
                }
                else if (!press.Palette)
                {
                    selected = press.N;
                    if (press.Append)
                    {
                        press = null;
                        ev.Use();
                        return;
                    }
                    if (ev.button == 1 || ev.clickCount >= 2)
                    {
                        EditSelected();
                        press = null;
                    }
                }
                ev.Use();
            }
            else if (ev.type == EventType.MouseDrag)
            {
                if (moving)
                {
                    pan += ev.delta;
                    ev.Use();
                }
                else if (press != null && Vector2.Distance(start, mouse) > 5)
                {
                    StartDrag(press, ev.alt);
                    press = null;
                    ev.Use();
                }
            }
            else if (ev.rawType == EventType.MouseUp)
            {
                moving = false;
                var z1 = press;
                press = null;
                if (z1 != null && z1.Area.Contains(mouse))
                {
                    if (z1.Palette)
                        Quick(z1.N);
                    else if (
                        (z1.N.Kind == Op.Module || z1.N.Kind == Op.Bundle)
                        && z1.Area.height > 32 * zoom
                    )
                        EditSelected();
                    else if (
                        z1.N.Kind == Op.Num
                        || z1.N.Kind == Op.Wait && z1.N.A.Kind == Op.Num
                        || z1.N.Kind == Op.Property && z1.N.A.Kind == Op.Num
                        || z1.N.Kind == Op.Stock
                        || z1.N.Kind == Op.Trait
                        || z1.N.Kind == Op.Hat
                        || z1.N.Kind == Op.Read
                        || z1.N.Kind == Op.Sensor
                        || z1.N.Kind == Op.Measure
                        || z1.N.Kind == Op.Space
                        || z1.N.WidthArgs == 2
                    )
                        EditSelected();
                }
            }
        }

        Node DefaultArg(Node parent) => parent.WantsBool ? Node.Hp() : Node.N(0);

        void ReplaceArg(Zone src, Node n)
        {
            if (src.Slot == 1)
                src.Parent.A = n;
            else
                src.Parent.B = n;
        }

        void RemoveZone(Zone src, bool tail)
        {
            if (src.Input)
            {
                ReplaceArg(src, DefaultArg(src.Parent));
                return;
            }
            if (src.List == null)
            {
                FlowNow.Scripts.Remove(src.N);
                return;
            }
            src.List.RemoveRange(src.Index, tail ? src.List.Count - src.Index : 1);
            FlowNow.Scripts.RemoveAll(h => h.Kind == Op.Loose && h.Body.Count == 0);
        }

        void StartDrag(Zone src, bool single)
        {
            var n = src.N;
            dragging = new Payload
            {
                Original = FlowNow.Copy(),
                Head = n,
                FromPalette = src.Palette,
                Offset = src.Palette ? new Vector2(42, 19) * zoom : start - src.Origin,
            };
            dragging.Chain =
                src.List == null || single || Flow.Graph(n.Kind)
                    ? new List<Node> { n }
                    : src.List.Skip(src.Index).ToList();
            if (!src.Palette)
                RemoveZone(src, !single && !Flow.Graph(n.Kind));
            selected = null;
        }

        void CancelDrag()
        {
            if (dragging != null)
            {
                Card.Code = dragging.Original;
                dragging = null;
                selected = null;
                sim = null;
            }
        }

        void Drop(Vector2 point)
        {
            var d = dragging;
            var n = d.Head;
            var pick = Match(point);
            if (!board.Contains(point) && !(point.x < 305 && point.y >= 160 && !d.FromPalette))
            {
                CancelDrag();
                return;
            }
            if (pick != null)
            {
                if (pick.Input)
                {
                    if (
                        pick.N.Kind != Op.Num
                        && pick.N.Kind != Op.Sensor
                        && pick.N.Kind != Op.Measure
                        && pick.N.Kind != Op.Read
                        && pick.N.Kind != Op.Current
                        && pick.N.Kind != Op.Base
                    )
                        FlowNow.Scripts.Add(
                            pick.N.At(
                                (point.x - board.x - pan.x) / zoom,
                                (point.y - board.y - pan.y) / zoom + 78
                            )
                        );
                    ReplaceArg(pick, n);
                }
                else
                    InsertStack(pick.List, pick.Index, d.Chain);
            }
            else if (board.Contains(point))
            {
                Vector2 p = (point - board.position - pan - d.Offset) / zoom;
                Node root =
                    n.Root || n.Expr ? n
                    : n.Kind == Op.Stock && d.FromPalette ? Node.Make(Op.Hat).With(n)
                    : new Node(Op.Loose) { Body = d.Chain };
                FlowNow.Scripts.Add(
                    root.At(Mathf.Max(-pan.x / zoom + 4, p.x), Mathf.Max(-pan.y / zoom + 14, p.y))
                );
            }
            var after = FlowNow;
            Card.Code = d.Original;
            dragging = null;
            Commit(after, board.Contains(point) ? n : null);
        }

        // Dropping a terminal C block around existing actions keeps them reachable.
        static void InsertStack(List<Node> list, int index, List<Node> chain)
        {
            var last = chain.Last();
            if (last.Kind == Op.Forever && index < list.Count)
            {
                var tail = last.Body;
                while (tail.LastOrDefault()?.Kind == Op.Forever)
                    tail = tail.Last().Body;
                tail.AddRange(list.Skip(index));
                list.RemoveRange(index, list.Count - index);
            }
            list.InsertRange(index, chain);
        }

        static void AppendAction(List<Node> list, Node block)
        {
            while (list.LastOrDefault()?.Kind == Op.Forever)
                list = list.Last().Body;
            list.Add(block);
        }

        void Commit(Flow flow, Node focus)
        {
            try
            {
                flow.Validate();
                Origin?.ValidateGraph(flow);
            }
            catch (Exception e)
            {
                selected = null;
                sim = null;
                Msg(e.Message);
                return;
            }
            Checkpoint();
            if (stockEditing != null && Card == stockDraft)
            {
                var old = Data.Edits.Find(c => c.Id == stockEditing.Id);
                OpenNumbers(stockEditing, old);
            }
            Card.Code = flow;
            reveal = focus;
            selected = focus;
            sim = null;
        }

        void Mutate(Action action, Node focus)
        {
            var before = FlowNow.Copy();
            action();
            var after = FlowNow;
            Card.Code = before;
            Commit(after, focus);
        }

        void Quick(Node n)
        {
            Mutate(
                () =>
                {
                    var dest = zones.LastOrDefault(t => !t.Palette && t.N == selected);
                    if (n.Expr && dest != null && dest.Input && n.Bool == dest.N.Bool)
                    {
                        ReplaceArg(dest, n);
                        return;
                    }
                    if (
                        Flow.Graph(n.Kind)
                        && n.Kind != Op.Bundle
                        && Origin != null
                        && Origin.Owners.TryGetValue(n.Code, out var owner)
                    )
                    {
                        var target = FlowNow
                            .Scripts.Where(root => root.Kind == Op.Hat)
                            .SelectMany(root => root.Walk())
                            .FirstOrDefault(parent =>
                                owner < 0
                                    ? parent.Kind == Op.Bundle && parent.Code == -owner - 1
                                    : (parent.Kind == Op.Module || parent.Kind == Op.Signal)
                                        && parent.Code == owner
                            );
                        if (target != null)
                        {
                            folded.Remove(target);
                            AppendAction(target.Body, n);
                            return;
                        }
                    }
                    if (n.Expr || n.Root)
                    {
                        float x = 45,
                            y = 53;
                        foreach (var root in FlowNow.Scripts)
                        {
                            float floor = zones
                                .Where(zone => zone.Hat == root || zone.N == root)
                                .Select(zone => (zone.Area.yMax - board.y - pan.y) / zoom)
                                .DefaultIfEmpty(root.Y + 63)
                                .Max();
                            y = Math.Max(y, floor + 80);
                        }
                        n.At(x, y);
                        FlowNow.Scripts.Add(n);
                        pan.x = 0;
                        pan.y = Math.Min(0, board.height - 174 - y * zoom);
                    }
                    else
                    {
                        bool trait =
                            n.Kind == Op.Trait
                            || n.Kind == Op.Native
                            || n.Kind == Op.Bundle
                            || n.Kind == Op.Stock;
                        if (selected != null && selected.Branch)
                        {
                            AppendAction(selected.Body, n);
                            return;
                        }
                        if (dest != null && dest.List != null)
                        {
                            InsertStack(dest.List, dest.Index + 1, new List<Node> { n });
                            return;
                        }
                        var hat =
                            selected != null && selected.Kind == Op.Hat
                                ? selected
                                : FlowNow.Scripts.LastOrDefault(b =>
                                    b.Kind == Op.Hat && (n.Kind != Op.Stock || b.Code == 0)
                                );
                        if (hat == null)
                        {
                            hat = Node.Make(
                                    Op.Hat,
                                    n.Kind == Op.Space
                                            ? (
                                                n.Code >= (int)Operation.AimX ? 1
                                                : Mechanics.Target(n) ? 7
                                                : n.Code <= (int)Operation.CancelHit ? 9
                                                : 8
                                            )
                                        : Flow.IsValue(n.Kind) && n.Code >= Flow.Bullet ? 6
                                        : trait || n.Kind == Op.Forever ? 0
                                        : 1
                                )
                                .At(
                                    52 - pan.x / zoom,
                                    70 + FlowNow.Scripts.Count * 126 - pan.y / zoom
                                );
                            FlowNow.Scripts.Add(hat);
                        }
                        if (n.Kind == Op.Stock && hat.Code == 0)
                            hat.Body.Insert(
                                hat.Body.TakeWhile(b =>
                                        b.Kind == Op.Stock
                                        || b.Kind == Op.Trait
                                        || b.Kind == Op.Bundle
                                        || b.Kind == Op.Native
                                    )
                                    .Count(),
                                n
                            );
                        else
                            AppendAction(hat.Body, n);
                    }
                },
                n
            );
        }

        Zone SelectedZone() => zones.LastOrDefault(t => !t.Palette && t.N == selected);

        void DeleteNode()
        {
            var z1 = SelectedZone();
            if (z1 != null)
                Mutate(() => RemoveZone(z1, false), null);
        }

        void Duplicate()
        {
            var src = SelectedZone();
            if (src == null)
                return;
            var copy = selected.Copy();
            Mutate(
                () =>
                {
                    if (src.List != null && copy.Kind != Op.Forever)
                        src.List.Insert(src.Index + 1, copy);
                    else if (copy.Kind == Op.Forever)
                        FlowNow.Scripts.Add(
                            new Node(Op.Loose)
                                .With(copy)
                                .At(
                                    (src.Origin.x - board.x - pan.x) / zoom + 236,
                                    (src.Origin.y - board.y - pan.y) / zoom + 40
                                )
                        );
                    else
                        FlowNow.Scripts.Add(
                            copy.At(
                                (src.Origin.x - board.x - pan.x) / zoom + 55,
                                (src.Origin.y - board.y - pan.y) / zoom + 65
                            )
                        );
                },
                copy
            );
        }

        bool editingDelay;

        Node editTarget,
            draft;
        string valueText = "";

        void EditSelected()
        {
            if (selected == null)
                return;
            picking = false;
            if (Flow.IsValue(selected.Kind))
            {
                BeginPicker(selected);
                return;
            }
            if (selected.Kind == Op.Bundle || selected.Kind == Op.Module)
            {
                if (!folded.Add(selected))
                    folded.Remove(selected);
                return;
            }
            if (selected.Kind == Op.Property && selected.A.Kind == Op.Num)
                selected = selected.A;
            bindingScroll = Vector2.zero;
            if (selected.Kind == Op.Wait && selected.A.Kind == Op.Num)
                selected = selected.A;
            editingDelay = selected.Kind == Op.Num && SelectedZone()?.Parent?.Kind == Op.Wait;
            editTarget = selected;
            draft = selected.Copy();
            valueText = Stat.F(selected.Value);
            popup = 6;
            GUI.FocusControl(null);
            numberKey = "";
        }

        void EditBlock()
        {
            Stroke(R(403, 161, 714, 578), line, panel, 23);
            if (picking)
            {
                TargetPicker();
                return;
            }
            var n = editTarget == null ? null : draft;
            T(
                R(439, 183, 507, 53),
                n == null ? "사용자 변수"
                    : editingDelay ? "몇 초 기다리기"
                    : Name(n),
                25,
                n == null ? purple
                    : editingDelay ? paint[3]
                    : paint[Category(n)],
                true
            );
            if (B(R(1017, 188, 63, 43), "×", soft, 22))
            {
                popup = 0;
                return;
            }
            if (n == null)
            {
                VariableManager();
                return;
            }
            string[] options = null;
            switch (n.Kind)
            {
                case Op.Hat:
                    options = Flow.Events;
                    break;
                case Op.Sensor:
                    options = Flow.Inputs;
                    break;
                case Op.Space:
                    options = Mechanics.Commands;
                    break;
                case Op.Measure:
                    options = Mechanics.Sensors;
                    break;
                case Op.Math:
                    options = Flow.MathOps;
                    break;
                case Op.Logic:
                    options = Flow.LogicOps;
                    break;
                case Op.Compare:
                    options = Flow.Tests;
                    break;
                case Op.Effect:
                    options = Flow.Actions;
                    break;
                case Op.VarScale:
                case Op.VarReset:
                case Op.Assign:
                case Op.Add:
                case Op.Read:
                    options = FlowNow.Names;
                    break;
            }
            bool number = n.Kind == Op.Trait || n.Kind == Op.Num || n.Kind == Op.Hat && n.Code > 0;
            if (options == FlowNow.Names || n.Kind == Op.Measure || n.Kind == Op.Space)
            {
                bindingScroll = GUI.BeginScrollView(
                    R(440, 265, 645, 326),
                    bindingScroll,
                    R(0, 0, 619, Math.Max(325, (options.Length + 1) / 2 * 51))
                );
                for (int j = 0; j < options.Length; j++)
                    if (
                        B(
                            R(j % 2 * 307, j / 2 * 51, 300, 45),
                            options[j],
                            n.Code == j ? paint[Category(n)] : soft
                        )
                    )
                    {
                        n.Code = j;
                        if (n.Kind == Op.Space)
                            n.A = n.WidthArgs == 0 ? null : n.A ?? Node.N(1);
                    }
                GUI.EndScrollView();
            }
            else if (options != null)
            {
                int cols = options.Length > 6 ? 3 : 2;
                float w = 638f / cols;
                for (int i = 0; i < options.Length; i++)
                    if (
                        B(
                            R(444 + (i % cols) * w, 264 + i / cols * 58, w - 10, 49),
                            options[i],
                            n.Code == i ? paint[Category(n)] : soft
                        )
                    )
                    {
                        n.Code = i;
                        if (n.Kind == Op.Effect)
                        {
                            if (n.WidthArgs == 0)
                                n.A = null;
                            else if (n.A == null)
                                n.A = Node.N(10);
                        }
                        if (n.Kind == Op.Hat && i == 0)
                        {
                            n.Value = 1;
                            valueText = "1";
                        }
                    }
            }
            if (number && (n.Kind != Op.Hat || n.Code != 0))
            {
                int y = options == null ? 339 : 505;
                string title =
                    editingDelay ? "대기 시간 (초)"
                    : n.Kind == Op.Hat ? "발동 주기 (회)"
                    : n.Kind == Op.Num ? "숫자"
                    : Stat.All[n.Code].Multiply ? "적용 배율"
                    : "가산 수치";
                T(R(447, y, 172, 58), title, 18, white, true);
                float delta =
                    editingDelay ? .1f
                    : n.Kind == Op.Trait && !Stat.All[n.Code].Integer ? .05f
                    : 1;
                if (B(R(622, y, 62, 58), "−", soft, 24))
                    valueText = Stat.F(n.Value - delta);
                valueText = Field(R(695, y, 300, 58), valueText, 12, "value", 24);
                if (B(R(1006, y, 62, 58), "+", soft, 24))
                    valueText = Stat.F(n.Value + delta);
                if (
                    float.TryParse(
                        valueText.Replace(',', '.'),
                        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out float value
                    )
                )
                {
                    n.Value =
                        editingDelay ? Mathf.Clamp(value, 0, Machine.MaxWait)
                        : n.Kind == Op.Trait ? Stat.All[n.Code].Limit(value)
                        : n.Kind == Op.Hat ? Mathf.Clamp(Mathf.Round(value), 1, 99)
                        : Mathf.Clamp(value, -100000, 100000);
                }
                if (n.Kind == Op.Trait && Stat.All[n.Code].Multiply)
                {
                    float[] multipliers = { -2, -1, -.5f, .5f, 1, 2 };
                    for (int j = 0; j < multipliers.Length; j++)
                    {
                        var x = multipliers[j];
                        if (
                            B(
                                R(446 + j * 106, 460, 97, 46),
                                "× " + Stat.F(x),
                                Mathf.Approximately(x, n.Value) ? mint : soft,
                                16
                            )
                        )
                        {
                            n.Value = x;
                            valueText = Stat.F(x);
                            GUI.FocusControl(null);
                        }
                    }
                }
                if (editingDelay)
                {
                    var presets = new[] { .1f, .25f, .5f, 1, 2, 5 };
                    for (int i = 0; i < presets.Length; i++)
                    {
                        var sec = presets[i];
                        if (
                            B(
                                R(446 + i * 106, 460, 97, 46),
                                Stat.F(sec) + "초",
                                Mathf.Approximately(n.Value, sec) ? paint[3] : soft,
                                16
                            )
                        )
                        {
                            n.Value = sec;
                            valueText = Stat.F(sec);
                        }
                    }
                    T(R(447, y + 62, 172, 34), "0 – 3,600초", 15, muted);
                }
                T(
                    R(622, y + 62, 450, 34),
                    "적용값   " + Stat.F(n.Value) + (editingDelay ? "초" : ""),
                    16,
                    muted,
                    true,
                    End
                );
            }
            if (n.Kind == Op.Stock)
            {
                if (StockEditor(n))
                    return;
            }
            else if (options == null && !number)
            {
                if (n.A != null)
                {
                    T(R(449, 313, 580, 40), "입력 블록", 17, muted, true);
                    if (B(R(446, 382, 624, 52), Name(n.A), paint[Category(n.A)]))
                    {
                        selected = editTarget.A;
                        EditSelected();
                        return;
                    }
                }
                if (B(R(446, 464, 624, 54), "블록 복제"))
                {
                    popup = 0;
                    Duplicate();
                    return;
                }
            }
            if (B(R(446, 636, 168, 55), "삭제", C(0x6B3240)))
            {
                popup = 0;
                DeleteNode();
                return;
            }
            if (B(R(628, 636, 151, 55), "취소"))
            {
                popup = 0;
                return;
            }
            if (
                B(R(794, 636, 278, 55), "적용", mint)
                || Event.current.type == EventType.KeyDown
                    && Event.current.keyCode == KeyCode.Return
            )
            {
                if (Event.current.type == EventType.KeyDown)
                    Event.current.Use();
                popup = 0;
                Mutate(
                    () =>
                    {
                        editTarget.Code = n.Code;
                        editTarget.Value = n.Value;
                        editTarget.A = n.A;
                        editTarget.B = n.B;
                    },
                    editTarget
                );
                GUI.FocusControl(null);
            }
        }
    }
}
