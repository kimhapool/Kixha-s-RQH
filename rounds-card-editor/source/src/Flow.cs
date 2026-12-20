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
    }

    public sealed class Node
    {
        public Op Kind;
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
        public bool Expr => Kind >= Op.Num && Kind <= Op.Logic;
        public bool Branch => Kind == Op.If || Kind == Op.Repeat || Kind == Op.Forever;
        public bool Root => Kind == Op.Hat || Kind == Op.Loose;
        public int WidthArgs =>
            Kind == Op.Math || Kind == Op.Logic || Kind == Op.Compare ? 2
            : Kind == Op.Assign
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
        };
        public static readonly string[] Tests = { "<", "≤", "=", "≥", ">", "≠" };
        public static readonly string[] LogicOps = { "그리고", "또는" };
        public string[] Names = { "에너지", "연속", "충전", "기록" };
        public List<Node> Scripts = new List<Node>();

        public static bool HasAmount(int code) =>
            code == 0 || code == 3 || code == 4 || code >= 6 && code <= 8;

        public Flow Copy() =>
            new Flow
            {
                Names = (string[])Names.Clone(),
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
                .SelectMany(n => n.Body.TakeWhile(b => b.Kind == Op.Native || b.Kind == Op.Trait));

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
                            )
                            .Select(b =>
                                b.Kind == Op.Trait ? Stat.All[b.Code].Name
                                : b.Kind == Op.Wait ? "기다리기"
                                : b.Kind == Op.Native ? NativeNames[b.Code]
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
                Names.Length == 4
                    && Names.All(v =>
                        !string.IsNullOrWhiteSpace(v)
                        && v.Length <= 10
                        && !v.Any(ch => char.IsControl(ch) || ch == '<' || ch == '>')
                    )
                    && Names.Distinct().Count() == 4
            );
            int count = 0;
            foreach (var root in Scripts)
            {
                Require(root.Root || root.Expr);
                Check(root, 0, ref count);
            }
        }

        static void Check(Node n, int depth, ref int count)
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
                    max = 4;
                    break;
                case Op.Math:
                    max = MathOps.Length;
                    break;
                case Op.Compare:
                    max = Tests.Length;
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

        public void Write(BinaryWriter w)
        {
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
            if (n.A != null)
                WriteOne(w, n.A);
            if (n.B != null)
                WriteOne(w, n.B);
            WriteNodes(w, n.Body);
            WriteNodes(w, n.Else);
        }

        public static Flow Read(BinaryReader r)
        {
            var f = new Flow();
            for (int i = 0; i < 4; i++)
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
        public readonly float[] Vars = new float[4],
            Inputs = new float[11];
        readonly int[] counts = new int[6];
        public Action<Node> Visit;
        public Action<int, float> Act,
            Modify;
        public Action<int> Attach;
        readonly HashSet<Node> initial;

        public Machine(Flow program)
        {
            Program = program;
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

        public void Fire(int code)
        {
            int count = ++counts[code];
            foreach (var h in Program.Scripts)
                if (
                    h.Kind == Op.Hat
                    && h.Code == code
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

        float Eval(Node n)
        {
            Visit?.Invoke(n);
            switch (n.Kind)
            {
                case Op.Num:
                    return n.Value;
                case Op.Sensor:
                    return n.Code == 0 ? Inputs[1] * 100 / Math.Max(1, Inputs[2]) : Inputs[n.Code];
                case Op.Read:
                    return Vars[n.Code];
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
                : Math.Max(a, b)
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
                    case Op.Trait:
                        if (!initial.Contains(n))
                            Modify?.Invoke(n.Code, n.Value);
                        break;
                    case Op.Native:
                        if (!initial.Contains(n))
                            Attach?.Invoke(n.Code);
                        break;
                    case Op.Stop:
                        return false;
                    case Op.Assign:
                    case Op.Add:
                        Vars[n.Code] = Clamp((n.Kind == Op.Add ? Vars[n.Code] : 0) + v);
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
