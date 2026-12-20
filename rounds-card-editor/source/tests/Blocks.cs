using System;
using System.IO;
using System.Linq;
using Kixha;

internal static class Blocks
{
    public static void Run(string oldFile)
    {
        void Check(bool b)
        {
            if (!b)
                throw new Exception("Flow mismatch");
        }
        CheckForever();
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
        bool rejected = false;
        try
        {
            bad.Encode();
        }
        catch (InvalidDataException)
        {
            rejected = true;
        }
        Check(rejected);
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
