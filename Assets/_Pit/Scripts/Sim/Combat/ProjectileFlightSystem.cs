using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Flies every projectile after its target, those launched this tick included. One whose target died, left its location
    /// or was raised by a Rejoin since is destroyed and hurts nobody. The others are handled by launch tick, then the
    /// shooter's PersistentId, then the target's (so the rolls of one tick's arrivals are deterministic). One that is over
    /// its target's body (within its BodyRadius of its center) or has flown its last step lands: it requests the skill's hit
    /// (SkillHits.Request) with the shooter's stats, crit and level from the launch and is destroyed. Any other gets the
    /// velocity toward the target's center; physics moves it. When a step would reach the center, it is capped to end there
    /// and is the last one (Projectile.LastStep). The damage is credited to the shooter only while that is a living unit in
    /// the target's location, as damage over time is (LivingUnits.CreditedSource).
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillImpactSystem))]
    [UpdateBefore(typeof(EffectTickSystem))]
    public partial struct ProjectileFlightSystem : ISystem
    {
        private EntityQuery _projectiles;
        private SkillHits _hits;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _projectiles = SystemAPI.QueryBuilder()
                .WithAll<Projectile, LocalTransform, LocationId>()
                .WithAllRW<PhysicsVelocity>()
                .Build();
            state.RequireForUpdate(_projectiles);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimRandom>();
            _hits = new SkillHits(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies and stats, writes of velocities; the previous tick's jobs must be done.
            state.CompleteDependency();
            _hits.Update(ref state);
            var rules = SystemAPI.GetSingleton<CombatRules>();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var velocities = SystemAPI.GetComponentLookup<PhysicsVelocity>();
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            float deltaTime = SystemAPI.Time.DeltaTime;
            var commands = new EntityCommandBuffer(Allocator.Temp);

            var entities = _projectiles.ToEntityArray(Allocator.Temp);
            var projectiles = _projectiles.ToComponentDataArray<Projectile>(Allocator.Temp);
            // The lost ones first, in any order: they draw nothing, and a target that is gone has no id to sort by.
            var flights = new NativeList<FlightKey>(entities.Length, Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                var projectile = projectiles[i];
                int locationIndex = state.EntityManager.GetSharedComponent<LocationId>(entities[i]).Index;
                int skillIndex = content.Value.FindSkill(projectile.SkillId);
                if (skillIndex < 0 || !living.IsAliveIn(projectile.Target, locationIndex) || HasTargetFallen(projectile, fallen))
                {
                    commands.DestroyEntity(entities[i]);
                    continue;
                }

                flights.Add(new FlightKey
                {
                    LaunchTick = projectile.LaunchTick,
                    SourceId = projectile.SourceId,
                    TargetId = persistentIds[projectile.Target].Value,
                    Index = i,
                    SkillIndex = skillIndex,
                });
            }

            flights.Sort();
            for (int i = 0; i < flights.Length; i++)
            {
                var entity = entities[flights[i].Index];
                var projectile = projectiles[flights[i].Index];
                ref var skill = ref content.Value.Skills[flights[i].SkillIndex];
                var way = transforms[projectile.Target].Position.xy - transforms[entity].Position.xy;
                float distance = math.length(way);
                if (!projectile.LastStep && distance > radii[projectile.Target].Value)
                {
                    float speed = math.min(skill.ProjectileSpeed, distance / deltaTime);
                    velocities[entity] = new PhysicsVelocity { Linear = new float3(way / distance * speed, 0f) };
                    if (distance <= skill.ProjectileSpeed * deltaTime)
                    {
                        projectile.LastStep = true;
                        commands.SetComponent(entity, projectile);
                    }

                    continue;
                }

                var origin = new HitOrigin
                {
                    User = projectile.Source,
                    Credited = living.CreditedSource(projectile.Source, projectile.Target),
                    Level = projectile.Level,
                    Stats = projectile.SourceStats,
                    Crit = projectile.Crit,
                    IsShot = true,
                    // Its last step; one that lands in the tick it left in has flown none and is over the target's body.
                    ShotWay = math.normalizesafe(velocities[entity].Linear.xy, math.normalizesafe(way)),
                };
                _hits.Request(origin, projectile.Target, ref skill, rules, ref random, ref commands);
                commands.DestroyEntity(entity);
            }

            entities.Dispose();
            projectiles.Dispose();
            flights.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Whether the target, alive now, fell after the launch: a Rejoin may raise it before the next step of the flight, so
        /// it is never seen dead. An enemy never falls.
        /// </summary>
        private bool HasTargetFallen(in Projectile projectile, ComponentLookup<Fallen> fallen)
        {
            return fallen.TryGetComponent(projectile.Target, out var fall) && fall.HasFallenSince(projectile.LaunchTick);
        }

        /// <summary>
        /// A flying projectile's place in the order: by launch tick, then the shooter's id, then the target's. The two indexes
        /// say which projectile it is and which skill it carries.
        /// </summary>
        private struct FlightKey : IComparable<FlightKey>
        {
            public uint LaunchTick;
            public ulong SourceId;
            public ulong TargetId;
            public int Index;
            public int SkillIndex;

            public int CompareTo(FlightKey other)
            {
                int order = LaunchTick.CompareTo(other.LaunchTick);
                if (order != 0)
                {
                    return order;
                }

                order = SourceId.CompareTo(other.SourceId);
                return order != 0 ? order : TargetId.CompareTo(other.TargetId);
            }
        }
    }
}
