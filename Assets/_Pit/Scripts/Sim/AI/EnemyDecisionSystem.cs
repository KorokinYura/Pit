using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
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

namespace Pit.Sim.AI
{
    /// <summary>
    /// Writes intents for living enemies. Target: its taunter (TauntRule), at any distance, when the enemy can get at it; with
    /// none, for an enemy that is aggressive or angry (IsAngry), the nearest living player unit within AggroRange that it can either
    /// walk to (connected on the nav grid) or hit from where it stands (one of its enemy-targeted skills covers it,
    /// SkillReach: in range, and for a shot with a clear line); with none there, the unit that attacked it last (LastAttacker),
    /// at any distance, for DecisionRules.RetaliationTicks after its last attack, while it is alive in the location, has not
    /// fallen since and can be got at in the same way; with none of these, the one it goes round something after (ChaseMemory), for as
    /// long as that way was and a share more, while it is still alive there, has not fallen since and can be got at, until its
    /// basic attack reaches it. With a target the enemy uses the first enemy-targeted skill that
    /// covers it and that it can use now (SkillUsability; its skills, then the basic attack); when the basic attack covers it
    /// but none is usable now, or the target can't be walked to, it waits in place; otherwise it walks until the basic attack
    /// covers the target, for a shot in range with its line blocked on toward the target; when the way there leads round something, a
    /// basic attack that needn't be used beside its target sends it to the nearest place that covers it instead (Stands); a swinging or
    /// pushed enemy (BusyUnits) gets no ActionIntent until its swing has landed or the push is over. Without a target it walks back home.
    /// Every enemy's EnemyTarget is set to its target, or Entity.Null without one, every tick. Enemies are processed
    /// per location in registry order, then by PersistentId, so the result is deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup))]
    [UpdateAfter(typeof(EnemySpawnSystem))]
    public partial struct EnemyDecisionSystem : ISystem
    {
        private EntityQuery _enemies;
        private SkillUsability _usability;
        private BusyUnits _busy;
        private ChaseMemory _memory;
        private Stands _stands;

        /// <summary>Read-only diagnostics: what the latest update's searches for a stand cost. Never used for work.</summary>
        public readonly StandSearchCounts LastStandSearches => _stands.Counts;

        /// <summary>What the next tick's searches for a stand depend on besides components (Stands.QueueTicks); for the state's hash.</summary>
        public readonly int StandQueueTicks => _stands.QueueTicks;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _enemies = SystemAPI.QueryBuilder()
                .WithAll<EnemyUnit, PersistentId, LocalTransform, BodyRadius, HomePosition, SkillCooldown, LocationId>()
                .WithAll<LastAttacker>()
                .WithAllRW<EnemyTarget, ChasedTarget>()
                .WithAllRW<ChosenStand>()
                .WithPresentRW<MoveIntent, ActionIntent>()
                .WithPresent<Swing>()
                .WithDisabled<Dead>()
                .Build();
            _usability = new SkillUsability(ref state);
            _busy = new BusyUnits(ref state);
            _memory = new ChaseMemory(ref state);
            _stands = new Stands(ref state);
            state.RequireForUpdate(_enemies);
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        [BurstCompile]
        public void OnDestroy(ref SystemState state)
        {
            _stands.Dispose();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies and of the previous tick's physics world.
            state.CompleteDependency();
            _usability.Update(ref state);
            _busy.Update(ref state);
            var rules = SystemAPI.GetSingleton<DecisionRules>();
            var movement = SystemAPI.GetSingleton<MovementRules>();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            _memory.Update(ref state, rules, movement, tick);
            _stands.Update(ref state, rules, movement, tick, rules.StandCellsPerTick);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), dead, state.EntityManager);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var context = new EnemyDecisionContext
            {
                Rules = rules,
                Tick = tick,
                Content = content,
                Sensor = new UnitSensor(collisionWorld, movement.SensorMargin, persistentIds, dead, radii, transforms),
                Living = living,
                Taunts = new TauntRule(living, fallen, SystemAPI.GetBufferLookup<ActiveEffect>(true), content),
                LastAttackers = SystemAPI.GetComponentLookup<LastAttacker>(true),
                Fallen = fallen,
                Combat = SystemAPI.GetSingleton<CombatRules>(),
                Line = new ShotLine(collisionWorld),
                Stats = SystemAPI.GetComponentLookup<FinalStats>(true),
                Transforms = transforms,
                Radii = radii,
                Usability = _usability,
                MoveIntents = SystemAPI.GetComponentLookup<MoveIntent>(),
                ActionIntents = SystemAPI.GetComponentLookup<ActionIntent>(),
                Busy = _busy,
                Targets = SystemAPI.GetComponentLookup<EnemyTarget>(),
                Memory = _memory,
                Stands = _stands,
                Sensed = new NativeList<SensedUnit>(16, Allocator.Temp),
            };

            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            context.Stands.EnsureFits(content, registry, locations);
            var comparer = new PersistentIdComparer(persistentIds);
            for (int index = 0; index < registry.Count; index++)
            {
                var location = locations[registry.GetLocation(index)];
                var filter = new LocationId { Index = location.Index };
                _enemies.SetSharedComponentFilter(filter);
                if (_enemies.IsEmpty)
                {
                    continue;
                }

                var map = new NavGridView(context.Content, location.ContentIndex, location.Origin);
                context.Stands.BeginLocation(filter);
                var enemies = _enemies.ToEntityArray(Allocator.Temp);
                enemies.Sort(comparer);
                for (int i = 0; i < enemies.Length; i++)
                {
                    var enemy = enemies[i];
                    ref var definition = ref context.Content.Value.Enemies[context.Content.Value.FindEnemy(SystemAPI.GetComponent<EnemyUnit>(enemy).DefinitionId)];
                    Decide(enemy, ref definition, SystemAPI.GetComponent<HomePosition>(enemy).Value, map, ref context);
                }

                enemies.Dispose();
            }

