using System;
using System.IO;
using System.Linq;
using Kixha;

internal static class Blocks
{
    public static Pack Bloom()
    {
        var f = new Flow
        {
            Names = new[] { "발사 수", "시작 크기", "성장 속도", "현재 크기" },
            Defaults = new[] { 0f, 1, .075f, 1 },
            Local = new[] { false, true, true, true },
        };
        var distance = new Node(Op.Math, 5, 0, new Node(Op.Sensor, 11), Node.N(30));
        var size = new Node(
            Op.Math,
            0,
            0,
            new Node(Op.Read, 1),
            new Node(Op.Math, 2, 0, distance, new Node(Op.Read, 2))
        );
        f.Scripts.Add(
            Node.Make(Op.Hat, 6)
                .At(44, 42)
                .With(
                    new Node(Op.Add, 0, 0, Node.N(1)),
                    new Node(Op.Set, 100, 0, new Node(Op.Read, 1))
                )
        );
        f.Scripts.Add(
            Node.Make(Op.Hat, 7)
                .At(44, 258)
                .With(
                    new Node(Op.Assign, 3, 0, size),
                    new Node(Op.Set, 100, 0, new Node(Op.Read, 3))
                )
        );
        return new Pack
        {
            Title = "한 발씩 자라는 탄환",
            Custom = 55,
            Cards =
            {
                new Design
                {
                    Id = "5352d9771346422296865d46a8c0f7ee",
                    Title = "개화",
                    Text = "이동한 거리에 따라 탄환이 최대 3.25배까지 커집니다.",
                    Art = 3,
                    Rarity = 1,
                    Code = f,
                },
            },
        };
    }

    static void CheckShots()
    {
        void Assert(bool ok)
        {
            if (!ok)
                throw new Exception("Shot and variable test failed");
        }
        var pack = Bloom();
        var f = pack.Cards[0].Code;
        int added = f.AddVariable("내 변수", -2, true);
        f.Scripts[0].With(new Node(Op.VarScale, added, 0, Node.N(3)), new Node(Op.VarReset, added));
        Assert(!f.RemoveVariable(added));
        var unused = f.AddVariable("삭제", 4);
        Assert(f.RemoveVariable(unused));
        var bytes = pack.EditorBytes();
        Assert(bytes[3] == 4);
        var re = Pack.Decode(bytes);
        Assert(re.EditorBytes().SequenceEqual(bytes));
        f = re.Cards[0].Code;
        var parent = new Machine(f);
        var a = new Machine(f, parent);
        a.Fire(6);
        a.Inputs[11] = 20;
        a.Fire(7);
        a.Fire(7);
        Assert(a.ReadStat(100) == 2.5f && a.ReadVar(added) == -2 && parent.Vars[0] == 1);
        var b = new Machine(f, parent);
        b.Fire(6);
        Assert(
            b.ReadStat(100) == 1 && b.ReadVar(3) == 1 && b.ReadVar(0) == 2 && a.ReadVar(3) == 2.5f
        );
        b.Inputs[11] = 55;
        b.Fire(7);
        Assert(b.ReadStat(100) == 3.25f && a.ReadStat(100) == 2.5f);
        foreach (
            int key in Enumerable
                .Range(0, Stat.All.Length)
                .Concat(Enumerable.Range(100, Flow.BulletNames.Length))
        )
        {
            var initial = b.ReadStat(key, true);
            b.Change(Op.Set, key, 3);
            b.Change(Op.Set, key, 3);
            b.Change(Op.Increase, key, -2);
            b.Change(Op.Scale, key, -2);
            Assert(b.ReadStat(key) == -2);
            b.Change(Op.Reset, key, 0);
            Assert(b.ReadStat(key) == initial);
        }
        var old = new Flow { Scripts = { Node.Make(Op.Hat, 5).With(new Node(Op.Trait, 11, 2)) } };
        var p = new Machine(old);
        Assert(p.HasShots);
        p.Fire(5);
        for (int i = 0; i < 5; i++)
        {
            var bullet = new Machine(old, p);
            bullet.Fire(5);
            Assert(bullet.ReadStat(100) == 3);
        }
        var growth = new Flow();
        growth.Scripts.Add(Flow.Growth(growth));
        growth.Validate();
        var owner = new Machine(growth);
        owner.Change(Op.Set, 100, 4);
        var m = new Machine(growth, owner);
        m.ApplyDefaults(owner);
        Assert(m.ReadStat(100) == 4);
        m.Values[101] = 50;
        m.Inputs[11] = 10;
        m.Inputs[12] = 1;
        m.Inputs[13] = .1f;
        m.Fire(7);
        Assert(m.ReadStat(101) == 70);
        m.Inputs[11] = 41;
        m.Fire(7);
        Assert(m.ReadStat(101) == 70);
        var buff = new Flow();
        buff.Scripts.Add(Flow.ConditionalBoost(buff, "Brawler"));
        buff.Validate();
        var actor = new Machine(buff);
        actor.Values[16] = 100;
        actor.Fire(0);
        actor.Tick(.1f);
        actor.Tick(.1f);
        Assert(actor.ReadStat(16) == 300);
        actor.Inputs[15] = 4;
        actor.Tick(.1f);
        Assert(actor.ReadStat(16) == 100);
        var chain = new Flow();
        int hits = 0;
        var signal = Node.Make(Op.Signal, 1)
            .With(new Node(Op.Wait, 0, 0, Node.N(.1f)), Node.Make(Op.Call, 2));
        var runner = new Machine(chain);
        runner.Signal(signal, i => hits += i);
        Assert(hits == 0);
        runner.Tick(.2f);
        Assert(hits == 2);
        Console.WriteLine(
            "PASS: v4 pack, concurrent shots, legacy size isolation, 71 targets, custom variables, timed buffs and delayed routes"
        );
    }

