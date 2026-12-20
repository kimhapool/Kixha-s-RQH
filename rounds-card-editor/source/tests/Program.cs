using System;
using System.IO;
using System.Linq;
using Kixha;

class Tests
{
    static void Expect(bool b)
    {
        if (!b)
            throw new Exception("Assertion failed");
    }

    static void Bad(Action run)
    {
        try
        {
            run();
        }
        catch (InvalidDataException)
        {
            return;
        }
        throw new Exception("Invalid pack accepted");
    }

    static void Main(string[] args)
    {
        var examples = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "../../../../examples")
        );
        try
        {
            CardFunctionTests.Run();
            if (args.Contains("--nova"))
            {
                Pack.Save(
                    Path.Combine(examples, "Nova.cardpack"),
                    CardFunctionTests.Nova().EditorBytes()
                );
                return;
            }
            MechanicsTests.Run(examples);
            if (args.Contains("--upgrade-examples"))
            {
                foreach (var file in Directory.GetFiles(examples, "*.cardpack"))
                    Pack.Save(file, Pack.Load(file).EditorBytes());
                return;
            }
            if (args.Contains("--prism"))
            {
                Pack.Save(
                    Path.Combine(examples, "Prism.cardpack"),
                    MechanicsTests.Sample().EditorBytes()
                );
                return;
            }
            MechanicsTests.Run(Path.Combine(examples, "../tests/legacy"));
            Blocks.Run(Path.Combine(examples, "../tests/legacy/Orbit.cardpack"));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetType().Name + " " + ex.Message);
            Environment.ExitCode = 1;
            return;
        }
        if (args.Length > 0 && args[0] == "--bloom")
        {
            Pack.Save(Path.Combine(examples, "Bloom.cardpack"), Blocks.Bloom().EditorBytes());
            return;
        }
        if (args.Length > 0 && args[0] == "--pulse")
        {
            Pack.Save(Path.Combine(examples, "Pulse.cardpack"), Blocks.Pulse().EditorBytes());
            return;
        }
        var p = Pack.Sample();
        if (args.Length > 0 && args[0] == "--circuit")
        {
            p.Title = "Circuit";
            foreach (var card in p.Cards)
                card.Open();
            p.Cards.Insert(
                0,
                new Design
                {
                    Title = "에너지 회로",
                    Art = 3,
                    Code = Flow.Combo(),
                }
            );
            p.Edits.Add(
                new Design
                {
                    Id = "Barrage",
                    Title = "BARRAGE",
                    Steps = { new Step(0, 1.25f) },
                }
            );
            Pack.Save(Path.Combine(examples, "Circuit.cardpack"), p.Encode());
            return;
        }
        if (args.Length > 0)
            Pack.Save(args[0], p.Encode());
        var c = p.Cards[1];
        Expect(Math.Abs(c.Values()[26] - .72f) < .00001f);
        c.Steps.Add(new Step(31, 15));
        Expect(c.Values()[31] == 25);
        var e = new Design { Id = "Stock", Title = "일반 카드" };
        if (args.Length > 1)
        {
            var fixture = p.Copy();
            fixture.Edits.Add(
                new Design
                {
                    Title = "TestCard",
                    Id = "TestCard",
                    Steps = new System.Collections.Generic.List<Step> { new Step(0, 2.5f) },
                }
            );
            Pack.Save(args[1], fixture.Encode());
        }
        e.Steps.Add(new Step(0, 2.6f));
        p.Edits.Add(e);
        var bytes = p.Encode();
        var next = Pack.Decode(bytes);
        Expect(next.Encode().SequenceEqual(bytes) && next.Edits[0].Steps[0].Value == 2.6f);
        next.Edits.Clear();
        next.Cards.RemoveAt(0);
        Expect(bytes[3] == 5);
        Expect(Pack.Decode(next.Encode()).Cards.Count == 2 && p.Cards.Count == 3);
        bytes[9] ^= 1;
        Bad(() => Pack.Decode(bytes));
        Bad(() => Pack.Decode(new byte[2]));
        var broken = p.Copy();
        broken.Cards.Add(c);
        Bad(() => broken.Encode());
        broken = p.Copy();
        broken.Title = "";
        Bad(() => broken.Encode());
        broken = p.Copy();
        broken.Cards[0].Steps[0].Value = float.NaN;
        Bad(() => broken.Encode());
        broken = p.Copy();
        broken.Cards[0].Steps[0].Id = -1;
        Bad(() => broken.Encode());
        broken = p.Copy();
        broken.Cards[0].Picture = new byte[101];
        Bad(() => broken.Encode());
        broken = p.Copy();
        broken.Cards[0].Title = "<size>";
        Bad(() => broken.Encode());
        int count = 0;
        var rule = new Step(Step.Heal, 20, 3, 2, 40);
        Expect(
            !rule.Fires(ref count, 20)
                && rule.Fires(ref count, 40)
                && !rule.Fires(ref count, 10)
                && !rule.Fires(ref count, 41)
        );
        var big = new Pack();
        for (int i = 0; i < 100; i++)
        {
            var d = new Design { Title = "Test " + i };
            for (int j = 0; j < 48; j++)
                d.Steps.Add(new Step(0, 1.1f));
            big.Cards.Add(d);
        }
        Expect(Pack.Decode(big.Encode()).Cards.Count == 100);
        big.Cards.Add(new Design());
        Bad(() => big.Encode());
        Console.WriteLine(
            "PASS: mixed packs, editing, validation, event counters, stacking, v5, capacity"
        );
    }
}
