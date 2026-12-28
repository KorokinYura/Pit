using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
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
    /// Flies every projectile after its target, those launched this tick included. A target that died, left the location or
    /// was raised by a Rejoin since is lost for good: a basic attack's projectile is destroyed and hurts nobody, a skill's flies on
    /// to where the flight last saw the target (Projectile.TargetPlace) and ends there, hurting nobody unless it has an area. All
    /// in flight are handled by launch
    /// tick, then the shooter's PersistentId, the target's and the skill's id (so the rolls of one tick's arrivals are deterministic). One
    /// that is over its target's body (within its BodyRadius of its center) or has flown its last step lands: it requests the
    /// skill's hit (SkillHits.Request) with the shooter's stats, crit and level from the launch and is destroyed. One with an
    /// area bursts: it hits the target and the enemies of the shooter's side around its center, or those around a lost
    /// target's place (SkillHits.CollectArea), each with rolls of its own, and raises one AreaHitEvent, also with nobody
    /// there. Any other gets the velocity toward the target's center or place; physics moves it. When a step would reach that
    /// point, it is capped to end there and is the last one (Projectile.LastStep). The damage is credited to the shooter only
    /// while that is a living unit in the location of the unit it hits, as damage over time is (LivingUnits.CreditedSource).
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
                .WithAll<LocalTransform, LocationId>()
                .WithAllRW<Projectile, PhysicsVelocity>()
                .Build();
            state.RequireForUpdate(_projectiles);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<MovementRules>();
            _hits = new SkillHits(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies, stats and the previous tick's physics world, writes of the projectiles; the previous
            // tick's jobs must be done.
            state.CompleteDependency();
            _hits.Update(ref state);
            var rules = SystemAPI.GetSingleton<CombatRules>();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var projectiles = SystemAPI.GetComponentLookup<Projectile>();
            var velocities = SystemAPI.GetComponentLookup<PhysicsVelocity>();
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), dead, state.EntityManager);
            var sensor = new UnitSensor(
                SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld,
                SystemAPI.GetSingleton<MovementRules>().SensorMargin,
                SystemAPI.GetComponentLookup<PersistentId>(true),
                dead,
                radii,
                transforms);
            float deltaTime = SystemAPI.Time.DeltaTime;
            var commands = new EntityCommandBuffer(Allocator.Temp);

            var entities = _projectiles.ToEntityArray(Allocator.Temp);
            var targets = new NativeList<Entity>(8, Allocator.Temp);
            // First, in any order, a look at every target; a projectile that ends without a hit goes at once, since it draws nothing.
            var flights = new NativeList<FlightKey>(entities.Length, Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                ref var projectile = ref projectiles.GetRefRW(entities[i]).ValueRW;
                int locationIndex = state.EntityManager.GetSharedComponent<LocationId>(entities[i]).Index;
                int skillIndex = content.Value.FindSkill(projectile.SkillId);
                if (living.IsStillAliveInLocationOf(projectile.Target, entities[i], projectile.LaunchTick, fallen))
                {
                    projectile.TargetPlace = transforms[projectile.Target].Position.xy;
                }
                else
                {
                    projectile.Target = Entity.Null;
                }

                if (skillIndex < 0 || (projectile.Target == Entity.Null && content.Value.Skills[skillIndex].IsBasicAttack))
                {
                    commands.DestroyEntity(entities[i]);
                    continue;
                }

                flights.Add(new FlightKey
                {
                    LaunchTick = projectile.LaunchTick,
                    SourceId = projectile.SourceId,
                    TargetId = projectile.TargetId,
                    SkillId = projectile.SkillId.Value,
                    Index = i,
                    LocationIndex = locationIndex,
                    SkillIndex = skillIndex,
                });
            }

            flights.Sort();
            for (int i = 0; i < flights.Length; i++)
            {
                var entity = entities[flights[i].Index];
                ref var projectile = ref projectiles.GetRefRW(entity).ValueRW;
                ref var skill = ref content.Value.Skills[flights[i].SkillIndex];
                var way = projectile.TargetPlace - transforms[entity].Position.xy;
                float distance = math.length(way);
                float bodyRadius = projectile.Target == Entity.Null ? 0f : radii[projectile.Target].Value;
                if (!projectile.LastStep && distance > bodyRadius)
                {
                    float speed = math.min(skill.ProjectileSpeed, distance / deltaTime);
                    velocities[entity] = new PhysicsVelocity { Linear = new float3(way / distance * speed, 0f) };
                    projectile.LastStep = distance <= skill.ProjectileSpeed * deltaTime;
                    continue;
                }

                // Its last step; one that lands in the tick it left in has flown none and is over the target's body.
                var flightWay = math.normalizesafe(velocities[entity].Linear.xy, math.normalizesafe(way));
                CollectTargets(projectile, flights[i].LocationIndex, skill.MaxTargets, sensor, ref targets, ref commands);
                Land(projectile, flightWay, targets, ref skill, ref content.Value, rules, living, transforms, ref random, ref commands);
                commands.DestroyEntity(entity);
            }

            entities.Dispose();
            targets.Dispose();
            flights.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Whom a projectile that landed hits: its target alone, nobody once that is lost, or whoever its burst reaches, whose
        /// event it raises. Clears <paramref name="targets"/> first.
        /// </summary>
        private void CollectTargets(in Projectile projectile, int locationIndex, int maxTargets, UnitSensor sensor, ref NativeList<Entity> targets, ref EntityCommandBuffer commands)
        {
            if (projectile.AreaRadius <= 0f)
            {
                targets.Clear();
                if (projectile.Target != Entity.Null)
                {
                    targets.Add(projectile.Target);
                }

                return;
            }

            _hits.CollectArea(projectile.TargetPlace, projectile.SourceTeam, projectile.AreaRadius, maxTargets, projectile.Target, sensor, ref targets);
            var burst = new AreaHitEvent { Source = projectile.Source, SkillId = projectile.SkillId, LocationIndex = locationIndex, Position = projectile.TargetPlace, IsShot = true };
            _hits.RaiseArea(burst, ref commands);
        }

        /// <summary>
        /// Requests the hit of a projectile that landed for each of its targets, in their order: its own is driven the way the
        /// projectile flew, whoever a burst hits beside it away from the burst's middle.
        /// </summary>
        private void Land(in Projectile projectile, float2 flightWay, in NativeList<Entity> targets, ref SkillBlob skill, ref ContentBlob content, in CombatRules rules, LivingUnits living, ComponentLookup<LocalTransform> transforms, ref SimRandom random, ref EntityCommandBuffer commands)
        {
            var origin = new HitOrigin { User = projectile.Source, Level = projectile.Level, EffectUpgradeId = projectile.EffectUpgradeId, Stats = projectile.SourceStats, Crit = projectile.Crit, AttackShare = projectile.AttackShare, IsShot = true };
            for (int i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                origin.Credited = living.CreditedSource(projectile.Source, target);
                origin.ShotWay = target == projectile.Target ? flightWay : math.normalizesafe(transforms[target].Position.xy - projectile.TargetPlace, flightWay);
                _hits.Request(origin, target, ref skill, ref content, rules, ref random, ref commands);
            }
        }

        /// <summary>
        /// A flying projectile's place in the order: by launch tick, then the shooter's id, the target's and the skill's. The indexes
        /// say which projectile it is, which skill it carries and which location it flies in.
        /// </summary>
        private struct FlightKey : IComparable<FlightKey>
        {
            public uint LaunchTick;
            public ulong SourceId;
            public ulong TargetId;
            public int SkillId;
            public int Index;
            public int LocationIndex;
            public int SkillIndex;

            public int CompareTo(FlightKey other)
            {
                int order = LaunchTick.CompareTo(other.LaunchTick);
                if (order != 0)
                {
                    return order;
                }

                order = SourceId.CompareTo(other.SourceId);
                if (order != 0)
                {
                    return order;
                }

                order = TargetId.CompareTo(other.TargetId);
                return order != 0 ? order : SkillId.CompareTo(other.SkillId);
            }
        }
    }
}
