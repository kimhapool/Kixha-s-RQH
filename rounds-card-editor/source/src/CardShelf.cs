using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Kixha
{
    internal sealed partial class Studio
    {
        static readonly string[] modes = { "원본 전체", "원본 효과만", "수치만" };
        Flow previewSource;
        Design previewDesign;
        readonly Dictionary<Node, Node> previewLinks = new Dictionary<Node, Node>();

        Original Lookup(Node n) => Library.Find(o => o.Id == n.StockId);

        string StockName(Node n) =>
            "◆  " + (Lookup(n)?.Title ?? n.StockId) + "   ·   " + modes[n.Code];

        readonly Dictionary<Original, string> stockIndex = new Dictionary<Original, string>();

        string StockKeywords(Node n)
        {
            if (string.IsNullOrEmpty(search))
                return string.Empty;
            var o = Lookup(n);
            if (stockIndex.TryGetValue(o, out string terms))
                return terms;
            string extra =
                o.Id == "Grow" ? "그로우 성장"
                : o.Id == "Homing" ? "호밍 유도"
                : o.Id == "Bouncy" ? "바운시 반사 도탄"
                : o.Id == "RadarShot" ? "레이더"
                : o.Id == "Fast ball" ? "패스트볼"
                : o.Id == "Explosive bullet" ? "폭발"
                : o.Id == "TargetBounce" ? "타겟 바운스"
                : "";
            return stockIndex[o] =
                o.Title
                + " "
                + o.Id
                + " "
                + extra
                + " "
                + string.Join(
                    " ",
                    o.Values.Where(p => Stat.All[p.Key].Default != p.Value)
                        .Select(p => Stat.All[p.Key].Name)
                );
        }

        void DrawStockTile(Node n, float y)
        {
            var o = Lookup(n);
            Round(R(13, y + 8, 20, 26), bg, 4);
            Round(R(16, y + 11, 14, 14), rColors[o.Rarity], 2);
            Round(R(17, y + 28, 12, 2), white, 1);
            int font = 15;
            while (font > 10 && Size(o.Title, font) > 182)
                font--;
            T(R(41, y, 182, 42), o.Title, font, bg, true);
        }

        bool StockEditor(Node draftCard)
        {
            var o = Lookup(draftCard);
            if (o == null)
            {
                T(R(449, 305, 580, 60), "기본 카드 연결 오류", 18, orange, true);
                return false;
            }
            for (int j = 0; j < 3; j++)
                if (
                    B(
                        R(444 + j * 214, 255, 204, 48),
                        modes[j],
                        draftCard.Code == j ? paint[10] : soft,
                        17
                    )
                )
                    draftCard.Code = j;
            var stats = o.Template.Values();
            var rows = new List<string>();
            if (draftCard.Code != 2)
            {
                foreach (
                    var script in o.Template.Code.Scripts.Where(h =>
                        h.Kind == Op.Hat
                        && h.Walk().Any(n => n.Kind != Op.Hat && n.Kind != Op.Trait)
                    )
                )
                {
                    var modules = script
                        .Walk()
                        .Where(n => n.Kind == Op.Module && o.Labels.ContainsKey(n.Code))
                        .Select(n => o.Labels[n.Code])
                        .Distinct()
                        .ToList();
                    if (modules.Count > 0)
                        rows.AddRange(modules);
                    else
                        rows.Add(
                            Flow.Events[script.Code]
                                + "    ·    "
                                + script.Walk().Count(n => !n.Expr && !n.Root)
                                + "개 블록"
                        );
                }
            }
            if (draftCard.Code != 1)
                foreach (var p in stats)
                    rows.Add(Stat.All[p.Key].Name + "    " + Stat.All[p.Key].Show(p.Value));
            if (rows.Count == 0)
                rows.Add("이 모드에서 적용할 항목 없음");
            bindingScroll = GUI.BeginScrollView(
                R(445, 320, 634, 201),
                bindingScroll,
                R(0, 0, 604, Math.Max(200, rows.Count * 40))
            );
            for (int j = 0; j < rows.Count; j++)
            {
                Round(R(0, j * 40, 602, 36), soft, 6);
                T(R(14, j * 40, 577, 36), rows[j], 16, white, true);
            }
            GUI.EndScrollView();
            if (B(R(445, 542, 304, 54), "블록으로 풀기", paint[10], 17))
            {
                try
                {
                    var f = FlowNow.Copy();
                    var nodes = FlowNow.Scripts.SelectMany(h => h.Walk()).ToList();
                    var call = f
                        .Scripts.SelectMany(h => h.Walk())
                        .ElementAt(nodes.IndexOf(editTarget));
                    var focus = o.ExpandCall(f, call, draftCard.Code);
                    popup = 0;
                    Commit(f, focus);
                }
                catch (InvalidDataException e)
                {
                    Msg(e.Message);
                }
                return true;
            }
            if (B(R(760, 542, 312, 54), "블록 복제", soft, 17))
            {
                popup = 0;
                Duplicate();
                return true;
            }
            return false;
        }

        void PrepareStockPreview()
        {
            previewSource = FlowNow;
            previewDesign = Card;
            previewLinks.Clear();
            if (FlowNow.Initial().Any(n => n.Kind == Op.Stock))
            {
                previewDesign = Card.Copy();
                var f = previewDesign.Code;
                var nodes = FlowNow.Scripts.SelectMany(h => h.Walk()).ToArray();
                int i = 0;
                foreach (var n in f.Scripts.SelectMany(h => h.Walk()))
                    previewLinks.Add(n, nodes[i++]);
                foreach (var n in f.Initial().Where(n => n.Kind == Op.Stock).ToList())
                {
                    var o = Lookup(n);
                    if (o == null)
                        continue;
                    try
                    {
                        var count = f.Scripts.Count;
                        var focus = o.ExpandCall(f, n, n.Code);
                        if (focus != null)
                            previewLinks[focus] = previewLinks[n];
                        if (
                            f.Scripts.Count > count
                            && f.Scripts.Sum(h => h.Walk().Count()) > Flow.MaxNodes
                        )
                            break;
                    }
                    catch (InvalidDataException)
                    { /* Native-only actions stay in the trace. */
                    }
                }
            }
            sim = new Machine(previewDesign.Code);
        }
    }
}
