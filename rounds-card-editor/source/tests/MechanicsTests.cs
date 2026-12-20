using System;
using System.IO;
using System.Linq;
using Kixha;

public static class MechanicsTests
{
    static void Assert(bool condition)
    {
        if (!condition)
            throw new Exception("Spatial test failed");
    }

    public static Pack Sample()
    {
        var f = new Flow();
        f.Scripts.Add(
            Node.Make(Op.Hat)
                .At(44, 48)
                .With(new Node(Op.Trait, Array.FindIndex(Stat.All, t => t.Key == "reflects"), 3))
        );
        Mechanics.Insert(f, 0);
        Mechanics.Insert(f, 2);
        Mechanics.Insert(f, 3);
        return new Pack
        {
            Title = "프리즘",
            Cards =
            {
                new Design
                {
                    Title = "프리즘",
                    Id = "ef38b095bc32438ab22ea4f27e0ab501",
                    Art = 2,
                    Text = "시야 안의 적을 향해 휘고 벽에서 세 번 반사됩니다.",
                    Code = f,
                },
            },
        };
    }

    public static void Run(string dir)
    {
        Assert(
            Enum.GetValues(typeof(Sense)).Length == Mechanics.Sensors.Length
                && Enum.GetValues(typeof(Operation)).Length == Mechanics.Commands.Length
        );
        var pack = Sample();
        var bytes = pack.EditorBytes();
        Assert(bytes[3] == 5);
        var decoded = Pack.Decode(bytes);
        Assert(decoded.EditorBytes().SequenceEqual(bytes));
        var f = decoded.Cards[0].Code;
        var parent = new Machine(f);
        var m = new Machine(f, parent);
        int candidate = 0,
            pick = 0,
            obstacle = 0,
            hit = 0,
            chosen = 0,
            redirect = 0;
        m.Space = (op, v) =>
        {
            if (op == Operation.PlayerAt)
                candidate = (int)v;
            if (op == Operation.ObstacleAt)
                obstacle = (int)v;
            if (op == Operation.Lock)
                pick = candidate;
            if (op == Operation.Recall)
                candidate = pick;
            if (op == Operation.ContactAt)
                hit = (int)v;
            if (op == Operation.ChooseHit)
                chosen = hit;
            if (op == Operation.Redirect)
                redirect++;
        };
        m.Measure = k =>
        {
            switch (k)
            {
                case Sense.Players:
                    return 5;
                case Sense.Alive:
                    return candidate == 5 ? 0 : 1;
                case Sense.Ally:
                    return candidate == 1 ? 1 : 0;
                case Sense.Distance:
                    return candidate == 3 ? 2
                        : candidate == 4 ? 5
                        : 10;
                case Sense.ObstacleCount:
                    return candidate == 3 ? 2 : 0;
                case Sense.ObstaclePlayer:
                    return obstacle == 1 ? 1 : 0;
                case Sense.Locked:
                    return pick != 0 ? 1 : 0;
                case Sense.DX:
                    return 4;
                case Sense.DY:
                    return 3;
                case Sense.Power:
                    return 20;
                case Sense.Contacts:
                    return 4;
                case Sense.Valid:
                case Sense.Wall:
                    return 1;
                case Sense.Depth:
                    return 5 - hit;
                case Sense.Ignore:
                    return hit == 4 ? 1 : 0;
                case Sense.Owner:
                    return hit == 3 ? 1 : 0;
                case Sense.NX:
                    return -1;
                case Sense.IncomingX:
                    return 12;
                case Sense.IncomingY:
                    return -4;
                default:
                    return 0;
            }
        };
        m.Values[113] = 10;
        m.Values[114] = 0;
        m.Inputs[13] = .01f;
        m.Fire(7);
        Assert(pick == 4 && m.ReadStat(114) > 0);
        m.Fire(9);
        Assert(chosen == 2);
        m.Values[117] = 1;
        m.Values[118] = .5f;
        m.Values[119] = 2;
        m.Values[101] = 50;
        m.Fire(8);
        Assert(
            redirect == 1
                && m.ReadStat(113) == -6
                && m.ReadStat(114) == -2
                && m.ReadStat(101) == 100
                && m.ReadStat(117) == 0
        );
        m.Fire(8);
        Assert(redirect == 1);
        var flow = new Flow();
        Mechanics.Insert(flow, 1);
        flow.Validate();
        var bounce = new Machine(flow, new Machine(flow)) { Space = m.Space, Measure = m.Measure };
        bounce.Fire(10);
        Assert(bounce.Running == 1);
        bounce.Tick(.2f);
        Assert(bounce.Running == 0);
        var radarFlow = new Flow();
        Mechanics.Insert(radarFlow, 4);
        radarFlow.Validate();
        int shots = 0;
        var radar = new Machine(radarFlow)
        {
            Measure = m.Measure,
            Space = (op, v) =>
            {
                m.Space(op, v);
                if (op == Operation.Fire)
                    shots++;
            },
        };
        radar.Fire(1);
        Assert(shots == 0);
        radar.Tick(.11f);
        Assert(shots == 1);
        foreach (var file in Directory.GetFiles(dir, "*.cardpack"))
        {
            var old = Pack.Load(file);
            var upgraded = old.EditorBytes();
            Assert(
                (upgraded[3] == 5 || upgraded[3] == 6)
                    && upgraded.SequenceEqual(Pack.Decode(upgraded).EditorBytes())
            );
        }
        Console.WriteLine(
            "PASS: target selection, nested sight tests, path filtering, vector reflection, retarget delay, migration"
        );
    }
}
