using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kixha
{
    public enum Op : byte
    {
        Hat,
        Trait,
        If,
        Repeat,
        Effect,
        Assign,
        Add,
        Stop,
        Num,
        Sensor,
        Read,
        Math,
        Compare,
        Logic,
        Loose,

        // Append only: opcodes are stored in .cardpack files.
        Forever,
        Wait,
        Native,
        Set,
        Increase,
        Scale,
        Reset,
        Current,
        Base,
        Trail,
        Bundle,
        Module,
        Property,
        Signal,
        Call,
        VarReset,
        VarScale,
        Space,
        Measure,
        Stock,
    }

    public sealed class Node
    {
        public Op Kind;
        public string StockId;

        public static Node Card(string id, int mode = 0) =>
            new Node(Op.Stock, mode) { StockId = id };

        public int Code;
        public float Value,
            X,
            Y;
        public Node A,
            B;
        public List<Node> Body = new List<Node>(),
            Else = new List<Node>();

        public Node(Op op, int code = 0, float value = 0, Node a = null, Node b = null)
        {
            Kind = op;
            Code = code;
            Value = value;
            A = a;
            B = b;
        }

        public bool Bool => Kind == Op.Compare || Kind == Op.Logic;
        public bool Expr =>
            Kind >= Op.Num && Kind <= Op.Logic
            || Kind == Op.Current
            || Kind == Op.Base
            || Kind == Op.Measure;
        public bool Branch =>
            Kind == Op.If
            || Kind == Op.Repeat
            || Kind == Op.Forever
            || Kind == Op.Bundle
            || Kind == Op.Module
            || Kind == Op.Signal;
        public bool Root => Kind == Op.Hat || Kind == Op.Loose;
        public int WidthArgs =>
            Kind == Op.Math || Kind == Op.Logic || Kind == Op.Compare ? 2
            : Kind == Op.Assign
            || Kind == Op.Set
            || Kind == Op.Increase
            || Kind == Op.Scale
            || Kind == Op.VarScale
            || Kind == Op.Space && Mechanics.HasInput(Code)
            || Kind == Op.Property
            || Kind == Op.Add
            || Kind == Op.Repeat
            || Kind == Op.Wait
            || Kind == Op.If
            || Kind == Op.Effect && Flow.HasAmount(Code)
                ? 1
            : 0;
        public bool WantsBool => Kind == Op.If || Kind == Op.Logic;

        public Node At(float x, float y)
        {
            X = x;
            Y = y;
            return this;
        }

        public Node With(params Node[] steps)
        {
            Body.AddRange(steps);
            return this;
        }

        public Node Otherwise(params Node[] steps)
        {
            Else.AddRange(steps);
            return this;
        }

        public Node Copy()
        {
            var copy = (Node)MemberwiseClone();
            copy.A = A?.Copy();
            copy.B = B?.Copy();
            copy.Body = Body.Select(n => n.Copy()).ToList();
            copy.Else = Else.Select(n => n.Copy()).ToList();
            return copy;
        }

        public IEnumerable<Node> Walk()
        {
            yield return this;
            foreach (var n in new[] { A, B }.Concat(Body).Concat(Else))
                if (n != null)
                    foreach (var item in n.Walk())
                        yield return item;
        }

        public static Node N(float v) => new Node(Op.Num, 0, v);

        public static Node Hp(float threshold = 50) =>
            new Node(Op.Compare, 1, 0, new Node(Op.Sensor), N(threshold));

        public static Node Make(Op kind, int code = 0)
        {
            var n = new Node(kind, code);
            if (kind == Op.Hat)
                n.Value = 1;
            if (kind == Op.Trait)
            {
                var s = Stat.All[code];
                n.Value =
                    s.Multiply ? (code == 1 || code == 2 || code == 26 ? .8f : 1.2f)
                    : s.Integer ? 1
                    : .1f;
            }
            if (n.WidthArgs > 0)
                n.A = n.WantsBool
                    ? Hp()
                    : N(
                        kind == Op.Repeat ? 3
                        : kind == Op.Effect ? 10
                        : kind == Op.Assign ? 0
                        : 1
                    );
            if (n.WidthArgs == 2)
                n.B = n.WantsBool ? Hp(25) : N(2);
            return n;
        }
    }

    public sealed class Flow
    {
        public static readonly string[] Events =
        {
            "카드를 얻었을 때",
            "방어했을 때",
            "명중했을 때",
            "피격됐을 때",
            "재장전했을 때",
            "발사했을 때",
            "탄환이 생겼을 때",
            "탄환 비행 중",
            "탄환이 충돌했을 때",
            "충돌 경로를 검사할 때",
            "도탄 직후",
        };
        public static readonly string[] Actions =
        {
            "체력 회복",
            "방어 즉시 충전",
            "탄창 채우기",
            "최대 체력 % 회복",
            "위로 튀기",
            "가로 속도 반전",
            "추가 점프 지급",
            "오른쪽으로 밀기",
            "왼쪽으로 밀기",
            "공중 정지",
            "방어 지급",
        };
        public static readonly string[] NativeNames =
        {
            "탄환 특수 효과",
            "방어 특수 효과",
            "플레이어 특수 효과",
            "전용 투사체",
            "방어 관통",
            "벽 관통",
            "충전 발사",
            "기본 무기 고정",
            "자동 발사 해제",
            "피격 시 초기화",
            "자동 재장전 해제",
            "자동 방어",
            "탄환 색상",
        };
        public static readonly string[] Inputs =
        {
            "체력 %",
            "현재 체력",
            "최대 체력",
            "남은 탄약",
            "탄창 크기",
            "남은 점프",
            "가로 속도",
            "세로 속도",
            "발동 횟수",
            "반복 순서",
            "지면 여부",
            "비행 거리",
            "이번 이동 거리",
            "프레임 시간",
            "비행 시간",
            "명중 후 경과 시간",
        };
        public static readonly string[] MathOps =
        {
            "+",
            "−",
            "×",
            "÷",
            "나머지",
            "최솟값",
            "최댓값",
            "거듭제곱",
            "벡터 길이",
            "방향각 °",
        };
        public static readonly string[] Tests = { "<", "≤", "=", "≥", ">", "≠" };
        public static readonly string[] LogicOps = { "그리고", "또는" };

        public static Node Growth(Flow flow)
        {
            string name = "성장 배율";
            int j = 1;
            while (flow.Names.Contains(name))
                name = "성장 배율 " + (++j);
            int factor = flow.AddVariable(name, 1, true);
            var step = new Node(Op.Math, 2, 0, new Node(Op.Sensor, 12), new Node(Op.Sensor, 13));
            var gain = new Node(Op.Math, 0, 0, Node.N(1), new Node(Op.Math, 2, 0, step, Node.N(4)));
            return Node.Make(Op.Hat, 7)
                .With(
                    new Node(
                        Op.If,
                        0,
                        0,
                        new Node(Op.Compare, 1, 0, new Node(Op.Sensor, 11), Node.N(40))
                    )
                        .With(
                            new Node(Op.Assign, factor, 0, gain),
                            new Node(Op.Scale, Bullet + 1, 0, new Node(Op.Read, factor)),
                            new Node(Op.Scale, Bullet + 2, 0, new Node(Op.Read, factor)),
                            Node.Make(Op.Trail)
                        )
                        .Otherwise(Node.Make(Op.Stop))
                );
        }

        public const int Health = 90,
            Bullet = 100,
            MaxVars = 128;

        public static Node ConditionalBoost(Flow f, string card)
        {
            bool hp = card == "Pristine perseverence";
            string Unique(string name)
            {
                int j = 0;
                var t = name;
                while (f.Names.Contains(t))
                    t = name + " " + (++j);
                return t;
            }
            int on = f.AddVariable(Unique("강화 중"));
            var condition = new Node(
                Op.Compare,
                hp ? 3 : 0,
                0,
                new Node(Op.Sensor, hp ? 0 : 15),
                Node.N(hp ? 90 : 3)
            );
            Node Gate(int flag) =>
                new Node(
                    Op.If,
                    0,
                    0,
                    new Node(Op.Compare, 2, 0, new Node(Op.Read, on), Node.N(flag))
                );
            var enter = Gate(0).With(new Node(Op.Assign, on, 0, Node.N(1)));
            var leave = Gate(1).With(new Node(Op.Assign, on, 0, Node.N(0)));
            void Boost(int id, float factor)
            {
                var variable = f.AddVariable(Unique(TargetName(id) + " 배율"), factor);
                enter.With(new Node(Op.Scale, id, 0, new Node(Op.Read, variable)));
                leave.With(
                    new Node(
                        Op.Scale,
                        id,
                        0,
                        new Node(Op.Math, 3, 0, Node.N(1), new Node(Op.Read, variable))
                    )
                );
            }
            if (card == "TasteOfBlood")
            {
                Boost(17, 1.5f);
                Boost(18, 1.25f);
            }
            else
            {
                Boost(16, hp ? 5 : 3);
                Boost(Health, hp ? 5 : 3);
                if (hp)
                    Boost(21, .85f);
            }
            return Node.Make(Op.Hat)
                .With(
                    Node.Make(Op.Forever)
                        .With(new Node(Op.If, 0, 0, condition).With(enter).Otherwise(leave))
                );
        }

        public static readonly string[] BulletNames =
        {
            "탄환 크기",
            "피해량",
            "흔들림",
            "속도",
            "중력",
            "저항",
            "밀치기",
            "둔화",
            "비행 시간 배율",
            "체력 비례 피해",
            "탄환 피해 배율",
            "충돌 반경",
            "궤적 너비",
            "속도 X",
            "속도 Y",
            "위치 X",
            "위치 Y",
            "남은 도탄",
            "도탄 속도 배율",
            "도탄 피해 배율",
        };

        public static string TargetName(int code) =>
            code == Health ? "현재 체력"
            : code >= Bullet ? "이 탄환 · " + BulletNames[code - Bullet]
            : Stat.All[code].Name;

        public static bool IsValue(Op op) => op >= Op.Set && op <= Op.Base;

        public static bool IsVariable(Op op) =>
            op == Op.Assign
            || op == Op.Read
            || op == Op.Add
            || op == Op.VarReset
            || op == Op.VarScale;

        public static bool Graph(Op op) => op >= Op.Bundle && op <= Op.Call;

        public static int ShotTrait(int key)
        {
            switch (key)
            {
                case 11:
                    return 100;
                case 0:
                    return 101;
                case 5:
                    return 103;
                case 9:
                    return 104;
                case 36:
                    return 105;
                case 10:
                    return 106;
                case 15:
                    return 107;
                case 38:
                    return 108;
                case 14:
                    return 109;
                case 32:
                    return 110;
                default:
                    return -1;
            }
        }

        public static bool Flight(Node root) =>
            root.Kind == Op.Hat
            && (
                root.Code >= 6
                || root.Code == 5
                    && root.Walk()
                        .Any(n =>
                            IsValue(n.Kind) && n.Code >= Bullet
                            || n.Kind == Op.Trait && n.Code == 11
                            || n.Kind == Op.Trail
                            || n.Kind == Op.Space
                            || n.Kind == Op.Measure
                        )
            );

        public float[] Defaults = new float[4];
        public bool[] Local = new bool[4];

        public int AddVariable(string name, float value = 0, bool bullet = false)
        {
            if (
                Names.Length >= MaxVars
                || Names.Contains(name)
                || !ValidName(name)
                || !(Math.Abs(value) <= 100000)
            )
                throw new InvalidDataException("변수 이름과 시작값을 확인하세요.");
            Names = Names.Concat(new[] { name }).ToArray();
            Defaults = Defaults.Concat(new[] { value }).ToArray();
            Local = Local.Concat(new[] { bullet }).ToArray();
            return Names.Length - 1;
        }

        public bool RemoveVariable(int id)
        {
            var variables = Scripts
                .SelectMany(n => n.Walk())
                .Where(n => IsVariable(n.Kind))
                .ToList();
            if (
                id < 0
                || id >= Names.Length
                || Names.Length == 1
                || variables.Any(n => n.Code == id)
            )
                return false;
            Names = Names.Where((_, i) => i != id).ToArray();
            Defaults = Defaults.Where((_, i) => i != id).ToArray();
            Local = Local.Where((_, i) => i != id).ToArray();
            foreach (var n in variables)
                if (n.Code > id)
                    n.Code--;
            return true;
        }

        public static bool ValidName(string v) =>
            !string.IsNullOrWhiteSpace(v)
            && v.Length <= 16
            && !v.Any(ch => char.IsControl(ch) || ch == '<' || ch == '>');

        public string[] Names = { "에너지", "연속", "충전", "기록" };
        public List<Node> Scripts = new List<Node>();

        public static bool HasAmount(int code) =>
            code == 0 || code == 3 || code == 4 || code >= 6 && code <= 8;

        public Flow Copy() =>
            new Flow
            {
                Names = (string[])Names.Clone(),
                Defaults = (float[])Defaults.Clone(),
                Local = (bool[])Local.Clone(),
                Scripts = Scripts.Select(n => n.Copy()).ToList(),
            };

        public static Flow ConvertLegacy(IEnumerable<Step> steps)
        {
            var f = new Flow();
            var init = Node.Make(Op.Hat).At(48, 48);
            foreach (var s in steps.Where(s => s.When == 0))
                init.With(new Node(Op.Trait, s.Id, s.Value));
            if (init.Body.Count > 0)
                f.Scripts.Add(init);
            float y = 48 + (init.Body.Count > 0 ? 100 + init.Body.Count * 46 : 0);
            foreach (var s in steps.Where(s => s.When != 0))
            {
                var hat = new Node(Op.Hat, s.When, s.Every).At(48, y);
                var act = Node.Make(Op.Effect, s.Id - Step.Heal);
                if (act.A != null)
                    act.A.Value = s.Value;
                hat.With(s.Hp == 100 ? act : new Node(Op.If, 0, 0, Node.Hp(s.Hp)).With(act));
                f.Scripts.Add(hat);
                y += s.Hp == 100 ? 142 : 270;
            }
            if (f.Scripts.Count == 0)
                f.Scripts.Add(init);
            return f;
        }

        public static Flow Combo()
        {
            var f = new Flow();
            f.Scripts.Add(
                Node.Make(Op.Hat, 2)
                    .At(46, 54)
                    .With(
                        Node.Make(Op.Add),
                        new Node(
                            Op.If,
                            0,
                            0,
                            new Node(Op.Compare, 3, 0, new Node(Op.Read), Node.N(3))
                        )
                            .With(Node.Make(Op.Effect, 1), Node.Make(Op.Assign))
                            .Otherwise(
                                new Node(
                                    Op.Effect,
                                    0,
                                    0,
                                    new Node(Op.Math, 2, 0, new Node(Op.Read), Node.N(3))
                                )
                            )
                    )
            );
            f.Scripts.Add(
                Node.Make(Op.Hat, 1)
                    .At(46, 458)
                    .With(
                        new Node(Op.If, 0, 0, Node.Hp())
                            .With(Node.Make(Op.Effect, 4))
                            .Otherwise(Node.Make(Op.Effect, 5))
                    )
            );
            return f;
        }

        public IEnumerable<Node> Initial() =>
            Scripts
                .Where(n => n.Kind == Op.Hat && n.Code == 0)
                .SelectMany(n =>
                    n.Body.TakeWhile(b =>
                        b.Kind == Op.Native
                        || b.Kind == Op.Bundle
                        || b.Kind == Op.Trait
                        || b.Kind == Op.Stock
                    )
                );

        public IEnumerable<Step> Traits() =>
            Initial().Where(n => n.Kind == Op.Trait).Select(n => new Step(n.Code, n.Value));

        public IEnumerable<string> Summaries() =>
            Scripts
                .Where(n =>
                    n.Kind == Op.Hat
                    && (n.Code > 0 || n.Walk().Any(b => b.Kind == Op.Forever || b.Kind == Op.Wait))
                )
                .Select(n =>
                    Events[n.Code]
                    + (n.Value > 1 ? " (" + n.Value + "회)" : "")
                    + (n.Walk().Any(b => b.Kind == Op.Forever) ? " · 항상 반복" : "")
                    + " → "
                    + string.Join(
                        " / ",
                        n.Walk()
                            .Where(b =>
                                b.Kind == Op.Effect
                                || b.Kind == Op.Trait
                                || b.Kind == Op.Native
                                || b.Kind == Op.Wait
                                || b.Kind == Op.Space
                                || IsValue(b.Kind) && !b.Expr
                                || b.Kind == Op.Bundle
                            )
                            .Select(b =>
                                b.Kind == Op.Trait ? Stat.All[b.Code].Name
                                : b.Kind == Op.Wait ? "기다리기"
                                : b.Kind == Op.Space ? Mechanics.Commands[b.Code]
                                : IsValue(b.Kind) ? TargetName(b.Code)
                                : b.Kind == Op.Native || b.Kind == Op.Bundle ? NativeNames[b.Code]
                                : Actions[b.Code]
                            )
                            .Distinct()
                            .Take(3)
                    )
                );

        public const int MaxNodes = 4096,
            MaxDepth = 48;

        static void Require(bool ok)
        {
            if (!ok)
                throw new InvalidDataException("블록 연결 또는 실행 한도를 확인하세요.");
        }

        public void Validate()
        {
            Require(
                Names.Length > 0
                    && Names.Length <= MaxVars
                    && Names.Length == Defaults.Length
                    && Names.Length == Local.Length
                    && Names.All(ValidName)
                    && Names.Distinct().Count() == Names.Length
                    && Defaults.All(v => Math.Abs(v) <= 100000)
            );
            int count = 0;
            foreach (var root in Scripts)
            {
                Require(root.Root || root.Expr);
                Check(root, 0, ref count);
            }
        }

        void Check(Node n, int depth, ref int count)
        {
            Require(depth <= MaxDepth && ++count <= MaxNodes);
            Require(
                Math.Abs(n.X) <= 50000 && Math.Abs(n.Y) <= 50000 && Math.Abs(n.Value) <= 100000
            );
            int max = 1;
            switch (n.Kind)
            {
                case Op.Hat:
                    max = Events.Length;
                    Require(
                        depth == 0
                            && n.Value >= 1
                            && n.Value <= 99
                            && n.Value == (int)n.Value
                            && (n.Code != 0 || n.Value == 1)
                    );
                    break;
                case Op.Forever:
                    Require(n.Value == 0);
                    break;
                case Op.Wait:
                    if (n.A?.Kind == Op.Num)
                        Require(n.A.Value >= 0 && n.A.Value <= Machine.MaxWait);
                    break;
                case Op.Loose:
                    Require(depth == 0);
                    break;
                case Op.Set:
                case Op.Increase:
                case Op.Scale:
                case Op.Reset:
                case Op.Current:
                case Op.Base:
                    max = Bullet + BulletNames.Length;
                    Require(n.Code == Health || n.Code < Stat.All.Length || n.Code >= Bullet);
                    break;
                case Op.Trail:
                    break;
                case Op.Module:
                case Op.Property:
                case Op.Signal:
                case Op.Call:
                    max = 65536;
                    break;
                case Op.Bundle:
                case Op.Native:
                    max = NativeNames.Length;
                    Require(n.Value == 0);
                    break;
                case Op.Trait:
                    max = Stat.All.Length;
                    Require(
                        n.Code >= 0 && n.Code < max && Stat.All[n.Code].Limit(n.Value) == n.Value
                    );
                    break;
                case Op.Effect:
                    max = Actions.Length;
                    break;
                case Op.Add:
                case Op.Read:
                case Op.Assign:
                case Op.VarScale:
                case Op.VarReset:
                    max = Names.Length;
                    break;
                case Op.Math:
                    max = MathOps.Length;
                    break;
                case Op.Compare:
                    max = Tests.Length;
                    break;
                case Op.Stock:
                    max = 3;
                    Require(
                        n.Value == 0
                            && !string.IsNullOrWhiteSpace(n.StockId)
                            && n.StockId.Length <= 160
                            && !n.StockId.Any(ch => char.IsControl(ch) || ch == '<' || ch == '>')
                    );
                    break;
                case Op.Space:
                    max = Mechanics.Commands.Length;
                    break;
                case Op.Measure:
                    max = Mechanics.Sensors.Length;
                    break;
                case Op.Sensor:
                    max = Inputs.Length;
                    break;
                case Op.Logic:
                    max = LogicOps.Length;
                    break;
                case Op.Stop:
                case Op.Num:
                case Op.If:
                case Op.Repeat:
                    break;
                default:
                    Require(false);
                    break;
            }
            Require(n.Code >= 0 && n.Code < max);
            Require((n.WidthArgs > 0) == (n.A != null) && (n.WidthArgs > 1) == (n.B != null));
            foreach (var arg in new[] { n.A, n.B })
                if (arg != null)
                {
                    Require(arg.Expr && arg.Bool == n.WantsBool);
                    Check(arg, depth + 1, ref count);
                }
            Require(
                (n.Root || n.Branch || n.Body.Count == 0) && (n.Kind == Op.If || n.Else.Count == 0)
            );
            // A forever block ends the stack. Nothing can run below it.
            for (int i = 0; i + 1 < n.Body.Count; i++)
                Require(n.Body[i].Kind != Op.Forever);
            for (int i = 0; i + 1 < n.Else.Count; i++)
                Require(n.Else[i].Kind != Op.Forever);
            foreach (var child in n.Body.Concat(n.Else))
            {
                Require(!child.Root && !child.Expr);
                Check(child, depth + 1, ref count);
            }
        }

        public void Write(BinaryWriter w, bool extended = false)
        {
            if (extended)
            {
                w.Write(Names.Length);
                for (int i = 0; i < Names.Length; i++)
                {
                    w.Write(Defaults[i]);
                    w.Write(Local[i]);
                }
            }
            foreach (var v in Names)
                w.Write(v);
            WriteNodes(w, Scripts);
        }

        static void WriteNodes(BinaryWriter w, List<Node> nodes)
        {
            w.Write(nodes.Count);
            foreach (var n in nodes)
                WriteOne(w, n);
        }

        static void WriteOne(BinaryWriter w, Node n)
        {
            w.Write((byte)n.Kind);
            w.Write(n.Code);
            w.Write(n.Value);
            w.Write(n.X);
            w.Write(n.Y);
            if (n.Kind == Op.Stock)
                w.Write(n.StockId);
            if (n.A != null)
                WriteOne(w, n.A);
            if (n.B != null)
                WriteOne(w, n.B);
            WriteNodes(w, n.Body);
            WriteNodes(w, n.Else);
        }

        public static Flow Read(BinaryReader r, bool extended = false)
        {
            var f = new Flow();
            if (extended)
            {
                int len = r.ReadInt32();
                Require(len >= 1 && len <= MaxVars);
                f.Names = new string[len];
                f.Defaults = new float[len];
                f.Local = new bool[len];
                for (int i = 0; i < len; i++)
                {
                    f.Defaults[i] = r.ReadSingle();
                    f.Local[i] = r.ReadBoolean();
                }
            }
            for (int i = 0; i < f.Names.Length; i++)
                f.Names[i] = r.ReadString();
            int count = 0;
            f.Scripts = ReadList(r, 0, ref count);
            f.Validate();
            return f;
        }

        static List<Node> ReadList(BinaryReader r, int depth, ref int count)
        {
            int len = r.ReadInt32();
            Require(len >= 0 && len <= MaxNodes - count);
            var result = new List<Node>();
            for (int i = 0; i < len; i++)
                result.Add(ReadOne(r, depth, ref count));
            return result;
        }

        static Node ReadOne(BinaryReader r, int depth, ref int count)
        {
            Require(++count <= MaxNodes && depth <= MaxDepth);
            var n = new Node((Op)r.ReadByte(), r.ReadInt32(), r.ReadSingle()).At(
                r.ReadSingle(),
                r.ReadSingle()
            );
            if (n.Kind == Op.Stock)
                n.StockId = r.ReadString();
            if (n.WidthArgs > 0)
                n.A = ReadOne(r, depth + 1, ref count);
            if (n.WidthArgs > 1)
                n.B = ReadOne(r, depth + 1, ref count);
            n.Body = ReadList(r, depth + 1, ref count);
            n.Else = ReadList(r, depth + 1, ref count);
            return n;
        }
    }

    public sealed class Machine
    {
        public readonly Flow Program;
        public readonly float[] Vars,
            Inputs = new float[Flow.Inputs.Length];
        readonly float[] shared;
        public Func<int, float> ReadValue;
        public Action<int, float> WriteValue;
        public Func<Sense, float> Measure;
        public Action<Operation, float> Space;
        public Action RefreshTrail;
        public Action<Node, float> Configure;
        readonly Dictionary<int, (float scale, float offset)> shotDefaults =
            new Dictionary<int, (float, float)>();

        public void ApplyDefaults(Machine source)
        {
            foreach (var pair in source.shotDefaults)
                Change(Op.Set, pair.Key, ReadStat(pair.Key) * pair.Value.scale + pair.Value.offset);
        }

        public readonly Dictionary<int, float> Values = new Dictionary<int, float>();
        readonly Dictionary<int, float> baseline = new Dictionary<int, float>();
        public int Shots;
        public string CardId;
        public readonly bool HasShots;
        public bool PerShot => shared != null;

        public float ReadVar(int id) =>
            shared != null && !Program.Local[id] ? shared[id] : Vars[id];

        public float ReadStat(int id, bool original = false)
        {
            if (original && baseline.TryGetValue(id, out var saved))
                return saved;
            float v =
                ReadValue != null ? ReadValue(id)
                : Values.TryGetValue(id, out var current) ? current
                : id == Flow.Health ? Inputs[1]
                : id >= Flow.Bullet ? 1
                : Stat.All[id].Default;
            if (float.IsNaN(v) || float.IsInfinity(v))
                v = 0;
            if (!baseline.ContainsKey(id))
                baseline[id] = v;
            return v;
        }

        public void Change(Op op, int id, float v)
        {
            if (!PerShot && id >= Flow.Bullet)
            {
                (float scale, float offset) pair = shotDefaults.TryGetValue(id, out var saved)
                    ? saved
                    : (1f, 0f);
                if (op == Op.Reset)
                    shotDefaults.Remove(id);
                else if (op == Op.Set)
                    shotDefaults[id] = (0, v);
                else if (op == Op.Scale)
                    shotDefaults[id] = (Clamp(pair.scale * v), Clamp(pair.offset * v));
                else
                    shotDefaults[id] = (pair.scale, Clamp(pair.offset + v));
            }
            float old = ReadStat(id);
            float next = Clamp(
                op == Op.Reset ? ReadStat(id, true)
                : op == Op.Scale ? old * v
                : op == Op.Increase ? old + v
                : v
            );
            if (id == Flow.Health)
                Inputs[1] = next;
            Values[id] = next;
            WriteValue?.Invoke(id, next);
        }

        readonly int[] counts = new int[Flow.Events.Length];
        public Action<Node> Visit;
        public Action<int, float> Act,
            Modify;
        public Action<int> Attach;
        public Action<Node> UseStock;
        readonly HashSet<Node> activated;

        public bool ActiveStock(Node n) => activated.Contains(n);

        readonly HashSet<Node> initial;

        public Machine(Flow program, Machine parent = null)
        {
            Program = program;
            activated = parent?.activated ?? new HashSet<Node>();
            Vars = (float[])program.Defaults.Clone();
            shared = parent?.Vars;
            HasShots = program.Scripts.Any(h =>
                Flow.Flight(h) || h.Walk().Any(n => Flow.IsValue(n.Kind) && n.Code >= Flow.Bullet)
            );
            if (parent != null)
            {
                Act = parent.Act;
                Modify = parent.Modify;
                Visit = parent.Visit;
                Attach = parent.Attach;
                UseStock = parent.UseStock;
                Configure = parent.Configure;
                Array.Copy(parent.Inputs, Inputs, Inputs.Length);
                counts[6] = counts[5] = parent.Shots++;
            }

            initial = new HashSet<Node>(program.Initial());
            Inputs[1] = Inputs[2] = 100;
            Inputs[3] = Inputs[4] = 3;
            Inputs[5] = 1;
            Inputs[10] = 1;
        }

        static float Clamp(float n, float min = -100000, float max = 100000) =>
            float.IsNaN(n) ? 0 : Math.Max(min, Math.Min(max, n));

        public const float MaxWait = 3600;

        // Save control flow separately for each event. Frame storage is reused even when a
        // forever block contains a branch on every frame.
        sealed class Frame
        {
            public Node Owner;
            public List<Node> Body;
            public int Next,
                Iteration,
                Count;
            public float OuterIndex;
            public bool Yielded;
        }

        sealed class Script
        {
            public Action<int> Invoke;
            public Node Hat,
                Waiting,
                Forever;
            public float Trigger,
                Index,
                Duration;
            public double Remaining;
            readonly List<Frame> frames = new List<Frame>();
            public int Depth;
            public Frame Top => frames[Depth - 1];

            public void Push(Node n, List<Node> body, int count = 1)
            {
                if (Depth == frames.Count)
                    frames.Add(new Frame());
                var frame = frames[Depth++];
                frame.Body = body;
                frame.Owner = n;
                frame.Count = count;
                frame.OuterIndex = Index;
                frame.Next = frame.Iteration = 0;
                frame.Yielded = false;
            }

            public void MarkWait()
            {
                for (int i = Depth - 1; i >= 0; i--)
                    if (frames[i].Owner.Kind == Op.Forever)
                    {
                        frames[i].Yielded = true;
                        break;
                    }
            }
        }

        readonly List<Script> active = new List<Script>();
        public int Running => active.Count;

        public float Progress(Node block)
        {
            foreach (var script in active)
                if (script.Waiting == block || script.Forever == block)
                    return script.Duration <= 0
                        ? 1
                        : Clamp(1f - (float)script.Remaining / script.Duration, 0, 1);
            return -1;
        }

        bool RunningHat(Node hat)
        {
            foreach (var script in active)
                if (script.Hat == hat)
                    return true;
            return false;
        }

        // Resume at most once per stack and tick. Never replay a backlog after a long frame.
        public void Tick(float seconds, Action<Machine> refresh = null)
        {
            if (!(seconds > 0) || float.IsInfinity(seconds))
                return;
            bool refreshed = false;
            for (int i = 0; i < active.Count; i++)
            {
                var script = active[i];
                script.Remaining -= seconds;
                if (script.Remaining > 0.000001)
                    continue;
                if (!refreshed)
                {
                    refresh?.Invoke(this);
                    refreshed = true;
                }
                double overrun = script.Duration > 0 ? Math.Max(0, -script.Remaining) : 0;
                if (!Resume(script))
                {
                    active.RemoveAt(i--);
                    continue;
                }
                if (overrun < script.Duration)
                    script.Remaining -= overrun;
            }
            Inputs[9] = 0;
        }

        public void Signal(Node signal, Action<int> invoke)
        {
            if (RunningHat(signal))
                return;
            var script = new Script
            {
                Hat = signal,
                Trigger = 1,
                Invoke = invoke,
            };
            script.Push(signal, signal.Body);
            if (Resume(script))
                active.Add(script);
        }

        public void Fire(int code)
        {
            int count = ++counts[code];
            foreach (var h in Program.Scripts)
                if (
                    h.Kind == Op.Hat
                    && h.Code == code
                    && (code != 5 || Flow.Flight(h) == PerShot)
                    && count % (int)h.Value == 0
                    && !RunningHat(h)
                )
                {
                    Visit?.Invoke(h);
                    var script = new Script { Hat = h, Trigger = count };
                    script.Push(h, h.Body);
                    if (Resume(script))
                        active.Add(script);
                }
            Inputs[9] = 0;
        }

        public float Eval(Node n)
        {
            Visit?.Invoke(n);
            switch (n.Kind)
            {
                case Op.Measure:
                    return Clamp(Measure?.Invoke((Sense)n.Code) ?? 0);
                case Op.Num:
                    return n.Value;
                case Op.Sensor:
                    return n.Code == 0 ? Inputs[1] * 100 / Math.Max(1, Inputs[2]) : Inputs[n.Code];
                case Op.Read:
                    return ReadVar(n.Code);
                case Op.Current:
                case Op.Base:
                    return ReadStat(n.Code, n.Kind == Op.Base);
            }
            float a = Eval(n.A),
                b = Eval(n.B);
            int c = n.Code;
            if (n.Kind == Op.Compare)
                return (
                    c == 0 ? a < b
                    : c == 1 ? a <= b
                    : c == 2 ? a == b
                    : c == 3 ? a >= b
                    : c == 4 ? a > b
                    : a != b
                )
                    ? 1
                    : 0;
            if (n.Kind == Op.Logic)
                return (c == 0 ? a != 0 && b != 0 : a != 0 || b != 0) ? 1 : 0;
            return Clamp(
                c == 0 ? a + b
                : c == 1 ? a - b
                : c == 2 ? a * b
                : c == 3 ? (b == 0 ? 0 : a / b)
                : c == 4 ? (b == 0 ? 0 : a % b)
                : c == 5 ? Math.Min(a, b)
                : c == 6 ? Math.Max(a, b)
                : c == 7 ? (float)Math.Pow(a, b)
                : c == 8 ? (float)Math.Sqrt(a * a + b * b)
                : (float)(Math.Atan2(b, a) * 180 / Math.PI)
            );
        }

        // true means suspended at a wait or a frame boundary.
        bool Resume(Script script)
        {
            script.Waiting = null;
            script.Duration = 0;
            script.Remaining = 0;
            Inputs[8] = script.Trigger;
            // Cooperatively yield large scripts without discarding the program counter.
            int budget = 512;
            while (script.Depth > 0)
            {
                if (--budget < 0)
                    return true;
                var frame = script.Top;
                bool forever = frame.Owner.Kind == Op.Forever;
                if (frame.Next == frame.Body.Count)
                {
                    if (forever)
                    {
                        frame.Next = 0;
                        if (!frame.Yielded)
                            return true;
                        frame.Yielded = false;
                        if (frame.Body.Count == 0)
                            return true;
                    }
                    else if (frame.Owner.Kind == Op.Repeat && frame.Iteration < frame.Count)
                        frame.Next = 0;
                    else
                    {
                        script.Index = frame.OuterIndex;
                        script.Depth--;
                        continue;
                    }
                }
                if (frame.Next == 0 && (forever || frame.Owner.Kind == Op.Repeat))
                {
                    script.Index = ++frame.Iteration;
                    if (forever)
                        Visit?.Invoke(frame.Owner);
                }
                Inputs[9] = script.Index;
                var n = frame.Body[frame.Next++];
                Visit?.Invoke(n);
                float v = n.A == null ? 0 : Eval(n.A);
                switch (n.Kind)
                {
                    case Op.Set:
                    case Op.Increase:
                    case Op.Scale:
                    case Op.Reset:
                        Change(n.Kind, n.Code, v);
                        break;
                    case Op.Space:
                        Space?.Invoke((Operation)n.Code, v);
                        break;
                    case Op.Trail:
                        RefreshTrail?.Invoke();
                        break;
                    case Op.Stock:
                        if (n.Code == 2 || activated.Add(n))
                            UseStock?.Invoke(n);
                        break;
                    case Op.Call:
                        script.Invoke?.Invoke(n.Code);
                        break;
                    case Op.Property:
                        Configure?.Invoke(n, v);
                        break;
                    case Op.Trait:
                        if (PerShot && Flow.ShotTrait(n.Code) >= 0)
                        {
                            Change(
                                Stat.All[n.Code].Multiply ? Op.Scale : Op.Increase,
                                Flow.ShotTrait(n.Code),
                                n.Value
                            );
                            break;
                        }
                        if (!initial.Contains(n))
                            Modify?.Invoke(n.Code, n.Value);
                        break;
                    case Op.Bundle:
                    case Op.Native:
                        if (!initial.Contains(n))
                            Attach?.Invoke(n.Code);
                        break;
                    case Op.Stop:
                        return false;
                    case Op.Assign:
                    case Op.Add:
                    case Op.VarReset:
                    case Op.VarScale:
                        var store = shared != null && !Program.Local[n.Code] ? shared : Vars;
                        store[n.Code] = Clamp(
                            n.Kind == Op.VarReset ? Program.Defaults[n.Code]
                            : n.Kind == Op.VarScale ? store[n.Code] * v
                            : n.Kind == Op.Add ? store[n.Code] + v
                            : v
                        );
                        break;
                    case Op.If:
                        script.Push(n, v != 0 ? n.Body : n.Else);
                        break;
                    case Op.Forever:
                        script.Forever = n;
                        script.Push(n, n.Body);
                        return true;
                    case Op.Wait:
                        script.MarkWait();
                        script.Waiting = n;
                        script.Remaining = script.Duration = Clamp(v, 0, MaxWait);
                        return true;
                    case Op.Repeat:
                        int count = (int)Clamp(v, 0, 100000);
                        if (count > 0 && n.Body.Count > 0)
                            script.Push(n, n.Body, count);
                        break;
                    case Op.Effect:
                        v = Clamp(
                            v,
                            0,
                            n.Code == 0 ? 500
                                : n.Code == 3 ? 100
                                : n.Code == 6 ? 10
                                : 60
                        );
                        switch (n.Code)
                        {
                            case 0:
                            case 3:
                                Inputs[1] = Math.Min(
                                    Inputs[2],
                                    Inputs[1] + (n.Code == 3 ? v * Inputs[2] / 100 : v)
                                );
                                break;
                            case 2:
                                Inputs[3] = Inputs[4];
                                break;
                            case 4:
                                Inputs[7] = Clamp(Inputs[7] + v, -100, 100);
                                break;
                            case 5:
                                Inputs[6] *= -1;
                                break;
                            case 6:
                                Inputs[5] = Math.Min(40, Inputs[5] + (int)v);
                                break;
                            case 7:
                            case 8:
                                Inputs[6] = Clamp(Inputs[6] + (n.Code == 7 ? v : -v), -100, 100);
                                break;
                            case 9:
                                Inputs[6] = Inputs[7] = 0;
                                break;
                        }
                        Act?.Invoke(n.Code, v);
                        break;
                }
            }
            return false;
        }
    }
}