            _enemies.ResetFilter();
            // The copy's search memory may have grown, and it counted on.
            _stands = context.Stands;
            context.Sensed.Dispose();
        }

        private void Decide(Entity enemy, ref EnemyBlob definition, float2 home, in NavGridView map, ref EnemyDecisionContext context)
        {
            var body = context.Body(enemy);
            bool hasTarget = TryFindTarget(enemy, ref definition, map, ref context, out var target, out bool canWalkTo);
            // Without a target of the ordinary rules it goes on after the one it remembers.
            bool isRemembered = !hasTarget && TryFindRemembered(enemy, ref definition, body, map, ref context, out target, out canWalkTo);
            context.Targets[enemy] = new EnemyTarget { Value = target };
            if (!hasTarget && !isRemembered)
            {
                context.Memory.Forget(enemy);
                context.Stands.Forget(enemy);
                if (math.distance(body.Position, home) > context.Rules.ReturnHomeDistance)
                {
                    context.Move(enemy, home, 0f);
                }
                else
                {
                    // Close enough to home: drop whatever chase was still running.
                    context.MoveIntents.SetComponentEnabled(enemy, false);
                }

                return;
            }

            var targetBody = context.Body(target);
            if (TryPickSkill(enemy, ref definition, body, targetBody, ref context, out var skillId))
            {
                KeepMemory(enemy, target, isRemembered, isBasicAttack: skillId == definition.BasicAttackSkillId, ref context);
                context.MoveIntents.SetComponentEnabled(enemy, false);
                if (!context.Busy.IsBusy(enemy))
                {
                    context.ActionIntents[enemy] = new ActionIntent { SkillId = skillId, Target = target };
                    context.ActionIntents.SetComponentEnabled(enemy, true);
                }

                return;
            }

            if (!canWalkTo)
            {
                // A skill reaches it from here, but none is usable now: it holds its position, and no ray is cast to know that.
                context.MoveIntents.SetComponentEnabled(enemy, false);
                context.Memory.Forget(enemy);
                context.Stands.Forget(enemy);
                return;
            }

            ref var basicAttack = ref context.Content.Value.Skills[context.Content.Value.FindSkill(definition.BasicAttackSkillId)];
            if (context.Stands.WalkIntoReach(enemy, target, targetBody, context.ReachOf(enemy, ref basicAttack), map, context.Line, true))
            {
                // In reach with no skill usable now: it holds its position.
                context.Memory.Forget(enemy);
                return;
            }

            if (hasTarget)
            {
                context.Memory.Remember(enemy, target, body, targetBody.Position);
            }
            else
            {
                context.Memory.Spend(enemy);
            }
        }

        /// <summary>
        /// The enemy uses a skill. Only the basic attack's reach, the one it walks to, ends the chase and the way to a stand. An own
        /// skill that reaches farther doesn't: a remembered target is paid for, so one whose skills keep it standing there gives up in
        /// the end.
        /// </summary>
        private void KeepMemory(Entity enemy, Entity target, bool isRemembered, bool isBasicAttack, ref EnemyDecisionContext context)
        {
            if (isBasicAttack)
            {
                context.Memory.Forget(enemy);
                context.Stands.Forget(enemy);
            }
            else if (isRemembered)
            {
                context.Memory.Spend(enemy);
            }
            else
            {
                context.Memory.ForgetOthers(enemy, target);
            }
        }

        /// <summary>
        /// The target the enemy remembers (ChaseMemory), when it can get at it (CanGetAt, asked last: it may cast a ray).
        /// </summary>
        private bool TryFindRemembered(Entity enemy, ref EnemyBlob definition, in UnitBody body, in NavGridView map, ref EnemyDecisionContext context, out Entity target, out bool canWalkTo)
        {
            if (context.Memory.TryRecall(enemy, body, out target)
                && CanGetAt(enemy, ref definition, body, map.ToCell(body.Position), target, map, ref context, out canWalkTo))
            {
                return true;
            }

            target = Entity.Null;
            canWalkTo = false;
            return false;
        }

        /// <summary>
        /// The enemy's taunter (TauntRule) when it can get at it (CanGetAt), else the nearest player unit within AggroRange that
        /// it can get at, which a calm passive enemy doesn't look for (IsAngry), else its attacker (TryGetAttacker) when it can
        /// get at that one.
        /// <paramref name="canWalkTo"/> tells whether it can walk to the target.
        /// </summary>
        private bool TryFindTarget(Entity enemy, ref EnemyBlob definition, in NavGridView map, ref EnemyDecisionContext context, out Entity target, out bool canWalkTo)
        {
            var body = context.Body(enemy);
            var startCell = map.ToCell(body.Position);
            if (context.Taunts.TryGetTaunter(enemy, out target)
                && CanGetAt(enemy, ref definition, body, startCell, target, map, ref context, out canWalkTo))
            {
                return true;
            }

            if (definition.Temperament == Temperament.Aggressive || IsAngry(enemy, ref context))
            {
                context.Sensor.CollectNearestFirst(body, definition.AggroRange, CollisionLayers.Player, enemy, ref context.Sensed);
                for (int i = 0; i < context.Sensed.Length; i++)
                {
                    target = context.Sensed[i].Unit;
                    if (CanGetAt(enemy, ref definition, body, startCell, target, map, ref context, out canWalkTo))
                    {
                        return true;
                    }
                }
            }

            if (TryGetAttacker(enemy, ref context, out target)
                && CanGetAt(enemy, ref definition, body, startCell, target, map, ref context, out canWalkTo))
            {
                return true;
            }

            target = Entity.Null;
            canWalkTo = false;
            return false;
        }

        /// <summary>
        /// A passive enemy fights as an aggressive one while it had a target in the last tick (its EnemyTarget, not yet written in
        /// this one) or was attacked lately, whether or not that attacker still lives.
        /// </summary>
        private bool IsAngry(Entity enemy, ref EnemyDecisionContext context)
        {
            return context.Targets[enemy].Value != Entity.Null || WasAttackedLately(context.LastAttackers[enemy], ref context);
        }

        /// <summary>Less than RetaliationTicks ago. An enemy nobody has attacked yet has no attacker of tick 0.</summary>
        private bool WasAttackedLately(in LastAttacker last, ref EnemyDecisionContext context)
        {
            return last.Unit != Entity.Null && context.Tick - last.Tick < (uint)context.Rules.RetaliationTicks;
        }

        /// <summary>
        /// The unit that attacked the enemy lately (WasAttackedLately), while it is alive in the enemy's location and has
        /// not fallen since that attack (one a Rejoin raised is forgotten). Most enemies without a target were not attacked
        /// lately, so the tick is asked first.
        /// </summary>
        private bool TryGetAttacker(Entity enemy, ref EnemyDecisionContext context, out Entity attacker)
        {
            var last = context.LastAttackers[enemy];
            attacker = last.Unit;
            return WasAttackedLately(last, ref context)
                && context.Living.IsStillAliveInLocationOf(attacker, enemy, last.Tick, context.Fallen);
        }

        /// <summary>
        /// The enemy can walk to the target or hit it from here (CanHitFromHere, asked second: a shot's line costs a ray). A
        /// target it can't walk to would make movement search the whole grid on every replan and freeze the enemy, so one it
        /// can't hit from here either is no target. <paramref name="canWalkTo"/> tells which case it is.
        /// </summary>
        private bool CanGetAt(Entity enemy, ref EnemyBlob definition, in UnitBody body, int2 startCell, Entity target, in NavGridView map, ref EnemyDecisionContext context, out bool canWalkTo)
        {
            var targetBody = context.Body(target);
            canWalkTo = map.AreConnected(startCell, map.ToCell(targetBody.Position));
            return canWalkTo || CanHitFromHere(enemy, ref definition, body, targetBody, ref context);
        }

        /// <summary>One of the enemy's enemy-targeted skills, the basic attack included, covers the target, usable now or not.</summary>
        private bool CanHitFromHere(Entity enemy, ref EnemyBlob definition, in UnitBody body, in UnitBody target, ref EnemyDecisionContext context)
        {
            for (int i = 0; i <= definition.SkillIds.Length; i++)
            {
                var skillId = i < definition.SkillIds.Length ? definition.SkillIds[i] : definition.BasicAttackSkillId;
                ref var skill = ref context.Content.Value.Skills[context.Content.Value.FindSkill(skillId)];
                if (skill.IsUsedOnEnemies && context.ReachOf(enemy, ref skill).Covers(body, target, context.Line))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The first skill aimed at enemies that covers the target and that the enemy can use now: own skills in order, then
        /// the basic attack. A shot's line is asked for last, so only a usable one in range casts its ray.
        /// </summary>
        private bool TryPickSkill(Entity enemy, ref EnemyBlob definition, in UnitBody body, in UnitBody target, ref EnemyDecisionContext context, out ContentId skillId)
        {
            for (int i = 0; i <= definition.SkillIds.Length; i++)
            {
                skillId = i < definition.SkillIds.Length ? definition.SkillIds[i] : definition.BasicAttackSkillId;
                ref var skill = ref context.Content.Value.Skills[context.Content.Value.FindSkill(skillId)];
                var reach = context.ReachOf(enemy, ref skill);
                if (skill.IsUsedOnEnemies && reach.IsInRange(body, target)
                    && context.Usability.Check(enemy, ref skill, default, context.Content, context.Tick) == SkillUseResult.None
                    && reach.Covers(body, target, context.Line))
                {
                    return true;
                }
            }

            skillId = default;
            return false;
        }

        /// <summary>Per-update values and lookups shared by every enemy decided this tick.</summary>
        private struct EnemyDecisionContext
        {
            public DecisionRules Rules;
            public uint Tick;
            public BlobAssetReference<ContentBlob> Content;
            public UnitSensor Sensor;
            public LivingUnits Living;
            public TauntRule Taunts;
            public ComponentLookup<LastAttacker> LastAttackers;
            public ComponentLookup<Fallen> Fallen;
            public CombatRules Combat;
            /// <summary>Asked only through SkillReach.Covers: every question is a ray.</summary>
            public ShotLine Line;
            public ComponentLookup<FinalStats> Stats;
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public SkillUsability Usability;
            public ComponentLookup<MoveIntent> MoveIntents;
            public ComponentLookup<ActionIntent> ActionIntents;
            public BusyUnits Busy;
            public ComponentLookup<EnemyTarget> Targets;
            public ChaseMemory Memory;
            /// <summary>Where an enemy uses its basic attack from instead of going round something. The system takes it back at the end of its update.</summary>
            public Stands Stands;
            /// <summary>Scratch list for sensor results, reused by every enemy.</summary>
            public NativeList<SensedUnit> Sensed;

            public UnitBody Body(Entity unit)
            {
                return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
            }

            /// <summary>How far the skill reaches in this enemy's hands, at level 1 as all of an enemy's (CombatRules.ReachOf with its final stats).</summary>
            public SkillReach ReachOf(Entity unit, ref SkillBlob skill)
            {
                return Combat.ReachOf(ref skill, 1, Stats.GetRefRO(unit).ValueRO.Value);
            }

            public void Move(Entity unit, float2 targetPosition, float stopDistance)
            {
                MoveIntents[unit] = new MoveIntent { TargetPosition = targetPosition, StopDistance = stopDistance };
                MoveIntents.SetComponentEnabled(unit, true);
            }
        }
    }
}
