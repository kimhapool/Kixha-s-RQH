using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kixha
{
    internal sealed partial class Studio
    {
        RangeTest range;
        bool spatialPreview,
            showRange;
        Vector2 aim = new Vector2(22, 9);
        bool cover;

        void AttachAimPreview()
        {
            bool found = false,
                locked = false;
            Vector2 origin = new Vector2(2, 5),
                direction = Vector2.zero;
            sim.Measure = k =>
            {
                Vector2 delta = aim - origin;
                switch (k)
                {
                    case Sense.Players:
                    case Sense.GunSpeed:
                        return 1;
                    case Sense.Exists:
                    case Sense.Alive:
                        return found ? 1 : 0;
                    case Sense.Locked:
                        return locked ? 1 : 0;
                    case Sense.HP:
                    case Sense.MaxHP:
                        return 100;
                    case Sense.X:
                        return aim.x;
                    case Sense.Y:
                        return aim.y;
                    case Sense.DX:
                        return delta.x;
                    case Sense.DY:
                        return delta.y;
                    case Sense.Distance:
                        return delta.magnitude;
                    case Sense.Angle:
                        return Vector2.Angle(Vector2.right, delta);
                    case Sense.ObstacleCount:
                        return
                            cover
                            && aim.x > 13.45f
                            && Mathf.Lerp(5, aim.y, 11.45f / delta.x) >= 3.6f
                            ? 1
                            : 0;
                    default:
                        return 0;
                }
            };
            sim.Space = (op, v) =>
            {
                switch (op)
                {
                    case Operation.PlayerAt:
                        found = (int)v == 1;
                        break;
                    case Operation.Lock:
                        locked = found;
                        break;
                    case Operation.Recall:
                        found = locked;
                        break;
                    case Operation.ClearLock:
                        locked = false;
                        break;
                    case Operation.AimX:
                        direction.x = v;
                        break;
                    case Operation.AimY:
                        direction.y = v;
                        break;
                    case Operation.Fire:
                        if (direction.sqrMagnitude < 1e-6f)
                            return;
                        TestShot();
                        var vel = direction.normalized * previewShot.ReadStat(103);
                        previewShot.Change(Op.Set, 113, vel.x);
                        previewShot.Change(Op.Set, 114, vel.y);
                        previewShot.Change(Op.Scale, 101, v);
                        Trace("조준 발사   × " + Stat.F(v));
                        break;
                }
            };
        }

        void DrawRange()
        {
            if (B(R(1203, 219, 70, 28), cover ? "벽 켬" : "벽 끔", cover ? orange : soft, 13))
                cover = !cover;
            var field = R(1204, 251, 274, 106);
            if (Hot(field) && Event.current.type == EventType.MouseDown)
            {
                var p = Event.current.mousePosition;
                aim = new Vector2((p.x - field.x) / 10, (field.yMax - p.y) / 10);
                Event.current.Use();
            }
            if (range != null)
            {
                range.Aim = aim;
                range.Cover = cover;
            }
            T(
                R(1279, 218, 199, 30),
                range == null ? "표적 위치 선택"
                    : range.Ended ? "비행 종료"
                    : range.Locked ? "표적 포착"
                    : "표적 탐색",
                14,
                range != null && range.Locked ? mint : muted,
                true,
                End
            );
            Stroke(field, line, bg, 8);
            Vector2 ScreenPoint(Vector2 v) =>
                new Vector2(
                    field.x + Mathf.Clamp(v.x * 10, 5, 269),
                    field.yMax - Mathf.Clamp(v.y * 10, 5, 101)
                );
            for (int i = 1; i < 9; i++)
            for (int j = 1; j < 4; j++)
                Circle(field.x + 30 * i, field.y + j * 26, 1, line);
            if (cover)
                Round(R(field.x + 131, field.y + 1, 7, 69), orange, 3);
            if (range != null)
            {
                var path = range.Path;
                for (int i = 1; i < path.Count; i++)
                {
                    var a = ScreenPoint(path[i - 1]);
                    var b = ScreenPoint(path[i]);
                    Line(a.x, a.y, b.x, b.y, 2, Fade(mint, .7f));
                }
                var shot = ScreenPoint(range.Pos);
                Circle(shot.x, shot.y, 4, white);
            }
            var dest = ScreenPoint(aim);
            Circle(dest.x, dest.y, 7, paint[9]);
            Circle(dest.x, dest.y, 5, bg);
            Circle(dest.x, dest.y, 2, paint[9]);
        }

        // Deterministic tabletop scene: a movable target, optional cover and four walls.
        // The preview and gameplay run the exact same block machine.
        sealed class RangeTest
        {
            public Vector2 Aim;
            public bool Cover,
                Ended,
                Locked;
            public readonly List<Vector2> Path = new List<Vector2>();
            readonly Machine m;
            readonly Action<string> log;
            readonly bool scripted;
            Vector2 start,
                normal,
                point,
                incoming;
            bool selected,
                candidate,
                valid,
                hitPlayer,
                found,
                paused;
            int bounces,
                contacts,
                obstacles;
            float offset;
            Operation result;
            public Vector2 Pos => new Vector2(m.ReadStat(115), m.ReadStat(116));
            Vector2 Speed => new Vector2(m.ReadStat(113), m.ReadStat(114));

            public RangeTest(Machine vm, Design card, Action<string> log)
            {
                m = vm;
                this.log = log;
                var values = card.Values();
                float Attr(string k, float fallback)
                {
                    int id = Array.FindIndex(Stat.All, st => st.Key == k);
                    return values.TryGetValue(id, out var value) ? value : fallback;
                }
                scripted = vm.Program.Scripts.Any(n =>
                    n.Kind == Op.Hat && n.Code == 9 && n.Body.Count > 0
                );
                m.Values[113] = 20 * Attr("projectileSpeed", 1);
                m.Values[114] = 0;
                m.Values[103] = m.Values[113];
                m.Values[104] = 0;
                m.Values[115] = 2;
                m.Values[116] = 5;
                m.Values[111] = .35f;
                m.Values[117] = Attr("reflects", 0);
                m.Values[118] = Attr("speedMOnBounce", 1);
                m.Values[119] = Attr("dmgMOnBounce", 1);
                Path.Add(Pos);
                m.Measure = Read;
                m.Space = Do;
            }

            public void Write(int id, float value)
            {
                if (id == 103)
                {
                    var v = (Speed.sqrMagnitude == 0 ? Vector2.right : Speed.normalized) * value;
                    m.Values[113] = v.x;
                    m.Values[114] = v.y;
                }
                if (id == 113 || id == 114)
                    m.Values[103] = Speed.magnitude;
            }

            void Do(Operation op, float value)
            {
                switch (op)
                {
                    case Operation.PlayerAt:
                        candidate = (int)value == 1;
                        break;
                    case Operation.Lock:
                        Locked = candidate;
                        break;
                    case Operation.ClearLock:
                        Locked = false;
                        break;
                    case Operation.Recall:
                        candidate = Locked;
                        break;
                    case Operation.Sight:
                        float t = (13.45f - Pos.x) / (Aim.x - Pos.x);
                        obstacles =
                            Cover && t >= 0 && t <= 1 && Mathf.Lerp(Pos.y, Aim.y, t) >= 3.6f
                                ? 1
                                : 0;
                        break;
                    case Operation.Turn:
                        Vector2 rotated = Quaternion.AngleAxis(value, Vector3.forward) * Speed;
                        m.Values[113] = rotated.x;
                        m.Values[114] = rotated.y;
                        break;
                    case Operation.ClearHits:
                        contacts = 0;
                        valid = false;
                        break;
                    case Operation.CastPlayers:
                    case Operation.CastMap:
                        if (found && hitPlayer == (op == Operation.CastPlayers))
                            contacts = 1;
                        break;
                    case Operation.ContactAt:
                        valid = contacts == 1 && (int)value == 1;
                        break;
                    case Operation.ChooseHit:
                        selected = valid;
                        break;
                    case Operation.CancelHit:
                        selected = false;
                        break;
                    case Operation.Offset:
                        offset += value;
                        break;
                    case Operation.Pause:
                        paused = true;
                        break;
                    case Operation.Resume:
                        paused = false;
                        break;
                    case Operation.Pass:
                    case Operation.DefaultHit:
                    case Operation.Redirect:
                    case Operation.Destroy:
                        result = op;
                        break;
                }
            }

            float Read(Sense k)
            {
                Vector2 d = Aim - Pos;
                switch (k)
                {
                    case Sense.Players:
                    case Sense.Multiplier:
                    case Sense.GunSpeed:
                        return 1;
                    case Sense.Exists:
                    case Sense.Alive:
                        return candidate ? 1 : 0;
                    case Sense.Locked:
                        return Locked ? 1 : 0;
                    case Sense.HP:
                    case Sense.MaxHP:
                        return 100;
                    case Sense.X:
                        return Aim.x;
                    case Sense.Y:
                        return Aim.y;
                    case Sense.DX:
                        return d.x;
                    case Sense.DY:
                        return d.y;
                    case Sense.Distance:
                        return d.magnitude;
                    case Sense.Angle:
                        return Vector2.Angle(Speed, d);
                    case Sense.Power:
                        return 20;
                    case Sense.ObstacleCount:
                        return obstacles;
                    case Sense.Contacts:
                        return contacts;
                    case Sense.Valid:
                        return valid ? 1 : 0;
                    case Sense.Wall:
                        return valid && !hitPlayer ? 1 : 0;
                    case Sense.Character:
                        return valid && hitPlayer ? 1 : 0;
                    case Sense.PointX:
                        return point.x;
                    case Sense.PointY:
                        return point.y;
                    case Sense.NX:
                        return normal.x;
                    case Sense.NY:
                        return normal.y;
                    case Sense.Depth:
                        return Vector2.Distance(start, point);
                    case Sense.Grace:
                        return m.Inputs[14];
                    case Sense.Chosen:
                        return selected ? 1 : 0;
                    case Sense.Bounces:
                        return bounces;
                    case Sense.StartX:
                        return start.x;
                    case Sense.StartY:
                        return start.y;
                    case Sense.Length:
                        return Vector2.Distance(Pos, start);
                    case Sense.IncomingX:
                        return incoming.x;
                    case Sense.IncomingY:
                        return incoming.y;
                    default:
                        return 0;
                }
            }

            void Place(Vector2 p)
            {
                m.Values[115] = p.x;
                m.Values[116] = p.y;
            }

            public void Wall()
            {
                point = Pos;
                normal = Speed.x >= 0 ? Vector2.left : Vector2.right;
                hitPlayer = false;
                Impact();
            }

            void Impact()
            {
                valid = true;
                offset = 0;
                incoming = Speed;
                result = Operation.DefaultHit;
                m.Fire(8);
                if (result == Operation.Pass)
                    return;
                if (result == Operation.DefaultHit && !hitPlayer && m.ReadStat(117) > 0)
                {
                    var vel = Vector2.Reflect(Speed, normal) * m.ReadStat(118);
                    m.Values[113] = vel.x;
                    m.Values[114] = vel.y;
                    m.Values[103] = vel.magnitude;
                    m.Values[117]--;
                    m.Values[101] *= m.ReadStat(119);
                    offset = .1f;
                    result = Operation.Redirect;
                }
                if (result == Operation.Redirect)
                {
                    Place(point + normal * offset);
                    log("도탄   " + (++bounces) + "회");
                    m.Fire(10);
                }
                else
                {
                    Ended = true;
                    log(hitPlayer ? "표적 명중" : "탄환 소멸");
                }
            }

            public bool Move(float dt)
            {
                if (Ended)
                    return false;
                if (paused)
                {
                    m.Tick(dt);
                    return false;
                }
                start = Pos;
                incoming = Speed;
                var delta = Speed * dt;
                var next = start + delta;
                float nearest = 2;
                hitPlayer = false;
                void Test(float t, Vector2 n, bool player = false)
                {
                    if (!(t >= 0 && t <= 1 && t < nearest))
                        return;
                    nearest = t;
                    point = start + delta * t;
                    normal = n;
                    hitPlayer = player;
                }
                if (delta.x != 0)
                {
                    Test(
                        ((delta.x > 0 ? 27 : 0) - start.x) / delta.x,
                        delta.x > 0 ? Vector2.left : Vector2.right
                    );
                    float t = (13.45f - start.x) / delta.x;
                    if (Cover && start.y + t * delta.y > 3.6f)
                        Test(t, delta.x > 0 ? Vector2.left : Vector2.right);
                }
                if (delta.y != 0)
                    Test(
                        ((delta.y > 0 ? 10.6f : 0) - start.y) / delta.y,
                        delta.y > 0 ? Vector2.down : Vector2.up
                    );
                float q = Mathf.Clamp01(
                    Vector2.Dot(Aim - start, delta) / Math.Max(1e-7f, delta.sqrMagnitude)
                );
                var diff = start + delta * q - Aim;
                if (diff.magnitude < .55f + Math.Abs(m.ReadStat(111)))
                    Test(q, diff.normalized, true);
                Place(next);
                found = nearest <= 1;
                selected = valid = false;
                contacts = 0;
                if (scripted)
                    m.Fire(9);
                if (found && (!scripted || selected))
                    Impact();
                if (Path.Count > 240)
                    Path.RemoveAt(0);
                Path.Add(Pos);
                if (Pos.x < -2 || Pos.x > 30 || Pos.y < -2 || Pos.y > 13)
                    Ended = true;
                return !Ended;
            }
        }
    }
}
