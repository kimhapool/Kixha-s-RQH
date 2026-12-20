using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Kixha
{
    [DefaultExecutionOrder(10000)]
    public sealed class FlightHost : MonoBehaviour
    {
        internal Action<float, bool> Step;
        internal Func<string, Machine> Resolve;

        void Start() => Step?.Invoke(0, false);

        void LateUpdate() => Step?.Invoke(Plugin.FrameTime(), false);

        void OnDestroy()
        {
            Step = null;
            Resolve = null;
        }
    }

    public sealed partial class Plugin
    {
        internal static float FrameTime() => Convert.ToSingle(Get(Ty("TimeHandler"), "deltaTime"));

        static void ProjectileCreated(Component __instance, GameObject __0)
        {
            if (
                !__0
                || !self.targets.TryGetValue(__instance.GetInstanceID(), out var group)
                || !group.Rules.Any(m => m.HasShots)
            )
                return;
            var host = __0.GetComponent<FlightHost>() ?? __0.AddComponent<FlightHost>();
            var bullet = new Shot(group, host);
            host.Step = bullet.Step;
            host.Resolve = bullet.Resolve;
        }

        static void ProjectileImpact(Component __instance)
        {
            var host = __instance.GetComponent<FlightHost>();
            if (host)
                host.Step?.Invoke(0, true);
        }

        sealed class Shot
        {
            readonly Effects group;
            readonly FlightHost host;
            readonly Component move,
                hit,
                ray,
                trail;
            readonly List<Machine> sources = new List<Machine>();
            readonly List<Machine> machines = new List<Machine>();
            static readonly string[] fields =
            {
                "",
                "damage",
                "shake",
                "",
                "gravity",
                "drag",
                "force",
                "movementSlow",
                "simulationSpeed",
                "percentageDamage",
                "dealDamageMultiplierr",
                "size",
                "widthMultiplier",
            };
            readonly Vector3 startScale;
            float scale = 1,
                radius,
                width,
                age,
                lastDistance;
            Vector3 direction;
            bool started;

            public Shot(Effects group, FlightHost host)
            {
                this.group = group;
                this.host = host;
                startScale = host.transform.localScale;
                move = Part(host, "MoveTransform");
                hit = Part(host, "ProjectileHit");
                ray = Part(host, "RayCastTrail");
                trail = host.GetComponentInChildren(Ty("UnityEngine.TrailRenderer"), true);
                foreach (var parent in group.Rules.Where(m => m.HasShots))
                {
                    var vm = new Machine(parent.Program, parent) { CardId = parent.CardId };
                    vm.ReadValue = id =>
                        id < Flow.Bullet ? parent.ReadStat(id) : Read(id - Flow.Bullet);
                    vm.WriteValue = (id, v) =>
                    {
                        if (id < Flow.Bullet)
                            AccessStat(group, id, v);
                        else
                            Write(id - Flow.Bullet, v);
                    };
                    vm.Act = (id, v) => ApplyAction(group, vm, id, v);
                    vm.RefreshTrail = () =>
                    {
                        foreach (
                            var t in host.GetComponentsInChildren(Ty("ScaleTrailFromDamage"), true)
                        )
                            AccessTools.Method(t.GetType(), "Rescale").Invoke(t, null);
                    };
                    sources.Add(parent);
                    machines.Add(vm);
                }
            }

            Component Target(int i) =>
                i == 4 || i == 5 || i == 8 ? move
                : i == 11 ? ray
                : i == 12 ? trail
                : hit;

            public Machine Resolve(string id) => machines.LastOrDefault(m => m.CardId == id);

            float Read(int i)
            {
                if (i == 0)
                    return scale;
                if (i == 3 && move)
                {
                    var velocity = (Vector3)Get(move, "velocity");
                    return velocity.magnitude * (Vector3.Dot(direction, velocity) < 0 ? -1 : 1);
                }
                return Convert.ToSingle(Get(Target(i), fields[i]) ?? 0);
            }

            void Write(int i, float v)
            {
                if (i == 0)
                {
                    scale = v;
                    host.transform.localScale = startScale * v;
                    if (ray)
                        Put(ray, "size", Math.Max(0, radius * Math.Abs(v)));
                    if (trail)
                        Put(trail, "widthMultiplier", width * Math.Abs(v));
                }
                else if (i == 3 && move)
                {
                    var vel = (Vector3)Get(move, "velocity");
                    if (vel.sqrMagnitude > .0001f)
                        direction = vel.normalized * (Vector3.Dot(direction, vel) < 0 ? -1 : 1);
                    Put(move, "velocity", direction * v);
                }
                else if (Target(i))
                    Put(Target(i), fields[i], i == 11 || i == 12 ? Math.Abs(v) : v);
            }

            public void Step(float dt, bool impact)
            {
                if (
                    !host
                    || !hit
                    || !move
                    || !group.Player
                    || !self.players.TryGetValue(group.Player.GetInstanceID(), out var current)
                    || current != group
                )
                {
                    if (host)
                        host.Step = null;
                    return;
                }
                if (group.Busy)
                    return;
                if (started && dt <= 0 && !impact)
                    return;
                group.Busy = true;
                try
                {
                    if (!started)
                    {
                        radius = Read(11);
                        width = Read(12);
                        direction = ((Vector3)Get(move, "velocity")).normalized;
                        if (direction.sqrMagnitude == 0)
                            direction = host.transform.forward;
                        foreach (var vm in machines)
                        {
                            ReadInputs(group, vm);
                            for (int i = 0; i < Flow.BulletNames.Length; i++)
                                vm.ReadStat(Flow.Bullet + i, true);
                            vm.ApplyDefaults(sources[machines.IndexOf(vm)]);
                            vm.Fire(5);
                            vm.Fire(6);
                        }
                        started = true;
                    }
                    if (impact)
                    {
                        foreach (var vm in machines)
                            vm.Fire(8);
                        return;
                    }
                    if (dt <= 0)
                        return;
                    float distance = Convert.ToSingle(Get(move, "distanceTravelled"));
                    age += dt;
                    foreach (var vm in machines)
                    {
                        ReadInputs(group, vm);
                        vm.Inputs[11] = distance;
                        vm.Inputs[12] = distance - lastDistance;
                        vm.Inputs[13] = dt;
                        vm.Inputs[14] = age;
                        vm.Tick(dt);
                        vm.Fire(7);
                    }
                    lastDistance = distance;
                }
                catch (Exception ex)
                {
                    host.Step = null;
                    self.Logger.LogWarning(ex);
                }
                finally
                {
                    group.Busy = false;
                }
            }
        }
    }
}