    public static void Run(string oldFile)
    {
        void Check(bool b)
        {
            if (!b)
                throw new Exception("Flow mismatch");
        }
        CheckForever();
        CheckShots();
        var f = Flow.Combo();
        f.Validate();
        var vm = new Machine(f);
        int resets = 0;
        vm.Act = (i, v) =>
        {
            if (i == 1)
                resets++;
        };
        vm.Inputs[1] = 20;
        vm.Fire(2);
        vm.Fire(2);
        Check(vm.Inputs[1] == 29 && vm.Vars[0] == 2 && resets == 0);
        vm.Fire(2);
        Check(resets == 1 && vm.Vars[0] == 0);
        vm.Fire(1);
        Check(vm.Inputs[7] == 10);
        vm.Inputs[1] = 80;
        vm.Inputs[6] = 12;
        vm.Fire(1);
        Check(vm.Inputs[6] == -12);
        f.Scripts.Add(
            Node.Make(Op.Hat, 5)
                .With(
                    new Node(Op.Repeat, 0, 0, Node.N(4)).With(
                        new Node(Op.Add, 1, 0, new Node(Op.Sensor, 9)),
                        new Node(
                            Op.If,
                            0,
                            0,
                            new Node(
                                Op.Logic,
                                0,
                                0,
                                new Node(Op.Compare, 3, 0, new Node(Op.Read, 1), Node.N(6)),
                                Node.Hp(85)
                            )
                        ).With(new Node(Op.Effect, 6, 0, Node.N(2)))
                    ),
                    new Node(Op.Stop),
                    Node.Make(Op.Assign, 1)
                )
        );
        f.Validate();
        vm.Fire(5);
        Check(vm.Vars[1] == 10 && vm.Inputs[5] == 5);
        var pack = Pack.Sample();
        pack.Cards[0].Open();
        pack.Cards[1].Open();
        Check(Math.Abs(pack.Cards[1].Values()[26] - .72f) < .0001);
        pack.Cards.Add(new Design { Title = "회로", Code = f });
        var bytes = pack.Encode();
        var re = Pack.Decode(bytes);
        Check(re.Encode().SequenceEqual(bytes));
        var v2 = new Machine(re.Cards.Last().Code);
        v2.Fire(5);
        Check(v2.Vars[1] == 10);
        var bad = pack.Copy();
        var repeat = bad.Cards.Last().Code.Scripts.Last().Body[0];
        repeat.With(
            Node.Make(Op.Repeat)
                .With(Node.Make(Op.Repeat).With(Node.Make(Op.Repeat).With(Node.Make(Op.Stop))))
        );
        Check(Pack.Decode(bad.Encode()).Cards.Count == bad.Cards.Count);
        var longProgram = new Flow
        {
            Scripts =
            {
                Node.Make(Op.Hat)
                    .With(
                        new Node(Op.Repeat, 0, 0, Node.N(5000)).With(
                            new Node(Op.Add, 0, 0, Node.N(1))
                        )
                    ),
            },
        };
        longProgram.Validate();
        var longRun = new Machine(longProgram);
        longRun.Fire(0);
        Check(longRun.Running == 1);
        for (int i = 0; i < 30; i++)
            longRun.Tick(.01f);
        Check(longRun.Running == 0 && longRun.Vars[0] == 5000);
        var o = new Original
        {
            Id = "Barrage",
            Title = "Barrage",
            Features = { 0 },
            Values = { { 0, 2 }, { 5, 1 } },
        };
        o.Capture();
        var linked = o.Materialize(null);
        linked.SetNumber(5, -2);
        linked.SetNumber(0, 1);
        linked
            .Code.Scripts.First()
            .With(
                Node.Make(Op.Forever)
                    .With(
                        Node.Make(Op.Effect, 10),
                        new Node(Op.Trait, 5, -1),
                        Node.Make(Op.Effect, 1)
                    )
            );
        var fork = linked.CloneAs("Reverse");
        fork.Picture = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="
        );
        var mix = new Pack
        {
            Custom = 91,
            Edits = { linked },
            Cards = { fork },
        };
        var encoded = mix.EditorBytes();
        var decoded = Pack.Decode(encoded);
        Check(
            decoded.EditorBytes().SequenceEqual(encoded)
                && decoded.Edits[0].Values()[5] == -2
                && !linked.Values().ContainsKey(0)
        );
        Check(
            decoded.Cards[0].Source == o.Id
                && decoded.Cards[0].Id != linked.Id
                && decoded.Custom == 91
        );
        var temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cardpack");
        try
        {
            Pack.Save(temp, encoded);
            var disk = Pack.Load(temp);
            Check(
                disk.EditorBytes().SequenceEqual(encoded)
                    && disk.Cards[0].Picture.SequenceEqual(fork.Picture)
            );
            disk.Edits[0].SetNumber(5, -3);
            Pack.Save(temp, disk.EditorBytes());
            disk = Pack.Load(temp);
            Check(
                disk.Edits[0].Values()[5] == -3
                    && disk.Cards[0].Values()[5] == -2
                    && disk.Edits[0].Code.Scripts[0].Body.Last().Body.Count == 3
            );
            var broken = disk.EditorBytes();
            broken[8] ^= 1;
            try
            {
                Pack.Save(temp, broken);
                throw new Exception("overwrote good pack");
            }
            catch (InvalidDataException) { }
            Check(Pack.Load(temp).EditorBytes().SequenceEqual(disk.EditorBytes()));
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
        var shield = new Machine(decoded.Cards[0].Code);
        int blocks = 0,
            flips = 0;
        shield.Act = (id, v) =>
        {
            if (id == 10)
                blocks++;
        };
        shield.Modify = (id, v) =>
        {
            Check(id == 5 && v == -1);
            flips++;
        };
        shield.Fire(0);
        for (int frame = 0; frame < 1000; frame++)
            shield.Tick(.01f);
        Check(blocks == 1000 && flips == 1000);
        foreach (var st in Stat.All.Where(s => s.Multiply))
            Check(st.Limit(-2) == -2);
        Console.WriteLine(
            "PASS: 5000 repeats, 1000 no-wait frames, all signed multipliers, mixed original + clone + native + loop byte roundtrip"
        );
        {
            var src = Pack.Load(oldFile);
            var normalized = src.EditorBytes();
            src.Cards.First().Open();
            Check(normalized.SequenceEqual(src.EditorBytes()));
            foreach (var c in src.Cards)
                c.Open();
            Check(Pack.Decode(src.Encode()).Cards.Count == 3);
        }
        Console.WriteLine(
            "PASS: nested if/else, expression slots, variables, counted loops, stop, guard limits, velocity, v1 to v2 and roundtrip"
        );
    }

