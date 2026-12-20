using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace Kixha
{
    // Every route originates from a serialized UnityEvent on the local, installed card.
    // The pack only holds indices. It cannot name a type, field, method or prefab.
    [DefaultExecutionOrder(-10000)]
    public sealed class EffectRelay : MonoBehaviour
    {
        public Component Target;
        public string Field,
            CardId;
        public int Signal;
        public int[] Calls;
        internal Machine Fallback;

        void Update()
        {
            if (Fallback != null && Fallback.Running != 0)
                Fallback.Tick(Plugin.FrameTime());
        }

        void Awake()
        {
            if (Target)
                Plugin.Wire(this);
        }
    }

    public sealed class LiveParameter : MonoBehaviour
    {
        public Component Target;
        public string Field,
            CardId;
        public int Parameter;
        internal Action Sync;

        void Start()
        {
            Plugin.BindLive(this);
            Sync?.Invoke();
        }

        void Update()
        {
            Sync?.Invoke();
        }

        void OnDestroy()
        {
            Sync = null;
        }
    }

    public sealed partial class Plugin
    {
        static readonly Dictionary<string, string> terms = new Dictionary<string, string>
        {
            { "Add", "더하기" },
            { "CapScale", "크기 상한" },
            { "DisableEvent", "비활성화" },
            { "EmpowerStopBlockObjectFollow", "강화 시 추적 해제" },
            { "EnableEvent", "활성화" },
            { "GunLevel", "무기 단계" },
            { "Interupt", "중단" },
            { "LineEffect", "선 효과" },
            { "OnDisable", "비활성화할 때" },
            { "PlayLineAnimation", "선 애니메이션" },
            { "PlayOffset", "위치 재생" },
            { "PlayWidth", "너비 재생" },
            { "Rescale", "크기 재계산" },
            { "RescaleFromDamagePart", "피해 비례 크기" },
            { "Saw", "톱날" },
            { "ScaleEvent", "크기 변화" },
            { "ScaleTrailFromDamage", "피해 비례 궤적" },
            { "SetColor", "색상 정하기" },
            { "SetSpriteColor", "그림 색상" },
            { "SpawnedAttack", "생성한 공격" },
            { "SpawnedAttack_ParentPlayer", "공격 주인 연결" },
            { "ThereCanOnlyBeOne", "중복 제거" },
            { "TryEvent", "발동 시도" },
            { "TurnOff", "끄기" },
            { "TurnOn", "켜기" },
            { "cooldownSuccess", "방어 성공 대기 시간" },
            { "delayOtherActions", "다른 효과 지연" },
            { "destroyAfterAttack", "공격 후 제거" },
            { "destroyAfterSeconds", "제거 시간" },
            { "destroyObject", "객체 제거" },
            { "destroyRoot", "최상위 객체 제거" },
            { "disableTrailRenderer", "궤적 숨김" },
            { "flyingFor", "공중 유지 시간" },
            { "forceIgnoreMass", "질량 무시" },
            { "forcePerLevel", "단계당 힘" },
            { "immunity", "무적 시간" },
            { "increasePerShot", "발사당 증가량" },
            { "inheritScaleFactor", "크기 상속 비율" },
            { "knockBackPerLevel", "단계당 밀침" },
            { "locallySimulated", "로컬 계산" },
            { "mainDrill", "주 관통 효과" },
            { "max", "최대값" },
            { "min", "최소값" },
            { "muiltiplier", "배율" },
            { "objectForceMultiplier", "물체 밀침 배율" },
            { "onLevelUp", "단계 상승 시" },
            { "onStart", "시작할 때" },
            { "physicsObjectM", "물체 힘 배율" },
            { "playSound", "소리 재생" },
            { "pow", "거듭제곱" },
            { "prediction", "예측량" },
            { "radius", "반경" },
            { "rayLength", "감지 거리" },
            { "rayUp", "위쪽 보정" },
            { "raycastCollision", "충돌 검사" },
            { "removeAt", "제거 거리" },
            { "scaleWithRange", "범위 비례" },
            { "scaleWithScale", "크기 비례" },
            { "scalingDrag", "회전 저항" },
            { "shake", "흔들림" },
            { "shrink", "축소" },
            { "snap", "즉시 회전" },
            { "speedModFlat", "기본 속도 배율" },
            { "staticRangeMultiplier", "고정 범위 배율" },
            { "stopForce", "정지력" },
            { "target", "대상" },
            { "timePerLevel", "단계당 시간" },
            { "triggerEndOnDestroy", "제거 시 종료" },
            { "triggerEndOnDisable", "비활성 시 종료" },
            { "triggerStartOnEnable", "활성 시 시작" },
            { "triggerStartOnStart", "생성 시 시작" },
            { "useTimeScale", "시간 배율 사용" },
            { "usedTimeScale", "시간 배율 사용" },
            { "attackID", "공격 번호" },
            { "useLocalTransformForInstanceID", "로컬 좌표로 구분" },
            { "zeroZ", "깊이 고정" },
            { "spawnAsChild", "대상에 붙이기" },
            { "stickToBigTargets", "큰 대상에 부착" },
            { "stickToAllTargets", "모든 대상에 부착" },
            { "removeScriptsFromProjectileObject", "탄환 동작 제거" },
            { "scaleWithDamage", "피해 비례" },
            { "ChangeColorOverTime", "시간별 색상" },
            { "DeathEvent", "사망 시 발동" },
            { "Respawn", "부활" },
            { "Reset", "초기화" },
            { "attackSpeedMultiplier", "공격 속도 배율" },
            { "trigger", "발동" },
            { "triggerOnStart", "시작 시 실행" },
            { "useColorOverTime", "시간별 색상" },
            { "mask", "충돌 대상" },
            { "onGround", "착지 시" },
            { "widthMultiplier", "너비 배율" },
            { "BlockTrigger", "방어 동작 감지" },
            { "triggerEvent", "발동했을 때" },
            { "triggerEventEarly", "발동 직전" },
            { "triggerFirstBlockThatDelaysOthers", "첫 방어 시작" },
            { "triggerSuperFirstBlock", "방어 준비" },
            { "successfulBlockEvent", "탄환 방어 성공" },
            { "blockRechargeEvent", "방어 충전 완료" },
            { "SpawnObjects", "효과 생성" },
            { "Spawn", "생성하기" },
            { "AttackLevel", "카드 중첩" },
            { "LevelScale", "단계별 크기" },
            { "attackLevel", "현재 단계" },
            { "levelScaleM", "단계당 배율" },
            { "AttackTrigger", "발사 감지" },
            { "DealtDamageTrigger", "피해를 입혔을 때" },
            { "SpawnObjectOnDealDamage", "누적 피해 조건" },
            { "Refresh", "방어 충전" },
            { "ResetBlock", "방어 초기화" },
            { "time", "지속 시간" },
            { "duration", "적용 시간" },
            { "interval", "적용 간격" },
            { "damage", "피해량" },
            { "damageNeeded", "필요 피해량" },
            { "range", "영향 반경" },
            { "force", "밀치는 힘" },
            { "slow", "둔화" },
            { "fastSlow", "즉시 둔화" },
            { "stun", "기절 시간" },
            { "silence", "침묵 시간" },
            { "gravity", "중력" },
            { "speed", "속도" },
            { "RayHitPoison", "명중 → 지속 피해" },
            { "ScreenEdgeBounce", "화면 경계에서 반사" },
            { "TrickShot", "거리 비례 성장" },
            { "SetScaleFromSizeAndExtraSize", "충돌 크기에 맞추기" },
            { "RayHitDrill", "벽 충돌 → 관통" },
            { "metersOfDrilling", "관통 거리" },
            { "speedMod", "관통 속도 배율" },
            { "Homing", "적 탐색 → 유도" },
            { "amount", "세기" },
            { "drag", "저항" },
            { "spread", "흩어짐" },
            { "Teleport", "조준 방향으로 순간 이동" },
            { "distance", "이동 거리" },
            { "StatsAfterDealingDamage", "명중 → 능력 강화" },
            { "StatsWhenFullHP", "체력 조건 → 능력 강화" },
            { "healthThreshold", "체력 비율 이상" },
            { "healthMultiplier", "체력 배율" },
            { "hpMultiplier", "체력 배율" },
            { "sizeMultiplier", "크기 배율" },
            { "movementSpeedMultiplier", "이동 속도 배율" },
            { "jumpMultiplier", "점프력 배율" },
            { "turnOnEvent", "조건 충족" },
            { "turnOffEvent", "조건 해제" },
            { "startEvent", "시작할 때" },
            { "endEvent", "끝날 때" },
            { "ToggleStats", "능력 전환" },
            { "Chase", "적 추격 감지" },
            { "Teleport.Go", "순간 이동" },
            { "PlayerInRangeTrigger", "범위 안 대상 감지" },
            { "PlayerInRangeSlow", "범위 내 둔화" },
            { "slowAmount", "둔화량" },
            { "maxSlow", "최대 둔화" },
            { "ShieldCharge", "방어 시 돌진" },
            { "knockBack", "밀침" },
            { "damagePerLevel", "단계당 피해" },
            { "RotatingShooter", "원형 발사" },
            { "bulletsToFire", "발사 수" },
            { "Gun", "발사 무기" },
            { "PlayerDoJump", "점프" },
            { "multiplier", "배율" },
            { "PlayerDoBlock", "방어 실행" },
            { "DoPlayerReload", "재장전" },
            { "ReloadTigger", "재장전 감지" },
            { "DuringReloadTrigger", "재장전 중 반복" },
            { "triggerEndEvent", "종료할 때" },
            { "CooldownCondition", "재사용 시간 조건" },
            { "CooldownWindUp", "연속 발동 가속" },
            { "cooldown", "재사용 시간" },
            { "cd", "재사용 시간" },
            { "DelayEvent", "시간 지연" },
            { "delayedEvent", "대기 후 실행" },
            { "Explosion", "범위 폭발" },
            { "Explosion_Overpower", "체력 비례 폭발" },
            { "Explode", "폭발하기" },
            { "auto", "자동 실행" },
            { "repeating", "반복" },
            { "ignoreTeam", "아군 제외" },
            { "ignoreWalls", "벽 무시" },
            { "RemoveAfterSeconds", "시간 경과 → 제거" },
            { "seconds", "대기 시간" },
            { "RespawnEvent", "부활 감지" },
            { "RegenerateAfterStandStill", "정지 시 회복" },
            { "heal", "회복량" },
            { "Empower", "방어 → 다음 탄환 강화" },
            { "dmgMultiplier", "피해 배율" },
            { "speedMultiplier", "탄속 배율" },
            { "DodgeGround", "지형 회피" },
            { "RemoteControl", "조준 방향으로 회전" },
            { "rotateSpeed", "회전 속도" },
            { "Thruster", "부착 → 추진" },
            { "RadarShot", "대상 추적" },
            { "ReflectEvent", "반사 감지" },
            { "BounceTrigger", "도탄 감지" },
            { "BounceEffectRetarget", "도탄 후 목표 재탐색" },
            { "StunPlayer", "플레이어 기절" },
            { "AbyssalCountdown", "정지 시간 감지" },
            { "timeToFill", "충전 시간" },
            { "timeToEmpty", "소모 시간" },
            { "DealDamageToPlayer", "체력 차감" },
            { "lethal", "치명 피해 허용" },
            { "triggerOnEveryShot", "탄환마다 실행" },
            { "allowSelfDmg", "자해 포함" },
            { "AddShake", "화면 흔들기" },
            { "Play", "재생" },
            { "Stop", "중지" },
            { "PlayStart", "재생 시작" },
            { "PlayEnd", "재생 종료" },
            { "Go", "실행" },
            { "DoReload", "재장전하기" },
            { "ParticleSystem", "입자" },
            { "SoundUnityEventPlayer", "소리" },
            { "set_enabled", "활성 전환" },
            { "Attack", "발사" },
            { "DoJump", "점프하기" },
            { "scaleStacks", "중첩 시 확대" },
            { "scaleStackM", "중첩 배율" },
            { "scaleFromDamage", "피해 연동 크기" },
            { "numberOfSpawns", "생성 개수" },
            { "normalOffset", "위치 보정" },
            { "inheritScale", "크기 상속" },
            { "priority", "우선순위" },
            { "scalePerSize", "크기별 배율" },
            { "scaleRadius", "반경 비례" },
            { "scaleDmg", "피해 비례" },
            { "scaleForce", "힘 비례" },
            { "scaleStun", "기절 비례" },
            { "scaleSlow", "둔화 비례" },
            { "scaleSilence", "침묵 비례" },
            { "projectileSpeed", "탄속" },
            { "numberOfProjectiles", "투사체 수" },
            { "multiplySpread", "분산 배율" },
            { "charge", "충전량" },
            { "respawns", "부활 횟수" },
            { "RayHitReflect", "탄환 반사" },
            { "ChangeColor", "색상 변경" },
            { "UnparentOnHit", "명중 시 분리" },
            { "MoveForward", "전진" },
            { "FollowTransform", "위치 추적" },
            { "ApplyRootScale", "부모 크기 적용" },
            { "DoBlock", "방어하기" },
            { "CounterUI", "남은 시간 표시" },
            { "Implosion", "중심으로 끌어당기기" },
            { "LineEffectExplosionModifier", "폭발 선 효과" },
            { "LineRangeEffect", "범위 표시" },
            { "ParticleExplosionModifier", "폭발 입자 효과" },
            { "SetTeamColorFromSpawnedAttack", "공격자 색상 지정" },
            { "StartEvent", "생성 감지" },
            { "ResetMultipliers", "배율 복원" },
            { "ResetCounter", "타이머 초기화" },
            { "ProjectileHitEmpower", "명중 지점에서 방어 발동" },
            { "Clear", "지우기" },
            { "DoShake", "화면 흔들기" },
            { "bounceEvent", "도탄할 때" },
            { "clampDist", "최대 거리" },
            { "disableEvent", "꺼질 때" },
            { "dmg", "피해량" },
            { "dmgPer100Hp", "체력 100당 피해" },
            { "doneEvent", "완료할 때" },
            { "enableEvent", "켜질 때" },
            { "GameObject", "객체" },
            { "SetActive", "활성 전환" },
            { "outOfAmmoEvent", "탄창이 비었을 때" },
            { "PokeEvent", "접촉 감지" },
            { "reviveEvent", "부활했을 때" },
            { "unparentEvent", "분리했을 때" },
        };

        static string Term(string key) =>
            terms.TryGetValue(key, out var v)
                ? v
                : Stat.All.FirstOrDefault(stat => stat.Key == key)?.Name ?? key;

        static readonly HashSet<string> cosmetic = new HashSet<string>(
            "ProceduralImage FreeModifier RoundModifier BlinkStep LineEffect PlayLineAnimation FollowPlayer SetTeamColor SetTeamColorSpecific SetTeamColorFromParentPlayer PlayerWobblePosition FlickerEvent RotSpring CodeAnimation RaycastSetScale RaycastForward SetSpriteColor SoundUnityEventPlayer".Split(
                ' '
            )
        );
        static readonly HashSet<string> guns = new HashSet<string>(
            "damage projectileSpeed attackSpeed knockback gravity spread multiplySpread evenSpread slow numberOfProjectiles ammo reflects bursts timeBetweenBullets projectileSize size drag percentageDamage".Split(
                ' '
            )
        );

        static bool Scalar(FieldInfo f) =>
            f.FieldType == typeof(float)
            || f.FieldType == typeof(int)
            || f.FieldType == typeof(bool);

        static readonly BindingFlags fields =
            BindingFlags.Instance
            | BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;

        sealed class Recipe
        {
            internal Original origin;
            internal Design design;
            internal Transform stage;
            internal Node root;
            internal int step,
                feature;
            internal Machine vm;
            internal bool Reading => design == null;

            int Add(string label, int parent)
            {
                int id = feature * 4096 + (++step);
                if (Reading)
                {
                    origin.Labels[id] = label;
                    origin.Owners[id] = parent;
                }
                return id;
            }

            static Node Find(Node parent, Op kind, int id) =>
                parent?.Body.FirstOrDefault(n => n.Kind == kind && n.Code == id);

            static object Copy(object obj) =>
                typeof(object)
                    .GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(obj, null);

            Node Section(string label)
            {
                int id = Add(label, -feature - 1);
                if (!Reading)
                    return Find(root, Op.Module, id);
                var n = Node.Make(Op.Module, id);
                root.With(n);
                return n;
            }

            void Number(object obj, FieldInfo field, Node section, string label)
            {
                var value = Convert.ToSingle(field.GetValue(obj));
                if (!(Math.Abs(value) <= 100000))
                    return;
                int id = Add(label, section?.Code ?? 0);
                if (Reading)
                {
                    section.With(new Node(Op.Property, id, 0, Node.N(value)));
                    return;
                }
                var data = Find(section, Op.Property, id);
                if (data == null)
                    return;
                if (
                    obj is Component target
                    && data.A.Walk()
                        .Any(a =>
                            a.Kind == Op.Read
                            || a.Kind == Op.Sensor
                            || a.Kind == Op.Current
                            || a.Kind == Op.Base
                        )
                )
                {
                    var live = target.gameObject.AddComponent<LiveParameter>();
                    live.Target = target;
                    live.Field = field.Name;
                    live.CardId = design.Id;
                    live.Parameter = id;
                }
                ApplyNumber(obj, field, vm.Eval(data.A));
            }

            internal static void ApplyNumber(object obj, FieldInfo field, float v)
            {
                if (
                    field.Name == "numberOfSpawns"
                    || field.Name == "numberOfProjectiles"
                    || field.Name == "bulletsToFire"
                    || field.Name == "bursts"
                )
                    v = Mathf.Clamp(v, 0, 100);
                if (field.Name == "interval")
                    v = Math.Max(.01f, v);
                if (field.FieldType == typeof(int))
                    field.SetValue(obj, Mathf.RoundToInt(v));
                else if (field.FieldType == typeof(bool))
                    field.SetValue(obj, v != 0);
                else
                    field.SetValue(obj, v);
            }

            void Event(Component source, FieldInfo f, UnityEvent ev, Node section)
            {
                int id = Add(Term(f.Name), section?.Code ?? 0);
                var signal = Reading ? Node.Make(Op.Signal, id) : Find(section, Op.Signal, id);
                if (Reading)
                    section.With(signal);
                var calls = new int[ev.GetPersistentEventCount()];
                for (int i = 0; i < calls.Length; i++)
                {
                    string type = ev.GetPersistentTarget(i)?.GetType().Name ?? "효과";
                    calls[i] = Add(Term(type) + " · " + Term(ev.GetPersistentMethodName(i)), id);
                    if (Reading)
                        signal.With(Node.Make(Op.Call, calls[i]));
                }
                if (Reading)
                    return;
                if (signal == null || signal.Body.Count == 0)
                {
                    for (int i = 0; i < calls.Length; i++)
                        ev.SetPersistentListenerState(i, UnityEventCallState.Off);
                    return;
                }
                if (
                    signal.Body.All(n => n.Kind == Op.Call)
                    && signal.Body.Select(n => n.Code).SequenceEqual(calls)
                )
                    return;
                var relay = source.gameObject.AddComponent<EffectRelay>();
                relay.Target = source;
                relay.Field = f.Name;
                relay.Signal = id;
                relay.Calls = calls;
                relay.CardId = design.Id;
            }

            GameObject ObjectGraph(GameObject go, string prefix, int depth = 0)
            {
                if (!go || depth > 4)
                    return go;
                var obj = Reading ? go : Instantiate(go, stage, false);
                foreach (var c in obj.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!c || c.GetType().Assembly != Ty("Gun").Assembly)
                        continue;
                    string type = c.GetType().Name;
                    if (cosmetic.Contains(type))
                        continue;
                    Node section = Section(prefix + Term(type));
                    if (!Reading && section == null)
                        c.enabled = false;
                    var children = new List<FieldInfo>();
                    for (
                        var cls = c.GetType();
                        cls != typeof(MonoBehaviour)
                            && cls != null
                            && cls.Assembly == Ty("Gun").Assembly;
                        cls = cls.BaseType
                    )
                        foreach (
                            var f in cls.GetFields(fields)
                                .OrderBy(a => a.Name, StringComparer.Ordinal)
                        )
                        {
                            if (
                                f.IsInitOnly
                                || f.IsNotSerialized
                                || !f.IsPublic && !f.IsDefined(typeof(SerializeField), true)
                            )
                                continue;
                            if (f.GetValue(c) is UnityEvent ev && ev.GetPersistentEventCount() > 0)
                                Event(c, f, ev, section);
                            else if (
                                Scalar(f)
                                && (type != "Gun" || guns.Contains(f.Name))
                                && !f.Name.StartsWith("sound")
                                && f.Name != "counter"
                                && f.Name != "inRange"
                            )
                                Number(
                                    c,
                                    f,
                                    section,
                                    Term(f.Name) + (f.FieldType == typeof(bool) ? " (0/1)" : "")
                                );
                            else if (
                                f.Name == "objectToSpawn"
                                || f.Name == "abyssalObjects"
                                || f.Name == "addObjectToBullet"
                            )
                                children.Add(f);
                        }
                    foreach (var f in children)
                    {
                        if (f.GetValue(c) is GameObject[] prefabs)
                        {
                            var nested = prefabs
                                .Select(o => ObjectGraph(o, "생성 후 · ", depth + 1))
                                .ToArray();
                            if (!Reading)
                                f.SetValue(c, nested);
                        }
                        else if (f.GetValue(c) is GameObject single && single)
                        {
                            var nested = ObjectGraph(single, "연결 · ", depth + 1);
                            if (!Reading)
                                f.SetValue(c, nested);
                        }
                    }
                }
                return obj;
            }

            public object Build(object data)
            {
                if (feature == 0 || feature == 3)
                {
                    Array values = (Array)data;
                    var result = (Array)values.Clone();
                    for (int i = 0; i < values.Length; i++)
                    {
                        object source = values.GetValue(i);
                        if (source == null)
                            continue;
                        object item = Reading ? source : Copy(source);
                        var mod = Section(
                            (feature == 0 ? "탄환 생성 · " : "전용 투사체 ") + (i + 1)
                        );
                        foreach (
                            var f in item.GetType()
                                .GetFields()
                                .Where(f => Scalar(f) && !f.IsStatic && f.Name != "stacks")
                                .OrderBy(f => f.Name, StringComparer.Ordinal)
                        )
                            Number(item, f, mod, Term(f.Name));
                        foreach (
                            string field in new[] { "effect", "AddToProjectile", "objectToSpawn" }
                        )
                        {
                            var value = Get(item, field);
                            var go = value as GameObject ?? (value as Component)?.gameObject;
                            if (!go)
                                continue;
                            var clone = ObjectGraph(go, field == "effect" ? "충돌 · " : "비행 · ");
                            if (!Reading)
                            {
                                object linked =
                                    value is GameObject
                                        ? (object)clone
                                        : clone.GetComponent(value.GetType());
                                Put(item, field, mod == null ? null : linked);
                            }
                        }
                        result.SetValue(item, i);
                    }
                    return result;
                }
                if (feature == 1)
                {
                    var list = (IList)Activator.CreateInstance(data.GetType());
                    foreach (GameObject obj in (IList)data)
                        list.Add(ObjectGraph(obj, "방어 · "));
                    return list;
                }
                if (data is bool bit)
                {
                    var part = Section(Flow.NativeNames[feature]);
                    int id = Add("활성화 (0/1)", part?.Code ?? 0);
                    if (Reading)
                        part.With(new Node(Op.Property, id, 0, Node.N(1)));
                    else if (
                        part == null
                        || Find(part, Op.Property, id) is Node toggle && vm.Eval(toggle.A) == 0
                    )
                        return !bit;
                    return bit;
                }
                if (feature == 12)
                {
                    var color = (Color)data;
                    var part = Section("탄환 색상");
                    for (int k = 0; k < 4; k++)
                    {
                        int id = Add(
                            new[] { "빨강", "초록", "파랑", "불투명도" }[k],
                            part?.Code ?? 0
                        );
                        if (Reading)
                            part.With(new Node(Op.Property, id, 0, Node.N(color[k])));
                        else if (Find(part, Op.Property, id) is Node n)
                            color[k] = vm.Eval(n.A);
                    }
                    return color;
                }
                return ObjectGraph((GameObject)data, "");
            }
        }

        static void ExpandStock(Component card, Original o)
        {
            foreach (int i in o.Features)
            {
                var recipe = new Recipe
                {
                    origin = o,
                    feature = i,
                    root = Node.Make(Op.Bundle, i),
                };
                recipe.Build(FeatureValue(card, i));
                if (i == 0 && o.Id == "Grow")
                    o.Recipes[i] = Node.Make(Op.Hat, 7);
                else if (
                    i == 2
                    && (
                        o.Id == "Pristine perseverence"
                        || o.Id == "Brawler"
                        || o.Id == "TasteOfBlood"
                    )
                )
                    o.Recipes[i] = Node.Make(Op.Hat);
                else if (recipe.root.Body.Count > 0)
                    o.Recipes[i] = recipe.root;
            }
            o.Upgrade(o.Template.Code);
            if (o.Id == "Bouncy" || o.Id == "Mayhem" || o.Id == "Riccochet" || o.Id == "Trickster")
            {
                Mechanics.Insert(o.Template.Code, 2);
                Mechanics.Insert(o.Template.Code, 3);
            }
        }

        internal static void UpgradeSources(Pack pack, List<Original> library)
        {
            if (pack == null)
                return;
            foreach (
                var d in pack.Edits.Concat(pack.Cards).Where(d => d.Code != null && d.Source != "")
            )
                library.FirstOrDefault(o => o.Id == d.Source)?.Upgrade(d.Code);
        }

        static Dictionary<int, object> CompileStock(Design d, Original origin, Transform stage)
        {
            var result = new Dictionary<int, object>();
            origin.ValidateGraph(d.Code);
            var nodes = d
                .Code.Scripts.Where(r => r.Kind == Op.Hat)
                .SelectMany(h => h.Walk())
                .ToList();
            foreach (var node in nodes.Where(n => Flow.Graph(n.Kind) && n.Kind != Op.Bundle))
                if (!origin.Labels.ContainsKey(node.Code))
                    throw new InvalidDataException("카드 효과가 현재 게임과 다릅니다.");
            foreach (var n in nodes.Where(n => n.Kind == Op.Bundle))
            {
                if (!origin.Recipes.ContainsKey(n.Code) || result.ContainsKey(n.Code))
                    throw new InvalidDataException(
                        "고유 효과 묶음이 중복되었거나 호환되지 않습니다."
                    );
                var recipe = new Recipe
                {
                    origin = origin,
                    design = d,
                    feature = n.Code,
                    root = n,
                    stage = stage,
                    vm = new Machine(d.Code),
                };
                result.Add(n.Code, recipe.Build(FeatureValue(SourceCard(origin.Id), n.Code)));
            }
            return result;
        }

        Dictionary<string, Dictionary<int, object>> built =
            new Dictionary<string, Dictionary<int, object>>();

        static object Configured(Design d, Component source, int i)
        {
            return
                self.built.TryGetValue(d.Id, out var features)
                && features.TryGetValue(i, out var result)
                ? result
                : FeatureValue(source, i);
        }

        static Machine OwnerMachine(Component component, string id)
        {
            var owner = component.GetComponentInParent(Ty("Player"))
                ?? Get(component.GetComponentInParent(Ty("ProjectileHit")), "ownPlayer")
                    as Component
                ?? Get(component.GetComponentInParent(Ty("SpawnedAttack")), "spawner") as Component;
            if (!owner || !self.players.TryGetValue(owner.GetInstanceID(), out var effects))
                return null;
            var flight = component.GetComponentInParent<FlightHost>();
            var m = flight?.Resolve?.Invoke(id)
                ?? effects.Rules.LastOrDefault(rule => rule.CardId == id);
            if (m != null)
                ReadInputs(effects, m);
            return m;
        }

        internal static void BindLive(LiveParameter binding)
        {
            if (!binding.Target || !self)
                return;
            var d = self
                .active.Cards.Concat(self.active.Edits)
                .FirstOrDefault(item => item.Id == binding.CardId);
            var n = d
                ?.Code?.Scripts.Where(h => h.Kind == Op.Hat)
                .SelectMany(h => h.Walk())
                .FirstOrDefault(b => b.Kind == Op.Property && b.Code == binding.Parameter);
            if (n == null)
                return;
            var field = HarmonyLib.AccessTools.Field(binding.Target.GetType(), binding.Field);
            if (field == null)
                return;
            Machine local = null;
            binding.Sync = () =>
            {
                if (!binding.Target || !self)
                    return;
                var runner = OwnerMachine(binding, binding.CardId);
                if (runner == null)
                {
                    if (local == null)
                        local = new Machine(d.Code);
                    runner = local;
                }
                Recipe.ApplyNumber(binding.Target, field, runner.Eval(n.A));
            };
        }

        internal static void Wire(EffectRelay relay)
        {
            var evt = (UnityEvent)Get(relay.Target, relay.Field);
            var group = typeof(UnityEventBase).GetField("m_PersistentCalls", fields).GetValue(evt);
            var originals = (IList)Get(group, "m_Calls");
            var routes = new Dictionary<int, UnityEvent>();
            for (int i = 0; i < relay.Calls.Length; i++)
            {
                var action = new UnityEvent();
                var target = typeof(UnityEventBase)
                    .GetField("m_PersistentCalls", fields)
                    .GetValue(action);
                ((IList)Get(target, "m_Calls")).Add(originals[i]);
                routes.Add(relay.Calls[i], action);
            }
            var replacement = new UnityEvent();
            replacement.AddListener(() =>
            {
                if (!self || !relay)
                    return;
                var d = self
                    .active.Cards.Concat(self.active.Edits)
                    .FirstOrDefault(item => item.Id == relay.CardId);
                var signal = d
                    ?.Code?.Scripts.Where(h => h.Kind == Op.Hat)
                    .SelectMany(h => h.Walk())
                    .FirstOrDefault(n => n.Kind == Op.Signal && n.Code == relay.Signal);
                if (signal == null)
                    return;
                var vm = OwnerMachine(relay, d.Id);
                if (vm == null)
                    vm = relay.Fallback ?? (relay.Fallback = new Machine(d.Code));
                vm.Signal(signal, key =>
                {
                    if (!relay || !routes.TryGetValue(key, out var call))
                        return;
                    foreach (var number in relay.GetComponentsInChildren<LiveParameter>(true))
                        number.Sync?.Invoke();
                    call.Invoke();
                });
            });
            Put(relay.Target, relay.Field, replacement);
        }
    }
}
