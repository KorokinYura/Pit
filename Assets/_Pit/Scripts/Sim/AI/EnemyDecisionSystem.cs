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
    /// none, the nearest living player unit within AggroRange that the enemy can either
    /// walk to (connected on the nav grid) or hit from where it stands (one of its enemy-targeted skills covers it,
    /// SkillReach: in range, and for a shot with a clear line); with none there, the unit that damaged it last (LastAttacker),
    /// at any distance, for DecisionRules.RetaliationTicks after its last hit, while it is alive in the location, has not
    /// fallen since and can be got at in the same way; with none of these, the one it goes round deep water after (RoundWaterTarget),
    /// for DecisionRules.WaterChaseTicks since it last held that one by the rules before with the water between them, until a
    /// skill reaches it. With a target the enemy uses the first enemy-targeted skill that
    /// covers it and that it can use now (SkillUsability; its skills, then the basic attack); when the basic attack covers it
    /// but none is usable now, or the target can't be walked to, it waits in place; otherwise it walks until the basic attack
    /// covers the target, for a shot in range with its line blocked on toward the target; a swinging or pushed enemy
    /// (BusyUnits) gets no ActionIntent until its swing has landed or the push is over. Without a target it walks back home.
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

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _enemies = SystemAPI.QueryBuilder()
                .WithAll<EnemyUnit, PersistentId, LocalTransform, BodyRadius, HomePosition, SkillCooldown, LocationId>()
                .WithAll<LastAttacker>()
                .WithAllRW<EnemyTarget, RoundWaterTarget>()
                .WithPresentRW<MoveIntent, ActionIntent>()
                .WithPresent<Swing>()
                .WithDisabled<Dead>()
                .Build();
            _usability = new SkillUsability(ref state);
            _busy = new BusyUnits(ref state);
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
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies and of the previous tick's physics world.
            state.CompleteDependency();
            _usability.Update(ref state);
            _busy.Update(ref state);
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
                Rules = SystemAPI.GetSingleton<DecisionRules>(),
                Tick = SystemAPI.GetSingleton<SimClock>().Tick,
                Content = content,
                Sensor = new UnitSensor(collisionWorld, SystemAPI.GetSingleton<MovementRules>().SensorMargin, persistentIds, dead, radii, transforms),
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
                RoundWater = SystemAPI.GetComponentLookup<RoundWaterTarget>(),
                Sensed = new NativeList<SensedUnit>(16, Allocator.Temp),
            };

            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var comparer = new PersistentIdComparer(persistentIds);
            for (int index = 0; index < registry.Count; index++)
            {
                var location = locations[registry.GetLocation(index)];
                _enemies.SetSharedComponentFilter(new LocationId { Index = location.Index });
                if (_enemies.IsEmpty)
                {
                    continue;
                }

                var map = new NavGridView(context.Content, location.ContentIndex, location.Origin);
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
            context.Sensed.Dispose();
        }

        private void Decide(Entity enemy, ref EnemyBlob definition, float2 home, in NavGridView map, ref EnemyDecisionContext context)
        {
            var body = context.Body(enemy);
            bool hasTarget = TryFindTarget(enemy, ref definition, map, ref context, out var target, out bool canWalkTo);
            // Without a target of the ordinary rules it goes on round the water after the one it remembers.
            bool isRemembered = !hasTarget && TryFindRemembered(enemy, ref definition, map, ref context, out target, out canWalkTo);
            context.Targets[enemy] = new EnemyTarget { Value = target };
            if (!hasTarget && !isRemembered)
            {
                context.ForgetRoundWater(enemy);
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
                context.ForgetRoundWater(enemy);
                context.MoveIntents.SetComponentEnabled(enemy, false);
                if (!context.Busy.IsBusy(enemy))
                {
                    context.ActionIntents[enemy] = new ActionIntent { SkillId = skillId, Target = target };
                    context.ActionIntents.SetComponentEnabled(enemy, true);
                }

                return;
            }

            ref var basicAttack = ref context.Content.Value.Skills[context.Content.Value.FindSkill(definition.BasicAttackSkillId)];
            var reach = context.ReachOf(enemy, ref basicAttack);
            if (!canWalkTo || reach.Covers(body, targetBody, context.Line))
            {
                // In reach with no skill usable now, or a target it can't walk to that a skill reaches: hold position.
                context.ForgetRoundWater(enemy);
                context.MoveIntents.SetComponentEnabled(enemy, false);
                return;
            }

            context.Move(enemy, targetBody.Position, reach.StopDistanceTo(body, targetBody));
            if (hasTarget)
            {
                RememberRoundWater(enemy, body, target, targetBody, map, ref context);
            }
        }

        /// <summary>
        /// The enemy sets out after a target it holds by the ordinary rules: with deep water on the straight line there it remembers
        /// the target from this tick on; on a clear line it keeps the tick it has for this one and forgets any other.
        /// </summary>
        private void RememberRoundWater(Entity enemy, in UnitBody body, Entity target, in UnitBody targetBody, in NavGridView map, ref EnemyDecisionContext context)
        {
            if (map.IsDeepWaterBetween(body.Position, targetBody.Position))
            {
                context.RoundWater[enemy] = new RoundWaterTarget { Unit = target, Tick = context.Tick };
            }
            else if (context.RoundWater[enemy].Unit != target)
            {
                context.ForgetRoundWater(enemy);
            }
        }

        /// <summary>
        /// The target the enemy goes round deep water after, less than WaterChaseTicks since it last held it across the water, while
        /// it is alive in the enemy's location, has not fallen since that tick and can be got at.
        /// </summary>
        private bool TryFindRemembered(Entity enemy, ref EnemyBlob definition, in NavGridView map, ref EnemyDecisionContext context, out Entity target, out bool canWalkTo)
        {
            var remembered = context.RoundWater[enemy];
            var body = context.Body(enemy);
            target = remembered.Unit;
            if (context.Tick - remembered.Tick < (uint)context.Rules.WaterChaseTicks
                && context.Living.IsStillAliveInLocationOf(target, enemy, remembered.Tick, context.Fallen)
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
        /// it can get at, else its attacker (TryGetAttacker) when it can get at that one.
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

            context.Sensor.CollectNearestFirst(body, definition.AggroRange, CollisionLayers.Player, enemy, ref context.Sensed);
            for (int i = 0; i < context.Sensed.Length; i++)
            {
                target = context.Sensed[i].Unit;
                if (CanGetAt(enemy, ref definition, body, startCell, target, map, ref context, out canWalkTo))
                {
                    return true;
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
        /// The unit that damaged the enemy less than RetaliationTicks ago, while it is alive in the enemy's location and has
        /// not fallen since that hit (one a Rejoin raised is forgotten). Most enemies without a target were not hit lately,
        /// so the tick is asked first.
        /// </summary>
        private bool TryGetAttacker(Entity enemy, ref EnemyDecisionContext context, out Entity attacker)
        {
            var last = context.LastAttackers[enemy];
            attacker = last.Unit;
            return context.Tick - last.Tick < (uint)context.Rules.RetaliationTicks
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
            public ComponentLookup<RoundWaterTarget> RoundWater;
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

            public void ForgetRoundWater(Entity unit)
            {
                if (RoundWater[unit].Unit != Entity.Null)
                {
                    RoundWater[unit] = default;
                }
            }

            public void Move(Entity unit, float2 targetPosition, float stopDistance)
            {
                MoveIntents[unit] = new MoveIntent { TargetPosition = targetPosition, StopDistance = stopDistance };
                MoveIntents.SetComponentEnabled(unit, true);
            }
        }
    }
}
