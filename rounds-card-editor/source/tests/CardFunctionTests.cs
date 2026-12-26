using System;
using System.IO;
using System.Linq;
using Kixha;

public static class CardFunctionTests
{
    public static Pack Nova()
    {
        var f = new Flow();
        f.Scripts.Add(
            Node.Make(Op.Hat)
                .At(44, 48)
                .With(Node.Card("Grow"), Node.Card("Homing", 1), Node.Card("Fast ball", 2))
        );
        f.Scripts.Add(
            Node.Make(Op.Hat, 7)
                .At(44, 330)
                .With(
                    new Node(
                        Op.Set,
                        100,
                        0,
                        new Node(
                            Op.Math,
                            0,
                            0,
                            Node.N(1),
                            new Node(
                                Op.Math,
                                2,
                                0,
                                new Node(Op.Math, 5, 0, new Node(Op.Sensor, 11), Node.N(25)),
                                Node.N(.04f)
                            )
                        )
                    )
                )
        );
        return new Pack
        {
            Title = "노바",
            Cards =
            {
                new Design
                {
                    Title = "노바",
                    Id = "ea94b98ab1934214ad20b56af68d7259",
                    Art = 3,
                    Text = "비행 중 성장하고 적을 추적합니다. 크기는 두 배까지 커집니다.",
                    Code = f,
                },
            },
        };
    }

    static void Check(bool ok)
    {
        if (!ok)
            throw new Exception("Stock block test failed");
    }

    public static void Run()
    {
        var pack = Nova();
        var bytes = pack.EditorBytes();
        var next = Pack.Decode(bytes);
        Check(bytes[3] == 6 && next.EditorBytes().SequenceEqual(bytes));
        var f = next.Cards.Single().Code;
        int count = 0;
        var vm = new Machine(f) { UseStock = n => count++ };
        vm.Fire(0);
        Check(count == 3);
        vm.Fire(0);
        Check(count == 4);
        var shot = new Machine(f, vm);
        shot.Inputs[11] = 30;
        shot.Fire(7);
        Check(shot.ReadStat(100) == 2);
        var grow = new Original
        {
            Id = "Grow",
            Title = "GROW",
            Template = new Design { Code = new Flow() },
        };
        grow.Template.Code.Scripts.Add(Flow.Growth(grow.Template.Code));
        f.AddVariable("성장 배율", 42);
        grow.ExpandCall(f, f.Initial().First(), 0);
        f.Validate();
        Check(f.Names.Last() == "성장 배율 2" && f.Scripts.Last().Code == 7);
        Check(grow.Template.Code.Names.Length == 5 && grow.Template.Code.Scripts.Count == 1);
        Check(pack.Cards[0].Code.Initial().Count() == 3);
        var linked = grow.LinkedCard("원본 성장");
        var linkedPack = new Pack
        {
            Cards = { linked },
            Edits =
            {
                new Design
                {
                    Id = grow.Id,
                    Title = "GROW",
                    Source = grow.Id,
                    Code = grow.Template.Code.Copy(),
                },
            },
        };
        var restored = Pack.Decode(linkedPack.EditorBytes()).Cards.Single();
        Check(
            restored.Source == ""
                && restored.Values().Count == 0
                && restored.Code.Initial().Single().StockId == "Grow"
        );
        Check(restored.Code.Initial().Single().Code == 0 && restored.Id != grow.Id);
        Check(Pack.PeerStatus(0, 0, 0) == "waiting" && Pack.PeerStatus(1, 1, 0) == "matched");
        Check(Pack.PeerStatus(2, 1, 1) == "unknown" && Pack.PeerStatus(2, 0, 1) == "different");
        var activation = 0;
        var runner = new Machine(restored.Code) { UseStock = n => activation++ };
        runner.Fire(0);
        runner.Fire(0);
        Check(activation == 1);
        Console.WriteLine(
            "PASS: linked original, isolated source, single activation and multiplayer pack status"
        );
        var bad = next.Copy();
        bad.Cards[0].Code.Initial().First().StockId = "";
        try
        {
            bad.Encode();
            throw new Exception("invalid reference accepted");
        }
        catch (InvalidDataException) { }
        Console.WriteLine(
            "PASS: reusable stock blocks, independent expansion, nested variables and mixed-mode v6"
        );
    }
}