    public static Pack Pulse()
    {
        var loop = Node.Make(Op.Forever)
            .With(
                Node.Make(Op.Add, 0),
                new Node(Op.If, 0, 0, Node.Hp(60))
                    .With(new Node(Op.Effect, 0, 0, Node.N(3)))
                    .Otherwise(new Node(Op.Assign, 1, 0, new Node(Op.Sensor, 9))),
                new Node(Op.Wait, 0, 0, Node.N(.5f))
            );
        var card = new Design
        {
            Id = "5dbe5444cce04816b1affba83fa21dc0",
            Title = "생명 맥박",
            Art = 1,
            Text = "체력이 60% 이하면 0.5초마다 체력을 3 회복합니다.",
            Code = new Flow { Scripts = { Node.Make(Op.Hat).At(50, 58).With(loop) } },
        };
        return new Pack
        {
            Title = "Pulse",
            Custom = 40,
            Cards = { card },
        };
    }

    static void CheckForever()
    {
        void Check(bool ok, string reason)
        {
            if (!ok)
                throw new Exception("Forever: " + reason);
        }
        var separate = new Flow();
        separate.Scripts.Add(
            Node.Make(Op.Hat, 1)
                .With(
                    Node.Make(Op.Add),
                    new Node(Op.Wait, 0, 0, new Node(Op.Math, 3, 0, Node.N(1), Node.N(2))),
                    new Node(Op.Assign, 1, 0, new Node(Op.Sensor, 8)),
                    Node.Make(Op.Repeat)
                        .With(
                            new Node(Op.Wait, 0, 0, Node.N(.2f)),
                            new Node(Op.Add, 2, 0, new Node(Op.Sensor, 9))
                        ),
                    Node.Make(Op.Add)
                )
        );
        separate.Scripts.Add(Node.Make(Op.Hat, 2).With(Node.Make(Op.Add, 3), Node.Make(Op.Repeat)));
        separate.Validate();
        var delayed = new Machine(separate);
        delayed.Fire(1);
        delayed.Fire(1);
        delayed.Tick(.25f);
        delayed.Fire(2);
        Check(
            delayed.Running == 1
                && delayed.Vars[0] == 1
                && delayed.Vars[1] == 0
                && delayed.Vars[3] == 1,
            "independent wait"
        );
        delayed.Tick(.25f);
        Check(delayed.Vars[1] == 1, "trigger count survives wait");
        for (int j = 0; j < 3; j++)
            delayed.Tick(.2f);
        Check(
            delayed.Vars[0] == 2 && delayed.Vars[2] == 6 && delayed.Running == 0,
            "resume inside repeat"
        );
        var zero = new Flow
        {
            Scripts =
            {
                Node.Make(Op.Hat)
                    .With(
                        Node.Make(Op.Forever)
                            .With(Node.Make(Op.Add), new Node(Op.Wait, 0, 0, Node.N(0)))
                    ),
            },
        };
        zero.Validate();
        var fast = new Machine(zero);
        fast.Fire(0);
        for (int j = 0; j < 1000; j++)
            fast.Tick(.02f);
        Check(fast.Vars[0] == 1000, "zero delay yields");
        var pack = Pulse();
        var bytes = pack.EditorBytes();
        var copy = Pack.Decode(bytes);
        Check(copy.EditorBytes().SequenceEqual(bytes), "roundtrip");
        var f = copy.Cards[0].Code;
        var loop = f.Scripts[0].Body[0];
        var vm = new Machine(f);
        vm.Inputs[1] = 40;
        vm.Tick(30);
        Check(vm.Vars[0] == 0, "inactive before event");
        for (int i = 0; i < 50; i++)
            vm.Fire(0);
        Check(vm.Running == 1, "no duplicate runners");
        vm.Tick(0);
        Check(vm.Vars[0] == 0, "paused");
        vm.Tick(.02f);
        Check(vm.Vars[0] == 1 && vm.Inputs[1] == 43 && vm.Progress(loop) == 0, "first live frame");
        vm.Tick(.25f);
        Check(vm.Progress(loop) == .5f && vm.Inputs[1] == 43, "timer");
        vm.Tick(.25f);
        Check(vm.Inputs[1] == 46, "repeat");
        vm.Tick(65, m => m.Inputs[1] = 80);
        Check(
            vm.Vars[0] == 3 && vm.Vars[1] == 3 && vm.Inputs[1] == 80,
            "fresh sensor and frame limit"
        );
        for (int i = 0; i < 3000; i++)
            vm.Tick(1f / 60);
        Check(vm.Vars[0] == 103 && vm.Inputs[9] == 0, "timing");
        var multi = new Flow();
        var stop = Node.Make(Op.Forever)
            .With(
                new Node(Op.Repeat, 0, 0, Node.N(2)).With(Node.Make(Op.Add, 0)),
                new Node(
                    Op.If,
                    0,
                    0,
                    new Node(Op.Compare, 3, 0, new Node(Op.Sensor, 9), Node.N(2))
                ).With(new Node(Op.Stop))
            );
        multi.Scripts.Add(Node.Make(Op.Hat, 2).With(stop));
        multi.Scripts.Add(
            Node.Make(Op.Hat, 2).With(Node.Make(Op.Forever).With(Node.Make(Op.Add, 1)))
        );
        multi.Validate();
        vm = new Machine(multi);
        vm.Fire(2);
        vm.Tick(.01f);
        vm.Fire(2);
        vm.Tick(1);
        vm.Tick(1);
        Check(vm.Running == 1 && vm.Vars[0] == 4 && vm.Vars[1] == 3, "stop only one stack");
        vm.Fire(2);
        vm.Tick(.01f);
        Check(vm.Running == 2 && vm.Vars[0] == 6 && vm.Vars[1] == 4, "restart stopped stack");
        var nested = new Flow
        {
            Scripts =
            {
                Node.Make(Op.Hat)
                    .With(
                        Node.Make(Op.Forever)
                            .With(
                                Node.Make(Op.Add),
                                Node.Make(Op.Forever).With(Node.Make(Op.Add, 1))
                            )
                    ),
            },
        };
        nested.Validate();
        vm = new Machine(nested);
        vm.Fire(0);
        for (int i = 0; i < 55; i++)
            vm.Tick(1);
        Check(vm.Running == 1 && vm.Vars[0] == 1 && vm.Vars[1] == 54, "nested continuation");
        var delay = loop.Body.Last().A;
        foreach (var invalid in new[] { -1f, 3601f, float.NaN, float.PositiveInfinity })
        {
            delay.Value = invalid;
            try
            {
                copy.Encode();
                throw new Exception("Invalid interval accepted");
            }
            catch (InvalidDataException) { }
        }
        delay.Value = 1;
        f.Scripts[0].With(Node.Make(Op.Add));
        try
        {
            copy.Encode();
            throw new Exception("Unreachable action accepted");
        }
        catch (InvalidDataException) { }
        Console.WriteLine(
            "PASS: forever, separate wait, timed nested stacks, pause, stop, nonblocking zero delay, frame limits, pack validation"
        );
    }
}
