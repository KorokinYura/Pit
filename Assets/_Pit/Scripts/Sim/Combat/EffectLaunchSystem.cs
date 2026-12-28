using Pit.Sim.AI;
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
    /// Sends off the shots of the effects that launch them (EffectBlob.LaunchedSkillId) for every living character that holds
    /// one, whatever it does itself: walking, casting and a stun hinder nothing. The launched skill's HitCount shots leave in turn,
    /// its HitIntervalTicks apart, and each is back its CooldownTicks after it left (<see cref="AwayShot"/>); one flies with the
    /// holder's stats and crit of now and the effect's strength, and lands as any other projectile (ProjectileFlightSystem).
    /// The target is the enemy of the holder's last swing while that lives in the skill's reach and fights anybody; else the nearest in
    /// reach that is after the holder or a member of its group. Nobody calm is woken; with none the shots wait.
    /// It runs after the tick's swings landed, which have written who the last swing was at.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillImpactSystem))]
    [UpdateBefore(typeof(ProjectileFlightSystem))]
    public partial struct EffectLaunchSystem : ISystem
    {
        private EntityQuery _holders;
        private ProjectileLauncher _launcher;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _holders = SystemAPI.QueryBuilder()
                .WithAll<AwayShot, ActiveEffect, GroupMember, LocationId>()
                .WithDisabled<Dead>()
                .Build();
            _launcher = new ProjectileLauncher(state.EntityManager);
            state.RequireForUpdate(_holders);
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<EffectRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<MovementRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of effects, stats, bodies and the previous tick's physics world.
            state.CompleteDependency();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            ref var content = ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value;
            var effects = SystemAPI.GetBufferLookup<ActiveEffect>(true);
            // Asked through the read-only lookup, so that only a change moves the buffer's change version.
            var seenAway = SystemAPI.GetBufferLookup<AwayShot>(true);
            var away = SystemAPI.GetBufferLookup<AwayShot>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var search = default(TargetSearch);
            bool canSearch = false;
            var holders = _holders.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < holders.Length; i++)
            {
                var held = effects[holders[i]];
                if (HasReturned(seenAway[holders[i]], held, tick))
                {
                    DropReturned(away[holders[i]], held, tick);
                }

                for (int e = 0; e < held.Length; e++)
                {
                    int effect = content.FindEffect(held[e].EffectId);
                    int skillIndex = effect < 0 || content.Effects[effect].LaunchedSkillId.IsNone ? -1 : content.FindSkill(content.Effects[effect].LaunchedSkillId);
                    if (skillIndex < 0)
                    {
                        continue;
                    }

                    ref var skill = ref content.Skills[skillIndex];
                    if (!TryFindReady(seenAway[holders[i]], held[e].EffectId, ref skill, tick, out int place))
                    {
                        continue;
                    }

                    if (!canSearch)
                    {
                        search = NewSearch(ref state);
                        canSearch = true;
                    }

                    if (TryLaunch(ref state, holders[i], held[e], ref skill, tick, search, ref commands))
                    {
                        away[holders[i]].Add(new AwayShot { EffectId = held[e].EffectId, Place = place, LaunchTick = tick, BackTick = tick + (uint)skill.AtLevel(1).CooldownTicks });
                    }
                }
            }

            holders.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private bool HasReturned(in DynamicBuffer<AwayShot> away, in DynamicBuffer<ActiveEffect> held, uint tick)
        {
            for (int i = 0; i < away.Length; i++)
            {
                if (!IsAway(away[i], held, tick))
                {
                    return true;
                }
            }

            return false;
        }

        private void DropReturned(DynamicBuffer<AwayShot> away, in DynamicBuffer<ActiveEffect> held, uint tick)
        {
            for (int i = away.Length - 1; i >= 0; i--)
            {
                if (!IsAway(away[i], held, tick))
                {
                    away.RemoveAt(i);
                }
            }
        }

        /// <summary>Not back yet, of an effect that still holds.</summary>
        private bool IsAway(in AwayShot shot, in DynamicBuffer<ActiveEffect> held, uint tick)
        {
            for (int i = 0; i < held.Length && tick < shot.BackTick; i++)
            {
                if (held[i].EffectId == shot.EffectId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The first shot in their order that waits, once the time from the last launch has passed. A shot is away for at least
        /// that time (EffectContentBuilder.RejectBadLaunches), so the last launch is among those away.
        /// </summary>
        private bool TryFindReady(in DynamicBuffer<AwayShot> away, ContentId effectId, ref SkillBlob skill, uint tick, out int place)
        {
            uint placesAway = 0;
            for (int i = 0; i < away.Length; i++)
            {
                if (away[i].EffectId != effectId)
                {
                    continue;
                }

                if (tick < away[i].LaunchTick + (uint)skill.HitIntervalTicks)
                {
                    place = -1;
                    return false;
                }

                placesAway |= 1u << away[i].Place;
            }

            place = math.tzcnt(~placesAway);
            return place < skill.HitCount;
        }

        /// <summary>One shot of the held effect at whoever it finds; false, with nothing launched, when there is nobody.</summary>
        private bool TryLaunch(ref SystemState state, Entity holder, in ActiveEffect effect, ref SkillBlob skill, uint tick, in TargetSearch search, ref EntityCommandBuffer commands)
        {
            var rules = SystemAPI.GetSingleton<CombatRules>();
            var stats = SystemAPI.GetComponent<FinalStats>(holder).Value;
            var target = search.Find(holder, rules.ReachOf(ref skill, 1, stats));
            if (target == Entity.Null)
            {
                return false;
            }

            var shot = new Projectile
            {
                Target = target,
                TargetId = SystemAPI.GetComponent<PersistentId>(target).Value,
                TargetPlace = SystemAPI.GetComponent<LocalTransform>(target).Position.xy,
                Source = holder,
                SourceTeam = SystemAPI.GetComponent<Team>(holder).Value,
                SkillId = skill.Id,
                Level = 1,
                SourceStats = stats,
                Crit = rules.CritOf(stats, isBasicAttack: false, skill.Kind),
                AttackShare = SystemAPI.GetSingleton<EffectRules>().ScaleByPower(StatRules.WholeAttack, effect.PowerPercent),
                AreaRadius = skill.AreaRadius,
                LaunchTick = tick,
                SourceId = SystemAPI.GetComponent<PersistentId>(holder).Value,
            };
            _launcher.Launch(shot, SystemAPI.GetComponent<LocalTransform>(holder).Position, state.EntityManager.GetSharedComponent<LocationId>(holder), ref commands);
            return true;
        }

        private TargetSearch NewSearch(ref SystemState state)
        {
            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var teams = SystemAPI.GetComponentLookup<Team>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var enemyTargets = SystemAPI.GetComponentLookup<EnemyTarget>(true);
            return new TargetSearch
            {
                Transforms = transforms,
                Radii = radii,
                Teams = teams,
                Swings = SystemAPI.GetComponentLookup<Swing>(true),
                Members = members,
                EnemyTargets = enemyTargets,
                Living = new LivingUnits(teams, dead, state.EntityManager),
                Picks = new TargetPick(enemyTargets, members),
                Line = new ShotLine(world),
                Sensor = new UnitSensor(world, SystemAPI.GetSingleton<MovementRules>().SensorMargin, SystemAPI.GetComponentLookup<PersistentId>(true), dead, radii, transforms),
            };
        }

        /// <summary>Who a holder's shot goes at, by this tick's units: made once a tick, when the first shot is ready.</summary>
        private struct TargetSearch
        {
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public ComponentLookup<Team> Teams;
            public ComponentLookup<Swing> Swings;
            public ComponentLookup<GroupMember> Members;
            public ComponentLookup<EnemyTarget> EnemyTargets;
            public LivingUnits Living;
            public TargetPick Picks;
            public ShotLine Line;
            public UnitSensor Sensor;

            public Entity Find(Entity holder, in SkillReach reach)
            {
                var body = BodyOf(holder);
                var team = Teams[holder].Value;
                var last = Swings[holder].Target;
                if (Living.IsAliveInLocationOf(last, holder) && Teams[last].Value != team && EnemyTargets[last].Value != Entity.Null
                    && reach.Covers(body, BodyOf(last), Line))
                {
                    return last;
                }

                var group = Members[holder].Group;
                var found = new NativeList<SensedUnit>(16, Allocator.Temp);
                Sensor.CollectNearestFirst(body, reach.Range, default(CollisionLayers).OpponentsOf(team), holder, ref found);
                var nearest = Entity.Null;
                for (int i = 0; i < found.Length && nearest == Entity.Null; i++)
                {
                    var enemy = found[i].Unit;
                    if (Picks.IsAttackingGroup(enemy, group) && reach.Covers(body, BodyOf(enemy), Line))
                    {
                        nearest = enemy;
                    }
                }

                found.Dispose();
                return nearest;
            }

            private UnitBody BodyOf(Entity unit)
            {
                return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
            }
        }
    }
}
