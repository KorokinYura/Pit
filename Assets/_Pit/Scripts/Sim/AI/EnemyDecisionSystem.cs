using System.Collections.Generic;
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
    /// none, for an enemy that is aggressive or angry (IsAngry), the nearest living player unit within AggroRange that it can go for:
    /// one that stands inside its Territory and that it can either walk to (connected on the nav grid) or hit from where it stands
    /// itself (one of its enemy-targeted skills covers it, SkillReach: in range, with a clear line if it needs one); with none there, the
    /// unit that attacked it last (LastAttacker), for DecisionRules.RetaliationTicks after its last attack, while it is alive in the
    /// location, has not fallen since and can be gone for in the same way; with none of these, the one it goes round something after
    /// (ChaseMemory), for as long as that way was and a share more, while it is still alive there, has not fallen since and can be gone
    /// for, until its basic attack reaches it. With a target the enemy uses the first enemy-targeted skill that
    /// covers it and that it can use now (SkillUsability; its skills, then the basic attack); when the basic attack covers it
    /// but none is usable now, or the target can't be walked to, it waits in place; otherwise it walks until the basic attack
    /// covers the target, in range with the line it needs blocked on toward the target; when the way there leads round something, a
    /// basic attack that needn't be used beside its target sends it to the nearest place that covers it instead (Stands); a swinging or
    /// pushed enemy (BusyUnits) gets no ActionIntent until its swing has landed or the push is over. Without a target it walks back home,
    /// LedOut on its way when the target it had went outside the territory.
    /// A skill that picks the farthest (SkillBlob.PicksFarthest) goes at another than the target, which stays what it is (TryPickFarthest).
    /// Before any of that an enemy that calls others does so once its health has fallen far enough (TrySummon).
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
                .WithPresentRW<LedOut>()
                .WithPresent<Swing>()
                .WithDisabled<Dead>()
                .WithNone<Dummy>()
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
                LedOut = SystemAPI.GetComponentLookup<LedOut>(),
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
                    if (definition.CanSummon)
                    {
                        // After its target is written, whom those it calls will go for.
                        TrySummon(enemy, ref definition, SystemAPI.GetComponent<Health>(enemy).Current, SystemAPI.GetComponent<SummonState>(enemy).Used, ref context);
                    }
                }

                enemies.Dispose();
            }

            _enemies.ResetFilter();
            // The copy's search memory may have grown, and it counted on.
            _stands = context.Stands;
            context.Sensed.Dispose();
        }

        /// <summary>
        /// Once the enemy's health is at its next trigger or below, it uses its skill that summons instead of whatever it decided, as
        /// soon as it can: not in a swing, a push, a charge or a stun. The use counts when it lands (SummonState), so until then the
        /// trigger stays the next one.
        /// </summary>
        private void TrySummon(Entity enemy, ref EnemyBlob definition, int health, int used, ref EnemyDecisionContext context)
        {
            ref var skill = ref context.Content.Value.Skills[context.Content.Value.FindSkill(definition.SummonSkillId)];
            if (used >= skill.HealthTriggers.Length
                || health * 100L > (long)context.Stats.GetRefRO(enemy).ValueRO.Value.MaxHp * skill.HealthTriggers[used]
                || context.Busy.IsBusy(enemy)
                || context.Usability.Check(enemy, ref skill, default, context.Content, context.Tick) != SkillUseResult.None)
            {
                return;
            }

            context.MoveIntents.SetComponentEnabled(enemy, false);
            context.ActionIntents[enemy] = new ActionIntent { SkillId = skill.Id, Target = enemy };
            context.ActionIntents.SetComponentEnabled(enemy, true);
        }

        private void Decide(Entity enemy, ref EnemyBlob definition, float2 home, in NavGridView map, ref EnemyDecisionContext context)
        {
            var body = context.Body(enemy);
            var territory = new Territory(home, definition.LeashRange);
            bool hasTarget = TryFindTarget(enemy, ref definition, territory, map, ref context, out var target, out bool canWalkTo);
            // Without a target of the ordinary rules it goes on after the one it remembers.
            bool isRemembered = !hasTarget && TryFindRemembered(enemy, ref definition, territory, body, map, ref context, out target, out canWalkTo);
            if (!hasTarget && !isRemembered)
            {
                GoHome(enemy, home, territory, body, ref context);
                return;
            }

            context.Targets[enemy] = new EnemyTarget { Value = target };
            if (context.LedOut.IsComponentEnabled(enemy))
            {
                context.LedOut.SetComponentEnabled(enemy, false);
            }

            var targetBody = context.Body(target);
            if (TryPickSkill(enemy, ref definition, territory, body, target, targetBody, ref context, out var skillId, out var skillTarget))
            {
                KeepMemory(enemy, target, isRemembered, isBasicAttack: skillId == definition.BasicAttackSkillId, ref context);
                context.MoveIntents.SetComponentEnabled(enemy, false);
                if (!context.Busy.IsBusy(enemy))
                {
                    context.ActionIntents[enemy] = new ActionIntent { SkillId = skillId, Target = skillTarget };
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
        /// The enemy has no target. LedOut goes on only in the tick it lost the one it had (IsLedOut) and stays on, whatever becomes of that
        /// one, until the enemy is home.
        /// </summary>
        private void GoHome(Entity enemy, float2 home, in Territory territory, in UnitBody body, ref EnemyDecisionContext context)
        {
            context.Memory.Forget(enemy);
            context.Stands.Forget(enemy);
            bool isAway = math.distance(body.Position, home) > context.Rules.ReturnHomeDistance;
            bool wasLedOut = context.LedOut.IsComponentEnabled(enemy);
            bool isLedOut = isAway && (wasLedOut || IsLedOut(enemy, territory, ref context));
            if (isLedOut != wasLedOut)
            {
                context.LedOut[enemy] = default;
                context.LedOut.SetComponentEnabled(enemy, isLedOut);
            }

            context.Targets[enemy] = default;
            if (isAway)
            {
                context.Move(enemy, home, 0f);
            }
            else
            {
                // Close enough to home: drop whatever chase was still running.
                context.MoveIntents.SetComponentEnabled(enemy, false);
            }
        }

        /// <summary>
        /// Whether the target the enemy had in the last tick (its EnemyTarget, not yet written in this one), a taunter or a remembered one
        /// included, stands outside its territory and still lives the life it had then. Whoever else attacks the enemy never counts: a
        /// character that came back after a fall or a Recall is still its LastAttacker.
        /// </summary>
        private bool IsLedOut(Entity enemy, in Territory territory, ref EnemyDecisionContext context)
        {
            var lastTarget = context.Targets[enemy].Value;
            return context.Living.IsStillAliveInLocationOf(lastTarget, enemy, context.Tick - 1, context.Fallen)
                   && !territory.Contains(context.Transforms[lastTarget].Position.xy);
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
        /// The target the enemy remembers (ChaseMemory), when it can go for it (CanGoFor, asked last: it may cast a ray).
        /// </summary>
        private bool TryFindRemembered(Entity enemy, ref EnemyBlob definition, in Territory territory, in UnitBody body, in NavGridView map, ref EnemyDecisionContext context, out Entity target, out bool canWalkTo)
        {
            if (context.Memory.TryRecall(enemy, body, out target)
                && CanGoFor(enemy, ref definition, territory, body, map.ToCell(body.Position), target, map, ref context, out canWalkTo))
            {
                return true;
            }

            target = Entity.Null;
            canWalkTo = false;
            return false;
        }

        /// <summary>
        /// The enemy's taunter (TauntRule) when it can get at it (CanGetAt), wherever that one stands, else the nearest player unit
        /// within AggroRange that it can go for (CanGoFor), which a calm passive enemy doesn't look for (IsAngry), else its attacker
        /// (TryGetAttacker) when it can go for that one.
        /// <paramref name="canWalkTo"/> tells whether it can walk to the target.
        /// </summary>
        private bool TryFindTarget(Entity enemy, ref EnemyBlob definition, in Territory territory, in NavGridView map, ref EnemyDecisionContext context, out Entity target, out bool canWalkTo)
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
                    if (CanGoFor(enemy, ref definition, territory, body, startCell, target, map, ref context, out canWalkTo))
                    {
                        return true;
                    }
                }
            }

            if (TryGetAttacker(enemy, ref context, out target)
                && CanGoFor(enemy, ref definition, territory, body, startCell, target, map, ref context, out canWalkTo))
            {
                return true;
            }

            target = Entity.Null;
            canWalkTo = false;
            return false;
        }

        /// <summary>
        /// DecisionRules.IsAngry with the target it had in the last tick: its EnemyTarget is not yet written in this one.
        /// </summary>
        private bool IsAngry(Entity enemy, ref EnemyDecisionContext context)
        {
            return context.Rules.IsAngry(context.Targets[enemy].Value, context.LastAttackers[enemy], context.Tick);
        }

        /// <summary>
        /// The unit that attacked the enemy, or one of its clan near it, lately (DecisionRules.IsAttackRecent), while it is alive in
        /// the enemy's location and has not fallen since that attack (one a Rejoin raised is forgotten). Most enemies without a
        /// target were not attacked lately, so the tick is asked first.
        /// </summary>
        private bool TryGetAttacker(Entity enemy, ref EnemyDecisionContext context, out Entity attacker)
        {
            var last = context.LastAttackers[enemy];
            attacker = last.Unit;
            return context.Rules.IsAttackRecent(last, context.Tick)
                && context.Living.IsStillAliveInLocationOf(attacker, enemy, last.Tick, context.Fallen);
        }

        /// <summary>
        /// The one question to a target that no taunt makes the enemy follow: it stands inside the enemy's territory, and the enemy can
        /// get at it (CanGetAt).
        /// </summary>
        private bool CanGoFor(Entity enemy, ref EnemyBlob definition, in Territory territory, in UnitBody body, int2 startCell, Entity target, in NavGridView map, ref EnemyDecisionContext context, out bool canWalkTo)
        {
            canWalkTo = false;
            return territory.Contains(context.Transforms[target].Position.xy)
                && CanGetAt(enemy, ref definition, body, startCell, target, map, ref context, out canWalkTo);
        }

        /// <summary>
        /// The enemy can walk to the target or hit it from here (CanHitFromHere, asked second: a line costs a ray). A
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
        /// the basic attack. The line is asked for last, so only a usable one in range casts its ray. One that picks the farthest
        /// needs somebody it covers, whoever the target is.
        /// </summary>
        /// <param name="skillTarget">Whom to use it on: the target, but for a skill that picks the farthest.</param>
        private bool TryPickSkill(Entity enemy, ref EnemyBlob definition, in Territory territory, in UnitBody body, Entity target, in UnitBody targetBody, ref EnemyDecisionContext context, out ContentId skillId, out Entity skillTarget)
        {
            skillTarget = target;
            for (int i = 0; i <= definition.SkillIds.Length; i++)
            {
                skillId = i < definition.SkillIds.Length ? definition.SkillIds[i] : definition.BasicAttackSkillId;
                ref var skill = ref context.Content.Value.Skills[context.Content.Value.FindSkill(skillId)];
                var reach = context.ReachOf(enemy, ref skill);
                if (skill.PicksFarthest)
                {
                    if (context.Usability.Check(enemy, ref skill, default, context.Content, context.Tick) == SkillUseResult.None
                        && TryPickFarthest(enemy, territory, body, reach, ref context, out var farthest))
                    {
                        skillTarget = farthest;
                        return true;
                    }

                    continue;
                }

                if (skill.IsUsedOnEnemies && reach.IsInRange(body, targetBody)
                    && context.Usability.Check(enemy, ref skill, default, context.Content, context.Tick) == SkillUseResult.None
                    && reach.Covers(body, targetBody, context.Line))
                {
                    return true;
                }
            }

            skillId = default;
            return false;
        }

        /// <summary>
        /// The farthest player unit that the reach covers and that stands in the enemy's territory; of equally far ones the one with the
        /// lower PersistentId. A taunted enemy picks its taunter, wherever that one stands, or nobody.
        /// </summary>
        private bool TryPickFarthest(Entity enemy, in Territory territory, in UnitBody body, in SkillReach reach, ref EnemyDecisionContext context, out Entity farthest)
        {
            if (context.Taunts.TryGetTaunter(enemy, out farthest))
            {
                return reach.Covers(body, context.Body(farthest), context.Line);
            }

            context.Sensor.CollectNearestFirst(body, reach.Range, CollisionLayers.Player, enemy, ref context.Sensed);
            context.Sensed.Sort(default(FarthestFirst));
            for (int i = 0; i < context.Sensed.Length; i++)
            {
                farthest = context.Sensed[i].Unit;
                var candidate = context.Body(farthest);
                if (territory.Contains(candidate.Position) && reach.Covers(body, candidate, context.Line))
                {
                    return true;
                }
            }

            farthest = Entity.Null;
            return false;
        }

        private struct FarthestFirst : IComparer<SensedUnit>
        {
            public int Compare(SensedUnit a, SensedUnit b)
            {
                int order = b.Distance.CompareTo(a.Distance);
                return order != 0 ? order : a.Id.CompareTo(b.Id);
            }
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
            public ComponentLookup<LedOut> LedOut;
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
