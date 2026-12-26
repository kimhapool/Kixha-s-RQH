using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kixha
{
    internal sealed partial class Studio
    {
        Original stockEditing;
        Design stockDraft;
        Vector2 summaryScroll;
        readonly Dictionary<string, Design> priorEdits = new Dictionary<string, Design>();

        void Remember(Original o, Design edit)
        {
            if (!priorEdits.ContainsKey(o.Id))
                priorEdits.Add(o.Id, edit?.Copy());
        }

        Design OpenNumbers(Original o, Design edit)
        {
            Remember(o, edit);
            if (edit?.Code != null)
                return edit;
            var d = o.Materialize(edit);
            if (edit == null)
                Data.Edits.Add(d);
            else
                Data.Edits[Data.Edits.IndexOf(edit)] = d;
            return d;
        }

        void OpenStock(Original o)
        {
            var edit = Data.Edits.Find(c => c.Id == o.Id);
            Remember(o, edit);
            stockDraft = o.Materialize(edit);
            stockEditing = o;
            summaryScroll = Vector2.zero;
            Page = 1;
            numberKey = "";
            ResetBoard();
            if (o.Id == "RadarShot")
                aim = new Vector2(11, 7);
            if (stockDraft.Code.Scripts.Any(h => h.Walk().Any(n => n.Kind == Op.Space)))
                reveal = stockDraft.Code.Scripts.First(h => h.Walk().Any(n => n.Kind == Op.Space));
            category =
                o.Id == "Homing" || o.Id == "TargetBounce" || o.Id == "RadarShot" ? 8
                : stockDraft.Code.Scripts.Any(h => h.Kind == Op.Hat && h.Code == 9) ? 9
                : o.Id == "Grow" ? 7
                : 1;
            if (o.Id == "Grow")
                valueTarget = Flow.Bullet;
            else if (o.Recipes.Values.Any(n => n.Kind == Op.Bundle))
                sub = 4;
        }

        void ReturnStock()
        {
            stockEditing = null;
            stockDraft = null;
            Page = 2;
            numberKey = "";
            ResetBoard();
        }

        void ApplyStock(Original o, Design edit)
        {
            if (edit == null || edit == stockDraft)
            {
                Checkpoint();
                OpenNumbers(o, Data.Edits.Find(c => c.Id == o.Id));
            }
            Apply(Data.Copy());
            priorEdits.Clear();
            Dirty = false;
            ReturnStock();
            Msg(o.Title + "   ·   원본에 적용했습니다");
        }

        void CloneStock(Original o, Design edit)
        {
            if (Data.Cards.Count >= 100)
            {
                Msg("한 팩에 최대 100장입니다.");
                return;
            }
            var copy = o.Materialize(edit)
                .CloneAs(Unique(o.Title.Substring(0, Math.Min(25, o.Title.Length)) + " 복제"));
            Checkpoint();
            if (priorEdits.TryGetValue(o.Id, out var previous))
            {
                int pos = Data.Edits.FindIndex(c => c.Id == o.Id);
                if (pos >= 0)
                {
                    if (previous == null)
                        Data.Edits.RemoveAt(pos);
                    else
                        Data.Edits[pos] = previous.Copy();
                }
                priorEdits.Remove(o.Id);
            }
            Data.Cards.Add(copy);
            stockEditing = null;
            Page = 1;
            index = Data.Cards.Count - 1;
            numberKey = "";
            ResetBoard();
            category =
                o.Id == "Homing" || o.Id == "TargetBounce" || o.Id == "RadarShot" ? 8
                : stockDraft.Code.Scripts.Any(h => h.Kind == Op.Hat && h.Code == 9) ? 9
                : o.Id == "Grow" ? 7
                : 1;
            if (o.Id == "Grow")
                valueTarget = Flow.Bullet;
            else if (o.Recipes.Values.Any(n => n.Kind == Op.Bundle))
                sub = 4;
            Msg("새 카드 추가   ·   " + copy.Title);
        }

        void LinkOriginal(Original origin)
        {
            if (Data.Cards.Count >= 100)
            {
                Msg("한 팩에 최대 100장입니다.");
                return;
            }
            Checkpoint();
            var title = Unique(
                origin.Title.Substring(0, Math.Min(25, origin.Title.Length)) + " 연결"
            );
            var linked = origin.LinkedCard(title);
            Data.Cards.Add(linked);
            stockEditing = null;
            stockDraft = null;
            Page = 1;
            index = Data.Cards.Count - 1;
            numberKey = "";
            ResetBoard();
            category = 10;
            reveal = linked.Code.Scripts[0];
            Msg("원본 연결   ·   " + origin.Title);
        }

        bool StockInspector()
        {
            var o = stockEditing;
            var d = Card;
            Round(R(1186, 161, 310, 668), panel, 16);
            T(R(1206, 177, 270, 38), "기본 카드  /  " + o.Title, 18, orange, true);
            var roots = d.Code.Scripts.Where(n => n.Kind == Op.Hat).ToList();
            var nodes = roots.SelectMany(n => n.Walk()).Where(n => !n.Expr).ToList();
            T(
                R(1206, 224, 265, 36),
                "이벤트   " + roots.Count + "       블록   " + nodes.Count,
                16,
                white,
                true
            );
            var rows = roots
                .SelectMany(r => r.Walk())
                .Where(n =>
                    n.Kind == Op.Module
                    || n.Kind == Op.Space
                    || n.Kind == Op.Repeat
                    || n.Kind == Op.Assign
                    || n.Kind == Op.Signal
                    || n.Kind == Op.Hat
                    || n.Kind == Op.Trait
                    || n.Kind == Op.Stock
                    || n.Kind == Op.Native
                )
                .ToList();
            T(R(1206, 280, 266, 36), "코드 탐색   " + rows.Count, 16, muted, true);
            summaryScroll = GUI.BeginScrollView(
                R(1203, 324, 282, 272),
                summaryScroll,
                R(0, 0, 258, Math.Max(271, rows.Count * 52))
            );
            for (int j = 0; j < rows.Count; j++)
            {
                var n = rows[j];
                var rect = R(0, j * 52, 255, 46);
                Round(rect, selected == n ? C(0x244C48) : soft, 9);
                T(
                    R(12, j * 52, n.Kind == Op.Trait ? 132 : 230, 46),
                    Name(n),
                    15,
                    n.Kind == Op.Hat || n.Kind == Op.Signal ? gold : white,
                    true
                );
                if (n.Kind == Op.Trait)
                    T(R(141, j * 52, 102, 46), Stat.All[n.Code].Show(n.Value), 15, mint, true, End);
                if (Tap(rect))
                {
                    selected = n;
                    if (n.Kind == Op.Trait)
                        EditSelected();
                    else
                    {
                        foreach (
                            var ancestor in roots
                                .SelectMany(h => h.Walk())
                                .Where(a => a.Walk().Contains(n))
                        )
                            folded.Remove(ancestor);
                        reveal = n;
                    }
                }
            }
            GUI.EndScrollView();
            if (B(R(1204, 618, 274, 54), "원본 연결로 새 카드", paint[10], 17))
            {
                LinkOriginal(o);
                return true;
            }
            if (B(R(1204, 683, 274, 54), "원본에 적용", orange, 18))
            {
                ApplyStock(o, d);
                return true;
            }
            if (B(R(1204, 748, 274, 54), "새 카드로 복제", mint, 18))
            {
                CloneStock(o, d);
                return true;
            }
            return false;
        }
    }
}
