using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Kixha
{
    public sealed class Stat
    {
        public readonly string Group,
            Key,
            Name;
        public readonly float Min,
            Max,
            Default;
        public readonly bool Multiply,
            Integer;

        Stat(
            string group,
            string key,
            string name,
            float min,
            float max,
            bool mult = false,
            bool integer = false
        )
        {
            Group = group;
            Key = key;
            Name = name;
            Min = mult ? -100000f : min;
            Max = mult ? 100000f : max;
            Multiply = mult;
            Integer = integer;
            Default = mult ? 1 : 0;
        }

        const string G = "Gun",
            P = "CharacterStatModifiers",
            B = "Block";
        public static readonly Stat[] All =
        {
            new Stat(G, "damage", "피해량", .05f, 25, true),
            new Stat(G, "attackSpeed", "발사 간격", .05f, 12, true),
            new Stat(G, "reloadTime", "재장전 시간", .05f, 12, true),
            new Stat(G, "ammo", "탄창 용량", -50, 80, false, true),
            new Stat(G, "numberOfProjectiles", "투사체 수", 0, 24, false, true),
            new Stat(G, "projectileSpeed", "탄속", .05f, 18, true),
            new Stat(G, "reflects", "도탄 횟수", 0, 40, false, true),
            new Stat(G, "bursts", "점사 횟수", 0, 12, false, true),
            new Stat(G, "spread", "탄 퍼짐", -1, 2),
            new Stat(G, "gravity", "탄환 중력", -5, 10, true),
            new Stat(G, "knockback", "밀치기", -10, 25, true),
            new Stat(G, "size", "탄환 크기", -.9f, 15),
            new Stat(G, "dmgMOnBounce", "도탄 후 피해", .05f, 8, true),
            new Stat(G, "speedMOnBounce", "도탄 후 속도", .05f, 8, true),
            new Stat(G, "percentageDamage", "체력 비례 피해", 0, 1),
            new Stat(G, "slow", "둔화", 0, 1),
            new Stat(P, "health", "최대 체력", .05f, 30, true),
            new Stat(P, "movementSpeed", "이동 속도", .05f, 10, true),
            new Stat(P, "jump", "점프력", .1f, 10, true),
            new Stat(P, "numberOfJumps", "추가 점프", 0, 30, false, true),
            new Stat(P, "gravity", "중력", .05f, 6, true),
            new Stat(P, "sizeMultiplier", "몸 크기", .1f, 8, true),
            new Stat(P, "lifeSteal", "흡혈", 0, 5),
            new Stat(P, "regen", "초당 회복", 0, 200),
            new Stat(P, "respawns", "부활 횟수", 0, 10, false, true),
            new Stat(P, "secondsToTakeDamageOver", "피해 분산 시간", 0, 30),
            new Stat(B, "cdMultiplier", "방어 쿨타임", .05f, 10, true),
            new Stat(B, "cdAdd", "방어 대기 초", -5, 15),
            new Stat(B, "additionalBlocks", "추가 방어", 0, 12, false, true),
            new Stat(B, "healing", "방어 시 회복", 0, 300),
            new Stat(B, "forceToAdd", "방어 돌진", -80, 80),
            new Stat(B, "forceToAddUp", "방어 도약", -80, 80),
            new Stat(G, "bulletDamageMultiplier", "탄환 피해", .05f, 25, true),
            new Stat(G, "reloadTimeAdd", "재장전 초", -5, 15),
            new Stat(G, "multiplySpread", "탄 퍼짐 배율", 0, 10, true),
            new Stat(G, "evenSpread", "균등 분산", 0, 2),
            new Stat(G, "drag", "탄환 저항", -5, 15),
            new Stat(G, "timeBetweenBullets", "점사 간격", -1, 5),
            new Stat(G, "projectielSimulatonSpeed", "탄환 시간", .05f, 8, true),
            new Stat(G, "recoilMuiltiplier", "반동", -10, 20, true),
            new Stat(G, "ammoReg", "탄약 재생", 0, 50),
            new Stat(G, "damageAfterDistanceMultiplier", "거리별 피해", .05f, 8, true),
            new Stat(G, "chargeNumberOfProjectilesTo", "충전 투사체", -100, 100),
            new Stat(G, "chargeSpreadTo", "충전 분산", 0, 3),
            new Stat(G, "chargeRecoilTo", "충전 반동", -20, 20),
            new Stat(G, "chargeDamageMultiplier", "충전 피해", -100, 100, true),
            new Stat(G, "chargeSpeedTo", "충전 탄속", -100, 100),
            new Stat(G, "chargeEvenSpreadTo", "충전 균등 분산", -100, 100),
            new Stat(G, "smartBounce", "추적 도탄", 0, 100, false, true),
            new Stat(G, "randomBounces", "무작위 도탄", 0, 100, false, true),
            new Stat(G, "bulletPortal", "탄환 포털", 0, 100, false, true),
            new Stat(G, "dragMinSpeed", "저항 최소 속도", -1000, 1000),
            new Stat(G, "cos", "곡선 비행", -1000, 1000),
            new Stat(G, "projectileSize", "투사체 크기", -1000, 1000),
            new Stat(G, "destroyBulletAfter", "탄환 수명 (초)", -1000, 1000),
            new Stat(G, "forceSpecificAttackSpeed", "고정 발사 간격", -1000, 1000),
            new Stat(G, "overheatMultiplier", "과열", -1000, 1000),
            new Stat(G, "timeToReachFullMovementMultiplier", "이동 가속 시간", -100, 100, true),
        };

        public float Limit(float v) =>
            Math.Min(Max, Math.Max(Min, Integer ? (float)Math.Round(v) : v));

        public static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        public string Show(float v) =>
            (
                Multiply ? "× "
                : v >= 0 ? "+ "
                : ""
            ) + F(v);
    }

    public sealed class Step
    {
        public int Id,
            When,
            Every,
            Hp;
        public float Value;
        public const int Heal = 100,
            Ready = 101,
            Refill = 102,
            Percent = 103;
        public static readonly string[] Events =
        {
            "획득",
            "방어",
            "명중",
            "피격",
            "재장전",
            "발사",
        };
        public static readonly string[] Actions =
        {
            "체력 회복",
            "방어 충전",
            "탄창 충전",
            "최대 체력 % 회복",
        };

        public Step(int id, float value, int when = 0, int every = 1, int hp = 100)
        {
            Id = id;
            Value = value;
            When = when;
            Every = every;
            Hp = hp;
        }

        public Step Copy() => (Step)MemberwiseClone();

        public string Label => When == 0 ? Stat.All[Id].Name : Actions[Id - Heal];
        public string Amount =>
            When == 0 ? Stat.All[Id].Show(Value)
            : Id == Ready || Id == Refill ? ""
            : Stat.F(Value) + (Id == Percent ? "%" : "");
        public string Summary =>
            When == 0
                ? Label + " " + Amount
                : Events[When]
                    + (Every > 1 ? " " + Every + "회" : "")
                    + (Hp < 100 ? " HP≤" + Hp + "%" : "")
                    + " → "
                    + Label
                    + " "
                    + Amount;

        public float Limit(float v) =>
            When == 0 ? Stat.All[Id].Limit(v)
            : Id == Ready || Id == Refill ? 1
            : Math.Min(Id == Percent ? 100 : 500, Math.Max(1, v));

        public bool Fires(ref int count, float hp)
        {
            if (++count < Every)
                return false;
            count = 0;
            return hp <= Hp;
        }
    }

    // Only IDs and editable values travel with the pack. Special effects resolve
    // against the local stock card at install time, never an arbitrary type or path.
    public sealed class Original
    {
        public string Id,
            Title;
        public int Rarity;
        public Dictionary<int, float> Values = new Dictionary<int, float>();
        public List<int> Features = new List<int>();
        public Design Template;
        public Dictionary<int, string> Labels = new Dictionary<int, string>();
        public Dictionary<int, Node> Recipes = new Dictionary<int, Node>();
        public Dictionary<int, int> Owners = new Dictionary<int, int>();

        public void ValidateGraph(Flow flow)
        {
            var used = new HashSet<int>();
            void Visit(Node n, Node parent, int signal)
            {
                if (n.Kind == Op.Bundle)
                {
                    if (
                        !Recipes.TryGetValue(n.Code, out var template)
                        || template.Kind != Op.Bundle
                        || !used.Add(-n.Code - 1)
                    )
                        throw new InvalidDataException("같은 고유 효과 묶음은 한 번만 연결하세요.");
                }
                else if (Flow.Graph(n.Kind))
                {
                    int expected = parent.Kind == Op.Bundle ? -parent.Code - 1 : parent.Code;
                    if (
                        !Owners.TryGetValue(n.Code, out var owner)
                        || owner != (n.Kind == Op.Call ? signal : expected)
                        || n.Kind != Op.Call && !used.Add(n.Code)
                        || n.Kind == Op.Module && parent.Kind != Op.Bundle
                        || (n.Kind == Op.Signal || n.Kind == Op.Property)
                            && parent.Kind != Op.Module
                        || n.Kind == Op.Call && signal == 0
                    )
                        throw new InvalidDataException(
                            "이 고유 블록은 원래 효과의 연결 칸에 놓아 주세요."
                        );
                }
                if (
                    parent != null
                    && (
                        (parent.Kind == Op.Bundle && n.Kind != Op.Module)
                        || (
                            parent.Kind == Op.Module && n.Kind != Op.Signal && n.Kind != Op.Property
                        )
                    )
                )
                    throw new InvalidDataException("동작은 노란색 발동 이벤트 안에 연결하세요.");
                if (
                    n.Kind == Op.Property
                    && n.Code < 4096
                    && n.A.Walk()
                        .Any(a =>
                            a.Kind == Op.Measure
                            || a.Kind == Op.Sensor
                            || a.Kind == Op.Base
                            || a.Kind == Op.Current
                        )
                    && parent != null
                    && Labels[parent.Code].StartsWith("탄환 생성")
                )
                    throw new InvalidDataException(
                        "효과 설정에는 숫자, 변수의 시작값, 연산 블록을 사용하세요."
                    );
                foreach (var child in n.Body.Concat(n.Else))
                    Visit(child, n, n.Kind == Op.Signal ? n.Code : signal);
            }
            foreach (var root in flow.Scripts.Where(r => r.Kind == Op.Hat))
                Visit(root, null, 0);
        }

        static bool SameRecipe(Node a, Node b)
        {
            if (a == null || b == null)
                return a == b;
            return a.Kind == b.Kind
                && a.Code == b.Code
                && a.Value == b.Value
                && SameRecipe(a.A, b.A)
                && SameRecipe(a.B, b.B)
                && a.Body.Count == b.Body.Count
                && a.Else.Count == b.Else.Count
                && a.Body.Zip(b.Body, SameRecipe).All(x => x)
                && a.Else.Zip(b.Else, SameRecipe).All(x => x);
        }

        public void Upgrade(Flow flow)
        {
            foreach (
                var n in flow
                    .Scripts.SelectMany(h => h.Walk())
                    .Where(n => n.Kind == Op.Native)
                    .ToArray()
            )
            {
                if (!Recipes.TryGetValue(n.Code, out var recipe))
                    continue;
                if (recipe.Kind == Op.Hat)
                {
                    var parent = flow
                        .Scripts.SelectMany(h => h.Walk())
                        .First(x => x.Body.Contains(n) || x.Else.Contains(n));
                    if (parent.Kind != Op.Hat || parent.Code != 0)
                        continue;
                    parent.Body.Remove(n);
                    var grow =
                        recipe.Code == 7 ? Flow.Growth(flow) : Flow.ConditionalBoost(flow, Id);
                    grow.At(
                        44,
                        flow.Scripts.Max(h => h.Y + h.Walk().Count(b => !b.Expr) * 55) + 105
                    );
                    if (parent.Body.Count == 0)
                    {
                        int index = flow.Scripts.IndexOf(parent);
                        grow.At(parent.X, parent.Y);
                        flow.Scripts[index] = grow;
                    }
                    else
                        flow.Scripts.Add(grow);
                }
                else
                {
                    n.Kind = Op.Bundle;
                    n.Body = recipe.Copy().Body;
                }
            }
            // Expand unmodified legacy stock bundles only. Retain hand-edited component trees.
            int preset =
                Id == "Homing" ? 0
                : Id == "TargetBounce" ? 1
                : Id == "RadarShot" ? 4
                : -1;
            int feature = preset == 4 ? 2 : 0;
            if (
                preset < 0
                || !Recipes.TryGetValue(feature, out var tree)
                || flow.Names.Length > Flow.MaxVars - 9
            )
                return;
            var bundle = flow.Initial()
                .FirstOrDefault(n => n.Kind == Op.Bundle && n.Code == feature);
            if (bundle == null || !SameRecipe(bundle, tree))
                return;
            var parentHat = flow.Scripts.First(h => h.Body.Contains(bundle));
            parentHat.Body.Remove(bundle);
            if (parentHat.Body.Count == 0)
                flow.Scripts.Remove(parentHat);
            Mechanics.Insert(flow, preset);
        }

        public void Capture()
        {
            var hat = Node.Make(Op.Hat).At(44, 48);
            foreach (int feature in Features)
                hat.With(Node.Make(Op.Native, feature));
            foreach (var pair in Values.OrderBy(p => p.Key))
            {
                var st = Stat.All[pair.Key];
                if (pair.Value != st.Default)
                    hat.With(new Node(Op.Trait, pair.Key, st.Limit(pair.Value)));
            }
            Template = new Design
            {
                Id = Id,
                Source = Id,
                Title = Title,
                Rarity = Rarity,
                Code = new Flow { Scripts = { hat } },
            };
        }

        // Source stays empty. The stock reference is the sole owner of effects and values.
        public Design LinkedCard(string title) =>
            new Design
            {
                Title = title,
                Rarity = Rarity,
                Code = new Flow { Scripts = { Node.Make(Op.Hat).At(44, 48).With(Node.Card(Id)) } },
            };

        // Expand the built-in script into an independent workspace. Native component
        // indices belong to their own template, so keep those in an effect-only call.
        public Node ExpandCall(Flow flow, Node call, int mode)
        {
            var parent = flow.Scripts.FirstOrDefault(h =>
                h.Kind == Op.Hat && h.Code == 0 && h.Body.Contains(call)
            );
            if (parent == null || call.StockId != Id || !flow.Initial().Contains(call))
                throw new InvalidDataException("획득 이벤트 맨 앞의 기본 카드만 펼칠 수 있습니다.");
            int at = parent.Body.IndexOf(call);
            var original = Template.Code;
            var initial = new HashSet<Node>(original.Initial());
            var replacements = new List<Node>();
            var scripts = new List<Node>();
            foreach (var root in original.Scripts)
            {
                if (root.Kind != Op.Hat)
                    continue;
                var copy = Node.Make(Op.Hat, root.Code);
                copy.Value = root.Value;
                foreach (var n in root.Body)
                {
                    if (initial.Contains(n))
                    {
                        if (n.Kind == Op.Trait && mode != 1)
                            replacements.Add(n.Copy());
                    }
                    else if (mode != 2)
                        copy.With(n.Copy());
                }
                if (copy.Body.Count > 0)
                    scripts.Add(copy);
            }
            if (mode != 2 && initial.Any(b => b.Kind == Op.Bundle || b.Kind == Op.Native))
                replacements.Add(Node.Card(Id, 1));
            if (scripts.Count == 0 && replacements.All(x => x.Kind == Op.Stock))
                throw new InvalidDataException("이 카드에서 더 펼칠 수 있는 블록이 없습니다.");
            var vars = scripts
                .SelectMany(n => n.Walk())
                .Where(n => Flow.IsVariable(n.Kind))
                .GroupBy(n => n.Code)
                .ToList();
            if (flow.Names.Length + vars.Count() > Flow.MaxVars)
                throw new InvalidDataException("변수 공간이 부족합니다.");
            foreach (var group in vars)
            {
                int key = group.Key,
                    index = 1;
                string name = original.Names[key],
                    candidate = name;
                while (flow.Names.Contains(candidate))
                    candidate = name.Substring(0, Math.Min(11, name.Length)) + " " + (++index);
                int id = flow.AddVariable(candidate, original.Defaults[key], original.Local[key]);
                foreach (var node in group)
                    node.Code = id;
            }
            parent.Body.RemoveAt(at);
            parent.Body.InsertRange(at, replacements);
            if (parent.Body.Count == 0)
                flow.Scripts.Remove(parent);
            float y = flow
                .Scripts.Select(r =>
                    r.Y
                    + r.Walk()
                        .Where(n => !n.Expr)
                        .Sum(n =>
                            n.Kind == Op.If ? 185
                            : n.Branch ? 106
                            : 62
                        )
                    + 88
                )
                .DefaultIfEmpty(48)
                .Max();
            foreach (var script in scripts)
            {
                flow.Scripts.Add(script.At(44, y));
                y +=
                    script
                        .Walk()
                        .Where(n => !n.Expr)
                        .Sum(n =>
                            n.Kind == Op.If ? 185
                            : n.Branch ? 106
                            : 62
                        ) + 88;
            }
            return scripts.FirstOrDefault() ?? replacements.FirstOrDefault();
        }

        public Design Materialize(Design edit)
        {
            if (edit?.Code != null)
            {
                var copy = edit.Copy();
                Upgrade(copy.Code);
                return copy;
            }
            var d = Template.Copy();
            if (edit != null)
                foreach (var step in edit.Steps)
                    d.SetNumber(step.Id, step.Value);
            return d;
        }
    }

    public sealed class Design
    {
        public string Id = Guid.NewGuid().ToString("N"),
            Title = "새 카드",
            Text = "";
        public int Art,
            Rarity;
        public byte[] Picture = Array.Empty<byte>();
        public string Source = "";
        public Flow Code;

        public Design CloneAs(string title)
        {
            var copy = Copy();
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Title = title;
            return copy;
        }

        public void SetNumber(int key, float value)
        {
            var stat = Stat.All[key];
            var flow = Open();
            var hat = flow.Scripts.FirstOrDefault(h => h.Kind == Op.Hat && h.Code == 0);
            if (hat == null)
            {
                hat = Node.Make(Op.Hat).At(48, 48);
                foreach (var root in flow.Scripts)
                    root.Y += 164;
                flow.Scripts.Insert(0, hat);
            }
            var existing = flow.Initial().Where(b => b.Kind == Op.Trait && b.Code == key).ToArray();
            foreach (var root in flow.Scripts.Where(n => n.Kind == Op.Hat && n.Code == 0))
                root.Body.RemoveAll(n => existing.Contains(n));
            if (value != stat.Default)
                hat.Body.Insert(0, new Node(Op.Trait, key, stat.Limit(value)));
        }

        public Flow Open()
        {
            if (Code == null)
            {
                Code = Flow.ConvertLegacy(Steps);
                Steps.Clear();
            }
            return Code;
        }

        public List<Step> Steps = new List<Step>();

        public Design Copy()
        {
            var c = (Design)MemberwiseClone();
            c.Code = Code?.Copy();
            c.Steps = Steps.Select(s => s.Copy()).ToList();
            return c;
        }

        public Dictionary<int, float> Values()
        {
            var d = new Dictionary<int, float>();
            foreach (var s in Code != null ? Code.Traits() : Steps.Where(x => x.When == 0))
            {
                var st = Stat.All[s.Id];
                if (!d.TryGetValue(s.Id, out float v))
                    v = st.Default;
                d[s.Id] = st.Limit(st.Multiply ? v * s.Value : v + s.Value);
            }
            return d;
        }
    }

    public sealed class Pack
    {
        public const int MaxSize = 32 * 1024 * 1024,
            MaxImage = 3 * 1024 * 1024;
        public string Title = "나의 카드팩";
        public List<Design> Cards = new List<Design>(),
            Edits = new List<Design>();

        public Pack Copy() =>
            new Pack
            {
                Title = Title,
                Cards = Cards.Select(c => c.Copy()).ToList(),
                Edits = Edits.Select(c => c.Copy()).ToList(),
            };

        public static Pack Sample()
        {
            var p = new Pack { Title = "궤도 이탈" };
            p.Cards.Add(
                new Design
                {
                    Title = "반사 궤도",
                    Text = "세 번째 명중마다 방어를 충전합니다.",
                    Rarity = 1,
                    Art = 0,
                    Steps = new List<Step>
                    {
                        new Step(6, 3),
                        new Step(12, 1.25f),
                        new Step(0, .8f),
                        new Step(Step.Ready, 1, 2, 3),
                    },
                }
            );
            p.Cards.Add(
                new Design
                {
                    Title = "비상 착륙",
                    Text = "체력이 절반 이하일 때 방어하면 회복합니다.",
                    Art = 1,
                    Steps = new List<Step>
                    {
                        new Step(26, .8f),
                        new Step(26, .9f),
                        new Step(31, 10),
                        new Step(Step.Percent, 18, 1, 1, 50),
                    },
                }
            );
            p.Cards.Add(
                new Design
                {
                    Title = "혜성 폭풍",
                    Text = "여섯 발마다 탄창이 충전됩니다.",
                    Art = 2,
                    Rarity = 2,
                    Steps = new List<Step>
                    {
                        new Step(4, 4),
                        new Step(8, .18f),
                        new Step(0, .55f),
                        new Step(3, 4),
                        new Step(Step.Refill, 1, 5, 6),
                    },
                }
            );
            return p;
        }

        static void Check(bool ok)
        {
            if (!ok)
                throw new InvalidDataException("카드팩 형식 또는 값이 잘못되었습니다.");
        }

        static string Valid(string t, int length, bool blank = false)
        {
            Check(
                t != null
                    && t.Length <= length
                    && (blank || !string.IsNullOrWhiteSpace(t))
                    && t.All(c => !char.IsControl(c) && c != '<' && c != '>')
            );
            return t;
        }

        public void Validate()
        {
            Valid(Title, 40);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Check(Cards.Count <= 100 && Edits.Count <= 256);
            long size = 0;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in Cards.Concat(Edits))
            {
                bool edit = Edits.Contains(c);
                Check(ids.Add(Valid(c.Id, 160)) && (edit || Guid.TryParseExact(c.Id, "N", out _)));
                Valid(c.Title, 48);
                if (!edit)
                    Check(names.Add(c.Title.Trim()));
                Valid(c.Source, 160, true);
                Check(c.Source == "" || (c.Code != null && (!edit || c.Source == c.Id)));
                Valid(c.Text, 120, true);
                Check(
                    c.Art >= 0
                        && c.Art < 6
                        && c.Rarity >= 0
                        && c.Rarity < 3
                        && c.Picture.Length <= MaxImage
                        && c.Steps.Count <= 48
                );
                if (c.Code != null)
                {
                    Check(c.Steps.Count == 0 && (!edit || c.Source == c.Id));
                    if (c.Source == "")
                        Check(
                            !c
                                .Code.Scripts.SelectMany(n => n.Walk())
                                .Any(n => n.Kind == Op.Native || Flow.Graph(n.Kind))
                        );
                    c.Code.Validate();
                }
                size += c.Picture.Length;
                Check(size < MaxSize);
                if (c.Picture.Length > 0)
                    Check(!edit && ImageOK(c.Picture));
                var keys = new HashSet<int>();
                foreach (var s in c.Steps)
                {
                    Check(
                        s.When >= 0
                            && s.When < Step.Events.Length
                            && s.Every >= 1
                            && s.Every <= 99
                            && s.Hp >= 1
                            && s.Hp <= 100
                    );
                    Check(
                        s.When == 0
                            ? s.Id >= 0 && s.Id < Stat.All.Length
                            : !edit && s.Id >= Step.Heal && s.Id <= Step.Percent
                    );
                    Check(s.Limit(s.Value) == s.Value && (!edit || keys.Add(s.Id)));
                }
            }
        }

        // Only normalized PNGs are stored. Check IHDR before giving bytes to Unity.
        public static bool ImageOK(byte[] b)
        {
            if (
                b.Length < 33
                || b.Length > MaxImage
                || !b.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            )
                return false;
            for (int i = 16; i <= 20; i += 4)
                if (
                    b[i] != 0
                    || b[i + 1] != 0
                    || b[i + 2] * 256 + b[i + 3] < 1
                    || b[i + 2] * 256 + b[i + 3] > 1024
                )
                    return false;
            return true;
        }

        static readonly Encoding Utf = new UTF8Encoding(false, true);

        // A legacy pack must keep the same displayed code when a card is only viewed.
        internal static string PeerStatus(int others, int same, int missing) =>
            others == 0 ? "waiting"
            : same == others ? "matched"
            : same + missing == others ? "unknown"
            : "different";

        public byte[] EditorBytes()
        {
            if (Cards.All(c => c.Code != null))
                return Encode();
            var normalized = Copy();
            foreach (var card in normalized.Cards)
                card.Open();
            return normalized.Encode();
        }

        public byte[] Encode()
        {
            Validate();
            using (var m = new MemoryStream())
            using (var w = new BinaryWriter(m, Utf))
            {
                bool functions = Cards
                    .Concat(Edits)
                    .Any(d =>
                        d.Code != null
                        && d.Code.Scripts.Any(h => h.Walk().Any(n => n.Kind == Op.Stock))
                    );
                w.Write(functions ? 0x06454352 : 0x05454352);
                w.Write(Title);
                foreach (var list in new[] { Cards, Edits })
                {
                    w.Write(list.Count);
                    foreach (var c in list)
                    {
                        w.Write(c.Id);
                        w.Write(c.Source);
                        w.Write(c.Title);
                        w.Write(c.Text);
                        w.Write(c.Art);
                        w.Write(c.Rarity);
                        w.Write(c.Picture.Length);
                        w.Write(c.Picture);
                        w.Write(c.Steps.Count);
                        foreach (var s in c.Steps)
                        {
                            w.Write(s.Id);
                            w.Write(s.Value);
                            w.Write(s.When);
                            w.Write(s.Every);
                            w.Write(s.Hp);
                        }
                        w.Write(c.Code != null);
                        c.Code?.Write(w, true);
                    }
                }
                Check(m.Length <= MaxSize - 32);
                using (var sha = SHA256.Create())
                    w.Write(sha.ComputeHash(m.ToArray()));
                return m.ToArray();
            }
        }

        public static Pack Decode(byte[] b)
        {
            Check(b.Length <= MaxSize && b.Length >= 48);
            using (var sha = SHA256.Create())
                Check(sha.ComputeHash(b, 0, b.Length - 32).SequenceEqual(b.Skip(b.Length - 32)));
            using (var m = new MemoryStream(b, 0, b.Length - 32))
            using (var r = new BinaryReader(m, Utf))
            {
                int magic = r.ReadInt32();
                Check(
                    magic == 0x01454352
                        || magic == 0x02454352
                        || magic == 0x03454352
                        || magic == 0x04454352
                        || magic == 0x05454352
                        || magic == 0x06454352
                );
                var p = new Pack { Title = r.ReadString() };
                if (magic < 0x05454352)
                    r.ReadInt32(); // Discard retired group ratio.
                foreach (var list in new[] { p.Cards, p.Edits })
                {
                    int n = r.ReadInt32();
                    Check(n >= 0 && n <= (list == p.Cards ? 100 : 256));
                    for (int i = 0; i < n; i++)
                    {
                        var c = new Design
                        {
                            Id = r.ReadString(),
                            Source = magic >= 0x03454352 ? r.ReadString() : "",
                            Title = r.ReadString(),
                            Text = r.ReadString(),
                            Art = r.ReadInt32(),
                            Rarity = r.ReadInt32(),
                        };
                        int len = r.ReadInt32();
                        Check(len >= 0 && len <= MaxImage);
                        c.Picture = r.ReadBytes(len);
                        Check(c.Picture.Length == len);
                        int steps = r.ReadInt32();
                        Check(steps >= 0 && steps <= 48);
                        for (int j = 0; j < steps; j++)
                            c.Steps.Add(
                                new Step(
                                    r.ReadInt32(),
                                    r.ReadSingle(),
                                    r.ReadInt32(),
                                    r.ReadInt32(),
                                    r.ReadInt32()
                                )
                            );
                        if (magic != 0x01454352 && r.ReadBoolean())
                            c.Code = Flow.Read(r, magic >= 0x04454352);
                        list.Add(c);
                    }
                }
                Check(m.Position == m.Length);
                p.Validate();
                return p;
            }
        }

        public static Pack Load(string path)
        {
            using (var f = File.OpenRead(path))
            {
                Check(f.Length <= MaxSize);
                using (var r = new BinaryReader(f))
                    return Decode(r.ReadBytes((int)f.Length));
            }
        }

        public static void Save(string path, byte[] bytes)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                if (!Load(tmp).Encode().SequenceEqual(bytes))
                    throw new InvalidDataException("카드팩 저장 검증 실패");
                if (File.Exists(path))
                    File.Replace(tmp, path, null);
                else
                    File.Move(tmp, path);
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
        }
    }
}
