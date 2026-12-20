using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Kixha
{
    public sealed partial class Plugin
    {
        static Shot Live(Component c)
        {
            var host = c.GetComponent<FlightHost>();
            return host && host.Step != null ? host.Live : null;
        }

        // Leave the engine path untouched unless this shot has a path program.
        static bool CheckPath(Component __instance)
        {
            var shot = Live(__instance);
            return shot == null || shot.Sweep();
        }

        static bool ProjectileImpact(
            Component __instance,
            Vector2 __0,
            Vector2 __1,
            ref Vector2 __2,
            int __3,
            int __4,
            bool __5
        )
        {
            var shot = Live(__instance);
            return shot == null || shot.Impact(__0, __1, ref __2, __3, __4, __5);
        }

        static void AfterBounce(Component __instance, object __0)
        {
            if (Get(__instance, "timeOfBounce") is float time && time == Time.time)
                Live(__instance)?.Bounced(__0);
        }

        internal sealed partial class Shot
        {
            readonly Component reflect;
            static readonly string[] bounceFields = { "reflects", "speedM", "dmgM" };
            readonly float[] fallback = { 0, 1, 1 };
            bool customSweep,
                customHit,
                scanning,
                resolving;
            readonly List<Cursor> cursors = new List<Cursor>();
            int bounces;
            Operation response;
            Vector2 from,
                point,
                normal,
                incoming;
            Collider2D contact;
            Component victim;
            bool blocked,
                known;
            RaycastHit2D chosen;
            float offset;
            Vector2 Position => (Vector2)host.transform.position;
            Vector2 Velocity
            {
                get => (Vector3)Get(move, "velocity");
                set => Put(move, "velocity", (Vector3)value);
            }
            bool Valid =>
                host
                && hit
                && move
                && group.Player
                && !group.Busy
                && self.players.TryGetValue(group.Player.GetInstanceID(), out var owner)
                && owner == group;

            static object Info(RaycastHit2D h) =>
                AccessTools.Method(Ty("HitInfo"), "GetHitInfo").Invoke(null, new object[] { h });

            bool RunSpatial(int code)
            {
                group.Busy = true;
                try
                {
                    foreach (var m in machines)
                    {
                        ReadInputs(group, m);
                        m.Inputs[11] = Convert.ToSingle(Get(move, "distanceTravelled"));
                        m.Inputs[14] = age;
                        m.Fire(code);
                    }
                    return true;
                }
                catch (Exception e)
                {
                    self.Logger.LogWarning(e);
                    host.Step = null;
                    return false;
                }
                finally
                {
                    group.Busy = false;
                }
            }

            void LoadContact(RaycastHit2D h)
            {
                contact = h.collider;
                point = h.point;
                normal = h.normal;
                known = contact;
                victim = contact ? contact.transform.root.GetComponent(Ty("Player")) : null;
                blocked = false;
                var block = victim ? Part(victim, "Block") : null;
                if (block)
                    blocked = (bool)
                        AccessTools.Method(block.GetType(), "IsBlocking").Invoke(block, null);
            }

            public bool Sweep()
            {
                if (!customSweep || !Valid || !ray)
                    return true;
                if (!started)
                    Step(0, false);
                if (!started)
                    return true;
                from = (Vector3)Get(ray, "lastPos");
                incoming = Velocity;
                chosen = default;
                LoadContact(default);
                foreach (var cursor in cursors)
                    cursor.ResetHits();
                scanning = true;
                try
                {
                    if (!RunSpatial(9))
                        return true;
                }
                finally
                {
                    scanning = false;
                }
                try
                {
                    if (chosen.collider)
                    {
                        LoadContact(chosen);
                        var info = Info(chosen);
                        var surface = contact.GetComponent(Ty("ProjectileHitSurface"));
                        bool stop =
                            surface
                            && AccessTools
                                .Method(surface.GetType(), "HitSurface")
                                .Invoke(surface, new object[] { info, host.gameObject })
                                .ToString() == "HasToStop";
                        if (!stop)
                            AccessTools
                                .Method(hit.GetType(), "Hit")
                                .Invoke(hit, new object[] { info, false });
                    }
                    var grid = Get(Ty("GridVisualizer"), "instance") as Component;
                    if (grid && host)
                        AccessTools
                            .Method(grid.GetType(), "BulletCall")
                            .Invoke(grid, new object[] { host.transform.position });
                }
                catch (Exception e)
                {
                    self.Logger.LogWarning(e);
                    customSweep = false;
                }
                finally
                {
                    if (ray && host)
                        Put(ray, "lastPos", host.transform.position);
                }
                return false;
            }

            public bool Impact(
                Vector2 p,
                Vector2 n,
                ref Vector2 vel,
                int view,
                int map,
                bool wasBlocked
            )
            {
                if (!customHit || !Valid)
                    return true;
                if (!started)
                    Step(0, false);
                if (!started)
                    return true;
                try
                {
                    // Resolve the same identity on every peer before running hit scripts.
                    if (view != -1)
                    {
                        var pv =
                            AccessTools
                                .Method(
                                    Ty("Photon.Pun.PhotonNetwork"),
                                    "GetPhotonView",
                                    new[] { typeof(int) }
                                )
                                .Invoke(null, new object[] { view }) as Component;
                        contact = pv ? pv.GetComponentInChildren<Collider2D>() : null;
                        victim = pv ? Part(pv, "Player") : null;
                    }
                    else
                    {
                        victim = null;
                        contact = null;
                        if (map >= 0)
                        {
                            var obj = Get(
                                Get(Get(Ty("MapManager"), "instance"), "currentMap"),
                                "Map"
                            );
                            var go = obj as GameObject ?? (obj as Component)?.gameObject;
                            if (go)
                                contact = go.GetComponentsInChildren<Collider2D>()
                                    .ElementAtOrDefault(map);
                        }
                    }
                    point = p;
                    normal = n;
                    incoming = vel;
                    known = true;
                    blocked = wasBlocked;
                    response = Operation.DefaultHit;
                    offset = 0;
                    Velocity = vel;
                    resolving = true;
                    if (!RunSpatial(8))
                        return true;
                    resolving = false;
                    vel = Velocity;
                    switch (response)
                    {
                        case Operation.Destroy:
                            AccessTools.Method(hit.GetType(), "DestroyMe").Invoke(hit, null);
                            return false;
                        case Operation.Pass:
                            return false;
                        case Operation.Redirect:
                            host.transform.position = (Vector3)(point + normal * offset);
                            if (ray)
                                Put(ray, "lastPos", host.transform.position);
                            Put(hit, "sinceReflect", 0f);
                            Bounced(null);
                            return false;
                        default:
                            return true;
                    }
                }
                catch (Exception e)
                {
                    self.Logger.LogWarning(e);
                    return true;
                }
                finally
                {
                    resolving = false;
                }
            }

            public void Bounced(object info)
            {
                if (!Valid)
                    return;
                if (info != null)
                {
                    normal = (Vector2)Get(info, "normal");
                    point = (Vector2)Get(info, "point");
                    contact = Get(info, "collider") as Collider2D;
                    known = true;
                }
                bounces++;
                RunSpatial(10);
            }

            internal sealed class Cursor
            {
                readonly Shot s;

                Component actor,
                    locked;
                readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
                RaycastHit2D[] obstacles = Array.Empty<RaycastHit2D>();
                RaycastHit2D obstacle,
                    current;
                readonly Effects group;
                Vector3 aim;
                Vector2 Origin => s != null ? s.Position : (Vector2)group.Player.transform.position;

                public Cursor(Shot shot)
                {
                    s = shot;
                    group = s.group;
                }

                public Cursor(Effects owner)
                {
                    group = owner;
                }

                void Fire(float damage)
                {
                    if (
                        s != null
                        || !group.Gun
                        || !group.Player
                        || aim.sqrMagnitude < 1e-6f
                        || !(Get(Get(group.Data, "view"), "IsMine") is bool mine && mine)
                    )
                        return;
                    var gun = group.Gun;
                    var old = Get(gun, "forceShootDir");
                    try
                    {
                        Put(gun, "forceShootDir", aim);
                        AccessTools
                            .Method(
                                gun.GetType(),
                                "Attack",
                                new[]
                                {
                                    typeof(float),
                                    typeof(bool),
                                    typeof(float),
                                    typeof(float),
                                    typeof(bool),
                                }
                            )
                            .Invoke(gun, new object[] { 0f, true, damage, 1f, false });
                    }
                    finally
                    {
                        Put(gun, "forceShootDir", old);
                    }
                }

                static Component Manager => Get(Ty("PlayerManager"), "instance") as Component;
                static IList Players => Get(Manager, "players") as IList;
                object Data => actor ? Get(actor, "data") : null;
                object PV => Get(Data, "playerVel");
                Vector2 Location =>
                    !actor ? Vector2.zero
                    : Get(PV, "position") is Vector2 p ? p
                    : (Vector2)actor.transform.position;
                Vector2 Delta => actor ? Location - Origin : Vector2.zero;
                Vector2 Speed => Get(PV, "velocity") is Vector2 v ? v : Vector2.zero;

                bool Ally(Component p) =>
                    p
                    && (
                        p == group.Player
                        || (
                            Get(p, "teamID") is int a
                            && Get(group.Player, "teamID") is int b
                            && a == b
                        )
                    );

                static int Mask(Component component, string name) =>
                    Get(component, name) is LayerMask l ? l.value : 0;

                public void ResetHits()
                {
                    hits.Clear();
                    current = default;
                }

                void Cast(bool players, float radius)
                {
                    if (!s.scanning || !s.ray)
                        return;
                    var delta = s.Position - s.from;
                    var mask = Mask(s.ray, players ? "playerMask" : "mask");
                    var found =
                        radius <= 0
                            ? Physics2D.RaycastAll(s.from, delta, delta.magnitude, mask)
                            : Physics2D.CircleCastAll(s.from, radius, delta, delta.magnitude, mask);
                    foreach (var h in found)
                        if (h.collider && h.transform.root != s.host.transform.root)
                            hits.Add(h);
                }

                public void Do(Operation op, float value)
                {
                    if (s == null && op >= Operation.Turn && op < Operation.AimX)
                        return;
                    int i = (int)value - 1;
                    switch (op)
                    {
                        case Operation.AimX:
                            aim.x = value;
                            break;
                        case Operation.AimY:
                            aim.y = value;
                            break;
                        case Operation.Fire:
                            Fire(value);
                            break;
                        case Operation.PlayerAt:
                            var players = Players;
                            actor =
                                i >= 0 && players != null && i < players.Count
                                    ? players[i] as Component
                                    : null;
                            break;
                        case Operation.Lock:
                            locked = actor;
                            break;
                        case Operation.Recall:
                            actor = locked;
                            break;
                        case Operation.ClearLock:
                            locked = null;
                            break;
                        case Operation.Sight:
                            var d = Delta;
                            obstacles = actor
                                ? Physics2D.RaycastAll(
                                    Origin,
                                    d,
                                    d.magnitude,
                                    Mask(Manager, "canSeePlayerMask")
                                )
                                : Array.Empty<RaycastHit2D>();
                            obstacle = default;
                            break;
                        case Operation.ObstacleAt:
                            obstacle = i >= 0 && i < obstacles.Length ? obstacles[i] : default;
                            break;
                        case Operation.Turn:
                            s.Velocity = Quaternion.AngleAxis(value, Vector3.forward) * s.Velocity;
                            break;
                        case Operation.ClearHits:
                            hits.Clear();
                            current = default;
                            break;
                        case Operation.CastMap:
                        case Operation.CastPlayers:
                            Cast(op == Operation.CastPlayers, value);
                            break;
                        case Operation.ContactAt:
                            if (!s.scanning)
                                break;
                            current = i >= 0 && i < hits.Count ? hits[i] : default;
                            s.LoadContact(current);
                            break;
                        case Operation.ChooseHit:
                            if (s.scanning && current.collider)
                                s.chosen = current;
                            break;
                        case Operation.CancelHit:
                            if (s.scanning)
                                s.chosen = default;
                            break;
                        case Operation.Offset:
                            if (s.resolving)
                                s.offset += value;
                            else
                                s.host.transform.position += (Vector3)(s.normal * value);
                            break;
                        case Operation.IgnoreRig:
                            if (s.ray && s.contact && s.contact.attachedRigidbody)
                                AccessTools
                                    .Method(s.ray.GetType(), "IgnoreRigFor")
                                    .Invoke(
                                        s.ray,
                                        new object[]
                                        {
                                            s.contact.attachedRigidbody,
                                            Mathf.Max(0, value),
                                        }
                                    );
                            break;
                        case Operation.Pause:
                        case Operation.Resume:
                            ((Behaviour)s.move).enabled = op == Operation.Resume;
                            break;
                        default:
                            if (s.resolving)
                                s.response = op;
                            break;
                    }
                }

                public float Read(Sense k)
                {
                    if (k == Sense.GunSpeed)
                        return Convert.ToSingle(Get(group.Gun, "projectileSpeed") ?? 1f);
                    if (s == null && k >= Sense.Spread)
                        return 0;
                    switch (k)
                    {
                        case Sense.Players:
                            return Players?.Count ?? 0;
                        case Sense.Exists:
                            return actor ? 1 : 0;
                        case Sense.Alive:
                            return actor && !(Get(Data, "dead") is bool dead && dead) ? 1 : 0;
                        case Sense.Self:
                            return actor == group.Player ? 1 : 0;
                        case Sense.Ally:
                            return Ally(actor) ? 1 : 0;
                        case Sense.Id:
                            return Convert.ToSingle(Get(actor, "playerID") ?? -1);
                        case Sense.Team:
                            return Convert.ToSingle(Get(actor, "teamID") ?? -1);
                        case Sense.HP:
                            return Convert.ToSingle(Get(Data, "health"));
                        case Sense.MaxHP:
                            return Convert.ToSingle(Get(Data, "maxHealth"));
                        case Sense.X:
                            return Location.x;
                        case Sense.Y:
                            return Location.y;
                        case Sense.VX:
                            return Speed.x;
                        case Sense.VY:
                            return Speed.y;
                        case Sense.DX:
                            return Delta.x;
                        case Sense.DY:
                            return Delta.y;
                        case Sense.Distance:
                            return Delta.magnitude;
                        case Sense.Angle:
                            return Vector2.Angle(s != null ? s.Velocity : Vector2.right, Delta);
                        case Sense.ObstacleCount:
                            return obstacles.Length;
                        case Sense.ObstacleDistance:
                            return obstacle.distance;
                        case Sense.ObstaclePlayer:
                            return
                                obstacle.transform
                                && obstacle.transform.root.GetComponent(Ty("Player"))
                                ? 1
                                : 0;
                        case Sense.ObstacleAttack:
                            return
                                obstacle.transform
                                && obstacle.transform.root.GetComponent(Ty("SpawnedAttack"))
                                ? 1
                                : 0;
                        case Sense.Locked:
                            return locked ? 1 : 0;
                        case Sense.Spread:
                            return Convert.ToSingle(Get(s.move, "selectedSpread"));
                        case Sense.Power:
                            return ((Vector3)Get(s.move, "localForce")).magnitude;
                        case Sense.Multiplier:
                            return Convert.ToSingle(Get(s.move, "multiplier"));
                        case Sense.Contacts:
                            return hits.Count;
                        case Sense.Valid:
                            return s.known ? 1 : 0;
                        case Sense.Wall:
                            return s.known && !s.victim ? 1 : 0;
                        case Sense.Character:
                            return s.victim ? 1 : 0;
                        case Sense.Owner:
                            return s.victim == group.Player ? 1 : 0;
                        case Sense.Friendly:
                            return Ally(s.victim) ? 1 : 0;
                        case Sense.Blocking:
                            return s.blocked ? 1 : 0;
                        case Sense.PointX:
                            return s.point.x;
                        case Sense.PointY:
                            return s.point.y;
                        case Sense.NX:
                            return s.normal.x;
                        case Sense.NY:
                            return s.normal.y;
                        case Sense.Depth:
                            return s.scanning
                                ? current.distance
                                : Vector2.Distance(s.from, s.point);
                        case Sense.Ignore:
                            return
                                s.contact
                                && s.contact.attachedRigidbody
                                && s.contact.attachedRigidbody
                                    == Get(s.ray, "ignoredRig") as Rigidbody2D
                                ? 1
                                : 0;
                        case Sense.Grace:
                            return Time.time - Convert.ToSingle(Get(s.ray, "timeAtSpawn"));
                        case Sense.Layer:
                            return s.contact ? s.contact.gameObject.layer : -1;
                        case Sense.Trigger:
                            return s.contact && s.contact.isTrigger ? 1 : 0;
                        case Sense.Rigid:
                            return s.contact && s.contact.attachedRigidbody ? 1 : 0;
                        case Sense.Chosen:
                            return s.chosen.collider ? 1 : 0;
                        case Sense.Bounces:
                            return s.bounces;
                        case Sense.StartX:
                            return s.from.x;
                        case Sense.StartY:
                            return s.from.y;
                        case Sense.Length:
                            return Vector2.Distance(s.Position, s.from);
                        case Sense.IncomingX:
                            return s.incoming.x;
                        case Sense.IncomingY:
                            return s.incoming.y;
                        case Sense.Surface:
                            return s.contact && s.contact.GetComponent(Ty("ProjectileHitSurface"))
                                ? 1
                                : 0;
                        default:
                            return 0;
                    }
                }
            }
        }
    }
}
