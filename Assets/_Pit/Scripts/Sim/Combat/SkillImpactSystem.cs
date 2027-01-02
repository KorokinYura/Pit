using System;
using Pit.Sim.AI;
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
    /// location, on the side the skill wants, in range, a clear line not asked for again; a Group skill reaches the
    /// members alive in the location; a target the player named by hand, Swing.Aim, not asked for its range) and requests
    /// damage, heals, mana restores and effects for each, then disables the Swing, or, with hits left and this one having
    /// reached somebody, restarts it for the next (NextHit). A target that died, left or, unless named by hand, walked out of
    /// range meanwhile takes nothing, and neither does a dead one that got up and died again or a named one that died and is
    /// back (SkillHits.HasFallenSinceStart); the cooldown stays spent. A skill's shot and an area around a target come all the
    /// same (Swing.FollowsTarget): in every tick up to the impact the system looks where the target is; one out of range is shot
    /// at and takes the area's first hit, and with one lost the swing goes on as a use at the place it was last seen at
    /// (FollowTarget). Damage, crits and heals use the user's stats now, at the
    /// impact, a mana restore its target's maximum; a crit is rolled per damaged target with the user's crit stats
    /// for the attack (the basic attack pair for a basic attack, else the pair of the skill's Kind). The level's values are the
    /// swing's (Swing.Level, fixed at its start), so a raise mid-swing changes nothing until the next swing. A swing of a dead or
    /// removed unit never lands: Dead units are skipped and Swing leaves with the unit.
    /// An area hit (EnemiesAround, EnemiesInCone along Swing.Direction, or a radius around the target, the skill's
    /// AreaRadius and Swing.ExtraAreaRadius) lands on each of its enemies with rolls of its own, in the order SkillHits gives
    /// them, and raises one AreaHitEvent; one that starts at the user, or lands at a place (Swing.Aim), also when nobody is
    /// there.
    /// A shot (a skill with a ProjectileSpeed) requests nothing here: for each target a Projectile leaves from the user's
    /// position with its stats, crit and side of now and that same radius, and ProjectileFlightSystem lands the hit, or the
    /// burst, when it arrives; at a place one leaves for each hit, whoever is there.
    /// After a hit that was parried it rolls the holder's counter and starts the wait for it (Counter), unless one waits already.
    /// A skill that summons (SkillBlob.Summons) counts its use (SummonState) and leaves one SummonRequest.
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
        private ComponentLookup<Parry> _parries;
        private ComponentLookup<Counter> _counters;
        private ComponentLookup<SummonState> _summonStates;
        private EntityArchetype _summonRequest;
        private ProjectileLauncher _launcher;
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
            state.RequireForUpdate<StatRules>();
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
            _parries = state.GetComponentLookup<Parry>(true);
            _counters = state.GetComponentLookup<Counter>();
            _summonStates = state.GetComponentLookup<SummonState>();
            Span<ComponentType> summonRequest = stackalloc ComponentType[] { ComponentType.ReadWrite<SummonRequest>() };
            _summonRequest = state.EntityManager.CreateArchetype(summonRequest);
            _launcher = new ProjectileLauncher(state.EntityManager);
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
            _parries.Update(ref state);
            _counters.Update(ref state);
            _summonStates.Update(ref state);
            _hits.Update(ref state);

            var rules = SystemAPI.GetSingleton<CombatRules>();
            var statRules = SystemAPI.GetSingleton<StatRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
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

            // In any order, since a look draws nothing. Only the due swings are sorted: most swinging units are still before their
            // impact.
            var swingers = _swingers.ToEntityArray(Allocator.Temp);
            var due = new NativeList<Entity>(swingers.Length, Allocator.Temp);
            for (int i = 0; i < swingers.Length; i++)
            {
                ref readonly var swing = ref _swings.GetRefRO(swingers[i]).ValueRO;
                if (swing.FollowsTarget)
                {
                    FollowTarget(swingers[i], ref _swings.GetRefRW(swingers[i]).ValueRW);
                }

                if (swing.ImpactTick <= tick)
                {
                    due.Add(swingers[i]);
                }
            }

            due.Sort(new PersistentIdComparer(_persistentIds));
            for (int i = 0; i < due.Length; i++)
            {
                var user = due[i];
                var swing = _swings[user];
                int skillIndex = content.FindSkill(swing.SkillId);
                if (skillIndex < 0)
                {
                    _swings.SetComponentEnabled(user, false);
                    continue;
                }

                ref var skill = ref content.Skills[skillIndex];
                bool hasReached = Land(user, swing, ref skill, ref content, tick, rules, statRules, sensor, ref random, ref targets, ref commands);
                if (hasReached && swing.HitsLeft > 0)
                {
                    _swings[user] = NextHit(user, swing, ref skill, tick, rules, statRules);
                }
                else
                {
                    _swings.SetComponentEnabled(user, false);
                }
            }

            swingers.Dispose();
            due.Dispose();
            targets.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Looks where the swing's target is now. One that is lost is lost for good, though it comes back: the first hit goes to the
        /// place it was last seen at and is the only one, a later hit reaches nobody.
        /// </summary>
        private void FollowTarget(Entity user, ref Swing swing)
        {
            if (!_hits.IsTargetLost(user, swing))
            {
                swing.Aim.Place = _transforms[swing.Target].Position.xy;
                return;
            }

            swing.Aim = swing.HitIndex == 0 ? new SkillAim { Kind = AimKind.Place, Place = swing.Aim.Place } : default;
            swing.Target = Entity.Null;
            swing.HitsLeft = 0;
            swing.FollowsTarget = false;
        }

        /// <summary>
        /// The swing of the hit after the one that landed in this tick: it starts now, at the speed the user has now, and keeps
        /// everything the use started with (the target or the place, the level, a cone's direction, what its upgrades add).
        /// </summary>
        private Swing NextHit(Entity user, Swing swing, ref SkillBlob skill, uint tick, in CombatRules rules, in StatRules statRules)
        {
            int speed = rules.SwingSpeedOf(_finalStats[user].Value, skill.IsBasicAttack, skill.Kind);
            swing.StartTick = tick;
            int interval = rules.CalculateHitInterval(swing.IsDual ? rules.DualWieldHitIntervalTicks : skill.HitIntervalTicks, speed);
            swing.ImpactTick = tick + (uint)(swing.IsDual ? statRules.CalculatePairTicks(interval) : interval);
            swing.HitsLeft--;
            swing.HitIndex++;
            return swing;
        }

        /// <summary>Lands one hit of the swing; whether it reached anybody (a shot: whether one was launched).</summary>
        private bool Land(Entity user, in Swing swing, ref SkillBlob skill, ref ContentBlob content, uint tick, in CombatRules rules, in StatRules statRules, UnitSensor sensor, ref SimRandom random, ref NativeList<Entity> targets, ref EntityCommandBuffer commands)
        {
            if (swing.Aim.IsPlace && skill.IsShot)
            {
                Launch(OriginOf(user, swing, ref skill, rules, statRules), Entity.Null, swing.Aim.Place, skill.AreaRadiusWith(swing.ExtraAreaRadius), ref skill, tick, ref commands);
                return true;
            }

            bool isAtOneLife = skill.Target == SkillTarget.FallenAlly || swing.Aim.NamedUnit != Entity.Null;
            if (isAtOneLife && _hits.HasFallenSinceStart(swing))
            {
                return false;
            }

            // Of an area around the target only the first hit falls on one out of range; every shot flies after it.
            bool isAnyDistance = swing.Aim.NamedUnit != Entity.Null || (swing.FollowsTarget && (skill.IsShot || swing.HitIndex == 0));
            var result = _hits.CollectTargets(user, swing.Target, swing.Aim, isAnyDistance, swing.Direction, swing.ExtraAreaRadius, ref skill, swing.Level, rules, sensor, ref targets);
            if (skill.IsAreaFromUser)
            {
                RaiseArea(user, _transforms[user].Position.xy, swing.Direction, skill.Id, ref commands);
            }
            else if (swing.Aim.IsPlace)
            {
                RaiseArea(user, swing.Aim.Place, float2.zero, skill.Id, ref commands);
            }

            if (result != SkillUseResult.Used)
            {
                return false;
            }

            if (skill.Summons)
            {
                Summon(user, ref skill, ref commands);
                return true;
            }

            if (!swing.Aim.IsPlace && skill.RadiusAtImpact(swing.ExtraAreaRadius) > 0f)
            {
                RaiseArea(user, _transforms[swing.Target].Position.xy, float2.zero, skill.Id, ref commands);
            }

            var origin = OriginOf(user, swing, ref skill, rules, statRules);
            for (int i = 0; i < targets.Length; i++)
            {
                if (skill.IsShot)
                {
                    Launch(origin, targets[i], _transforms[targets[i]].Position.xy, skill.AreaRadiusWith(swing.ExtraAreaRadius), ref skill, tick, ref commands);
                }
                else if (_hits.Request(origin, targets[i], ref skill, ref content, rules, ref random, ref commands))
                {
                    TryCounter(targets[i], user, tick, rules, ref random);
                }
            }

            return true;
        }

        /// <summary>Written at once and not through the buffer, so that the next parry of the tick sees that one waits.</summary>
        private void TryCounter(Entity holder, Entity attacker, uint tick, in CombatRules rules, ref SimRandom random)
        {
            if (_counters.IsComponentEnabled(holder) || !rules.RollCounter(ref random, _parries[holder].CounterPermille))
            {
                return;
            }

            _counters[holder] = new Counter { Target = attacker, StartTick = tick };
            _counters.SetComponentEnabled(holder, true);
        }

        private void Summon(Entity user, ref SkillBlob skill, ref EntityCommandBuffer commands)
        {
            _summonStates.GetRefRW(user).ValueRW.Used++;
            commands.SetComponent(commands.CreateEntity(_summonRequest), new SummonRequest { Caller = user, EnemyId = skill.SummonedEnemyId, Count = skill.SummonCount, MinDistance = skill.SummonMinDistance, MaxDistance = skill.SummonMaxDistance });
        }

        /// <summary>
        /// What the hits of the swing that lands now count with: the user's stats and crit of now, and for a blow of a pair the
        /// part its hand had at the swing's start.
        /// </summary>
        private HitOrigin OriginOf(Entity user, in Swing swing, ref SkillBlob skill, in CombatRules rules, in StatRules statRules)
        {
            var origin = new HitOrigin { User = user, Credited = user, Level = swing.Level, EffectUpgradeId = swing.EffectUpgradeId, Stats = _finalStats[user].Value };
            origin.AttackShare = statRules.ShareOfBlow(swing.MainHandShare, swing.HitIndex);
            origin.Crit = rules.CritOf(origin.Stats, skill.IsBasicAttack, skill.Kind);
            return origin;
        }

        /// <summary>The event of one area with its middle at this world position; the direction is a cone's, zero for a round one.</summary>
        private void RaiseArea(Entity user, float2 middle, float2 direction, ContentId skillId, ref EntityCommandBuffer commands)
        {
            var area = new AreaHitEvent
            {
                Source = user,
                SkillId = skillId,
                LocationIndex = _hits.LocationOf(user),
                Position = middle,
                Direction = direction,
            };
            _hits.RaiseArea(area, ref commands);
        }

        /// <summary>
        /// A projectile from the user's position after one target, or to a place with nobody to follow, with what the use counts
        /// with now.
        /// </summary>
        /// <param name="target">Entity.Null for a shot at a place.</param>
        /// <param name="place">The target's center, or the place.</param>
        /// <param name="areaRadius">How far its burst reaches; 0 for one that doesn't burst.</param>
        private void Launch(in HitOrigin origin, Entity target, float2 place, float areaRadius, ref SkillBlob skill, uint tick, ref EntityCommandBuffer commands)
        {
            var projectile = new Projectile
            {
                Target = target,
                TargetId = target == Entity.Null ? 0 : _persistentIds[target].Value,
                TargetPlace = place,
                Source = origin.User,
                SourceTeam = _teams[origin.User].Value,
                SkillId = skill.Id,
                Level = origin.Level,
                EffectUpgradeId = origin.EffectUpgradeId,
                SourceStats = origin.Stats,
                Crit = origin.Crit,
                AttackShare = origin.AttackShare,
                AreaRadius = areaRadius,
                LaunchTick = tick,
                SourceId = _persistentIds[origin.User].Value,
            };
            _launcher.Launch(projectile, _transforms[origin.User].Position, new LocationId { Index = _hits.LocationOf(origin.User) }, ref commands);
        }
    }
}
