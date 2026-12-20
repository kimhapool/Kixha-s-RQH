using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Kixha
{
    internal sealed partial class Studio
    {
        int valueTarget = Flow.Bullet,
            targetGroup,
            variableIndex;
        bool picking;
        string valueFilter = "";
        Vector2 varsScroll,
            targetScroll,
            monitorScroll,
            bindingScroll;
        Flow varsDraft;
        Machine previewShot;
        float previewAge;
        readonly HashSet<Node> folded = new HashSet<Node>();
        static readonly Op[] values =
        {
            Op.Set,
            Op.Increase,
            Op.Scale,
            Op.Reset,
            Op.Current,
            Op.Base,
        };
        static readonly string[] valueTitles =
        {
            "정하기",
            "더하기",
            "곱하기",
            "복원",
            "현재 값",
            "처음 값",
        };

        static string ValueName(Node n) =>
            Flow.TargetName(n.Code) + " " + valueTitles[(int)n.Kind - (int)Op.Set];

        static readonly string[] targetTabs = { "이 탄환", "무기", "캐릭터", "방어" };

        static int TargetGroup(int id) =>
            id == Flow.Health ? 2
            : id >= Flow.Bullet ? 0
            : Stat.All[id].Group == "Gun" ? 1
            : Stat.All[id].Group == "Block" ? 3
            : 2;

        Original Origin => Library.FirstOrDefault(o => o.Id == Card.Source);

        string GraphName(Node n)
        {
            if (n.Kind == Op.Bundle)
                return n.Code == 12 ? "탄환 색상"
                    : n.Code > 3 ? Flow.NativeNames[n.Code]
                    : new[] { "발사 및 충돌 처리", "방어 효과", "플레이어 능력", "전용 투사체" }[
                        n.Code
                    ];
            if (Origin != null && Origin.Labels.TryGetValue(n.Code, out var label))
                return label;
            return "연결 확인";
        }

        void BeginPicker(Node n)
        {
            picking = true;
            targetScroll = Vector2.zero;
            valueFilter = "";
            targetGroup = TargetGroup(n?.Code ?? valueTarget);
            editTarget = n;
            draft = n?.Copy();
            popup = 6;
            GUI.FocusControl(null);
        }

        void TargetPicker()
        {
            T(R(445, 181, 551, 57), "값을 바꿀 대상", 24, paint[7], true);
            if (B(R(1017, 188, 63, 43), "×", soft, 22))
            {
                popup = 0;
                picking = false;
                return;
            }
            for (int j = 0; j < 4; j++)
                if (
                    B(
                        R(442 + 161 * j, 253, 153, 44),
                        targetTabs[j],
                        targetGroup == j ? paint[7] : soft
                    )
                )
                {
                    targetGroup = j;
                    targetScroll = Vector2.zero;
                    valueFilter = "";
                }
            string queryText = Field(R(442, 311, 636, 42), valueFilter, 24, "targetfilter", 16);
            if (queryText != valueFilter)
            {
                targetScroll = Vector2.zero;
                valueFilter = queryText;
            }
            if (valueFilter == "" && GUI.GetNameOfFocusedControl() != "targetfilter")
                T(R(455, 311, 305, 42), "이름으로 검색", 15, muted);
            var ids = Enumerable
                .Range(0, Stat.All.Length)
                .Concat(new[] { Flow.Health })
                .Concat(Enumerable.Range(Flow.Bullet, Flow.BulletNames.Length))
                .Where(i =>
                    TargetGroup(i) == targetGroup
                    && Flow.TargetName(i).IndexOf(valueFilter, StringComparison.OrdinalIgnoreCase)
                        >= 0
                )
                .ToList();
            targetScroll = GUI.BeginScrollView(
                R(442, 369, 643, 302),
                targetScroll,
                R(0, 0, 617, Math.Max(301, ((ids.Count + 1) / 2) * 50))
            );
            int picked = -1;
            for (int j = 0; j < ids.Count; j++)
            {
                int id = ids[j];
                if (
                    B(
                        R(j % 2 * 308, j / 2 * 50, 301, 44),
                        id >= Flow.Bullet
                            ? Flow.BulletNames[id - Flow.Bullet]
                            : Flow.TargetName(id),
                        id == (editTarget?.Code ?? valueTarget) ? mint : soft,
                        16
                    )
                )
                    picked = id;
            }
            GUI.EndScrollView();
            if (picked >= 0)
            {
                valueTarget = picked;
                picking = false;
                popup = 0;
                if (editTarget != null)
                    Mutate(() => editTarget.Code = picked, editTarget);
                scroll = Vector2.zero;
            }
        }

        void BeginVariables()
        {
            varsDraft = FlowNow.Copy();
            varsScroll = Vector2.zero;
            picking = false;
            popup = 6;
            editTarget = null;
            numberKey = "";
        }

        void VariableManager()
        {
            T(R(439, 240, 207, 36), "변수 이름", 15, muted, true);
            T(R(667, 240, 112, 36), "시작값", 15, muted, true);
            T(R(832, 240, 168, 36), "저장 범위", 15, muted, true);
            var v = varsDraft;
            int drop = -1;
            varsScroll = GUI.BeginScrollView(
                R(436, 280, 655, 332),
                varsScroll,
                R(0, 0, 626, Math.Max(331, v.Names.Length * 62))
            );
            for (int i = 0; i < v.Names.Length; i++)
            {
                float y = i * 62;
                v.Names[i] = Field(R(2, y, 212, 49), v.Names[i], 16, "vn" + i, 16);
                v.Defaults[i] = Number(
                    R(223, y, 155, 49),
                    v.Defaults[i],
                    "vd" + i,
                    f => Mathf.Clamp(f, -100000, 100000),
                    1
                );
                if (
                    B(
                        R(387, y, 168, 49),
                        v.Local[i] ? "탄환별 초기화" : "카드 공유",
                        v.Local[i] ? paint[7] : purple,
                        15
                    )
                )
                    v.Local[i] = !v.Local[i];
                if (B(R(563, y, 55, 49), "삭제", C(0x663247), 14))
                    drop = i;
            }
            GUI.EndScrollView();
            if (drop >= 0)
            {
                if (!v.RemoveVariable(drop))
                    Msg("사용 중인 변수나 마지막 변수는 삭제할 수 없습니다.");
                GUI.FocusControl(null);
                numberKey = "";
            }
            if (B(R(440, 637, 243, 55), "+  변수 만들기", purple))
            {
                int i = 1;
                while (v.Names.Contains("변수 " + i))
                    i++;
                variableIndex = v.AddVariable("변수 " + i);
                varsScroll.y = Math.Max(0, v.Names.Length * 62 - 324);
                GUI.FocusControl(null);
            }
            if (B(R(695, 637, 138, 55), "취소"))
                popup = 0;
            if (B(R(844, 637, 234, 55), "적용", mint))
            {
                v.Names = v.Names.Select(x => x.Trim()).ToArray();
                if (!v.Names.All(Flow.ValidName) || v.Names.Distinct().Count() != v.Names.Length)
                {
                    Msg("겹치지 않는 변수 이름을 입력하세요.");
                    return;
                }
                Commit(v, null);
                popup = 0;
                scroll = Vector2.zero;
                variableIndex = Mathf.Clamp(variableIndex, 0, v.Names.Length - 1);
            }
        }

        void TestShot()
        {
            previewAge = 0;
            previewShot = new Machine(sim.Program, sim);
            previewShot.Values[100] = 1;
            previewShot.Values[101] = 55;
            previewShot.Values[103] = 20;
            if (spatialPreview)
                range = new RangeTest(previewShot, previewDesign, Trace)
                {
                    Aim = aim,
                    Cover = cover,
                };
            foreach (var key in Enumerable.Range(100, Flow.BulletNames.Length))
                previewShot.ReadStat(key, true);
            previewShot.WriteValue = (k, v) =>
            {
                if (range != null)
                    range.Write(k, v);
                if (k >= Flow.Bullet && (!spatialPreview || k < 113))
                    Trace(Flow.BulletNames[k - Flow.Bullet] + "   " + Stat.F(v));
            };
            foreach (var pair in previewDesign.Values())
            {
                var key = Flow.ShotTrait(pair.Key);
                if (key >= 0)
                    previewShot.Change(
                        Stat.All[pair.Key].Multiply ? Op.Scale : Op.Increase,
                        key,
                        pair.Value
                    );
            }
            previewShot.ApplyDefaults(sim);
            previewShot.Fire(5);
            previewShot.Fire(6);
        }

        void StepPreview(float dt)
        {
            if (previewShot == null || dt <= 0)
                return;
            var m = previewShot;
            var v = m.Inputs;
            v[13] = dt;
            v[14] = previewAge += dt;
            if (range != null && !range.Move(dt))
                return;
            v[12] = Math.Abs(m.ReadStat(103)) * dt;
            v[11] += v[12];
            m.Tick(dt);
            m.Fire(7);
        }

        void Monitor()
        {
            var shot = previewShot;
            for (int i = 0; i < 9; i++)
            {
                string name =
                    i < 6 ? Step.Events[i]
                    : i == 6 ? "새 탄환"
                    : i == 7 ? "비행"
                    : "충돌";
                if (
                    B(
                        R(1204 + i % 3 * 93, 370 + i / 3 * 42, 87, 36),
                        name,
                        touched != null
                            && touched.Code == i
                            && Time.realtimeSinceStartup - flash < .42f
                                ? gold
                            : i >= 6 ? C(0x344659)
                            : soft,
                        15
                    )
                )
                {
                    lit.Clear();
                    Trace("▶  " + name);
                    flash = Time.realtimeSinceStartup;
                    touched = Node.Make(Op.Hat, i);
                    if (i < 6)
                        sim.Fire(i);
                    if (i == 6 || i == 5 && sim.HasShots || i >= 7 && previewShot == null)
                        TestShot();
                    if (i == 7)
                    {
                        paused = true;
                        StepPreview(.05f);
                    }
                    if (i == 8)
                    {
                        if (range != null)
                            range.Wall();
                        else
                            previewShot.Fire(8);
                    }
                }
            }
            if (shot != null)
                T(
                    R(1204, 499, 274, 30),
                    "거리 "
                        + Stat.F((float)Math.Round(shot.Inputs[11], 1))
                        + "   크기 "
                        + Stat.F((float)Math.Round(shot.ReadStat(100), 2))
                        + "   피해 "
                        + Stat.F((float)Math.Round(shot.ReadStat(101), 1)),
                    14,
                    paint[7],
                    true
                );
            T(R(1204, 533, 141, 33), "변수   " + FlowNow.Names.Length, 15, purple, true);
            if (
                (sim.Running > 0 || shot != null)
                && B(R(1370, 533, 108, 33), paused ? "계속" : "일시정지", paused ? mint : soft, 14)
            )
                paused = !paused;
            monitorScroll = GUI.BeginScrollView(
                R(1203, 572, 283, 94),
                monitorScroll,
                R(0, 0, 257, Math.Max(93, FlowNow.Names.Length * 28))
            );
            for (int i = 0; i < FlowNow.Names.Length; i++)
            {
                T(
                    R(3, i * 28, 166, 27),
                    FlowNow.Names[i],
                    15,
                    FlowNow.Local[i] ? paint[7] : purple,
                    true
                );
                T(R(164, i * 28, 86, 27), Stat.F((shot ?? sim).ReadVar(i)), 15, white, true, End);
            }
            GUI.EndScrollView();
        }
    }
}
