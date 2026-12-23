using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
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
    /// Lands every due swing (enabled Swing with ImpactTick at or before this tick) of a living unit, by PersistentId:
    /// collects the skill's targets again with the same rules SkillExecutionSystem checked at the start (alive in the user's
    /// location, on the side the skill wants, in range, a shot's clear line not asked for again; a Group skill reaches the
    /// members alive in the location) and requests damage, heals, mana restores and effects for each, then disables the
    /// Swing. A target that died, left or walked out of range meanwhile takes nothing; the cooldown stays spent. Damage,
    /// crits and heals use the user's stats now, at the impact, a mana restore its target's maximum; a crit is rolled per
    /// damaged target with the user's crit stats for the attack (the basic attack pair for a basic attack, else the pair
    /// of the skill's Kind). The level's values are the swing's (Swing.Level, fixed at its start), so a raise mid-swing
    /// changes nothing until the next swing. A swing of a dead or removed unit never lands: Dead units are skipped and Swing
    /// leaves with the unit.
    /// An area hit (EnemiesAround, EnemiesInCone along Swing.Direction, or an AreaRadius around the target) lands on each of
    /// its enemies with rolls of its own, in the order SkillHits gives them, and raises one AreaHitEvent; one that starts at
    /// the user also when nobody is left there.
    /// A shot (a skill with a ProjectileSpeed) requests nothing here: for each target a Projectile leaves from the user's
    /// position with its stats, crit and side of now and the skill's AreaRadius, and ProjectileFlightSystem lands the hit, or
    /// the burst, when it arrives.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillExecutionSystem))]
    [UpdateBefore(typeof(EffectTickSystem))]
    public partial struct SkillImpactSystem : ISystem
    {
        private EntityQuery _swingers;
        private ComponentLookup<PersistentId> _persistentIds;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<Team> _teams;
        private ComponentLookup<Swing> _swings;
        private EntityArchetype _projectileArchetype;
        private SkillHits _hits;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _swingers = SystemAPI.QueryBuilder()
                .WithAll<PersistentId, Team, LocalTransform, BodyRadius, FinalStats, LocationId>()
                .WithAllRW<Swing>()
                .WithDisabled<Dead>()
                .Build();
            state.RequireForUpdate(_swingers);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<MovementRules>();

            _persistentIds = state.GetComponentLookup<PersistentId>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _teams = state.GetComponentLookup<Team>(true);
            _swings = state.GetComponentLookup<Swing>();
            // No collider and no mass: physics moves the body by its velocity and nothing touches it.
            Span<ComponentType> projectile = stackalloc ComponentType[]
            {
                ComponentType.ReadWrite<Projectile>(),
                ComponentType.ReadWrite<LocalTransform>(),
                ComponentType.ReadWrite<PhysicsVelocity>(),
                ComponentType.ReadWrite<PhysicsWorldIndex>(),
                ComponentType.ReadWrite<LocationId>(),
            };
            _projectileArchetype = state.EntityManager.CreateArchetype(projectile);
            _hits = new SkillHits(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of stats, bodies and the previous tick's physics world; the previous tick's stat recalculation
            // job must be done.
            state.CompleteDependency();
            _persistentIds.Update(ref state);
            _finalStats.Update(ref state);
            _transforms.Update(ref state);
            _teams.Update(ref state);
            _swings.Update(ref state);
            _hits.Update(ref state);

            var rules = SystemAPI.GetSingleton<CombatRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var sensor = new UnitSensor(
                SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld,
                SystemAPI.GetSingleton<MovementRules>().SensorMargin,
                _persistentIds,
                SystemAPI.GetComponentLookup<Dead>(true),
                SystemAPI.GetComponentLookup<BodyRadius>(true),
                _transforms);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var targets = new NativeList<Entity>(8, Allocator.Temp);

            // Only the due swings are sorted: most swinging units are still before their impact.
            var swingers = _swingers.ToEntityArray(Allocator.Temp);
            var due = new NativeList<Entity>(swingers.Length, Allocator.Temp);
            for (int i = 0; i < swingers.Length; i++)
            {
                if (_swings[swingers[i]].ImpactTick <= tick)
                {
                    due.Add(swingers[i]);
                }
            }

            due.Sort(new PersistentIdComparer(_persistentIds));
            for (int i = 0; i < due.Length; i++)
            {
                var user = due[i];
                Land(user, _swings[user], tick, content, rules, sensor, ref random, ref targets, ref commands);
                _swings.SetComponentEnabled(user, false);
            }

            swingers.Dispose();
            due.Dispose();
            targets.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void Land(Entity user, in Swing swing, uint tick, BlobAssetReference<ContentBlob> content, in CombatRules rules, UnitSensor sensor, ref SimRandom random, ref NativeList<Entity> targets, ref EntityCommandBuffer commands)
        {
            int skillIndex = content.Value.FindSkill(swing.SkillId);
            if (skillIndex < 0)
            {
                return;
            }

            ref var skill = ref content.Value.Skills[skillIndex];
            var result = _hits.CollectTargets(user, swing.Target, swing.Direction, ref skill, rules, sensor, ref targets);
            if (skill.IsAreaFromUser)
            {
                RaiseArea(user, user, swing.Direction, skill.Id, ref commands);
            }

            if (result != SkillUseResult.Used)
            {
                return;
            }

            if (skill.HitsAroundTarget)
            {
                RaiseArea(user, swing.Target, float2.zero, skill.Id, ref commands);
            }

            var origin = new HitOrigin { User = user, Credited = user, Level = swing.Level, Stats = _finalStats[user].Value };
            origin.Crit = rules.CritOf(origin.Stats, skill.IsBasicAttack, skill.Kind);
            for (int i = 0; i < targets.Length; i++)
            {
                if (skill.IsShot)
                {
                    Launch(origin, targets[i], ref skill, tick, ref commands);
                }
                else
                {
                    _hits.Request(origin, targets[i], ref skill, rules, ref random, ref commands);
                }
            }
        }

        /// <summary>The event of one area with this unit in its middle; the direction is a cone's, zero for a round one.</summary>
        private void RaiseArea(Entity user, Entity middle, float2 direction, ContentId skillId, ref EntityCommandBuffer commands)
        {
            var area = new AreaHitEvent
            {
                Source = user,
                SkillId = skillId,
                LocationIndex = _hits.LocationOf(user),
                Position = _transforms[middle].Position.xy,
                Direction = direction,
            };
            _hits.RaiseArea(area, ref commands);
        }

        /// <summary>A projectile from the user's position after one target, with what the use counts with now.</summary>
        private void Launch(in HitOrigin origin, Entity target, ref SkillBlob skill, uint tick, ref EntityCommandBuffer commands)
        {
            var projectile = commands.CreateEntity(_projectileArchetype);
            commands.SetComponent(projectile, new Projectile
            {
                Target = target,
                TargetId = _persistentIds[target].Value,
                TargetPlace = _transforms[target].Position.xy,
                Source = origin.User,
                SourceTeam = _teams[origin.User].Value,
                SkillId = skill.Id,
                Level = origin.Level,
                SourceStats = origin.Stats,
                Crit = origin.Crit,
                AreaRadius = skill.AreaRadius,
                LaunchTick = tick,
                SourceId = _persistentIds[origin.User].Value,
            });
            commands.SetComponent(projectile, LocalTransform.FromPosition(_transforms[origin.User].Position));
            commands.SetSharedComponent(projectile, new LocationId { Index = _hits.LocationOf(origin.User) });
        }
    }
}
