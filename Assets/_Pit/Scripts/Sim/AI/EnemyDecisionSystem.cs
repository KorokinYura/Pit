using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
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
    /// Writes intents for living enemies. Target: the nearest living player unit within AggroRange that the enemy can
    /// either hit from where it stands (within the longest range of its enemy-targeted skills) or walk to (connected on
    /// the nav grid). With a target the enemy uses the first enemy-targeted skill in range that it can use now
    /// (SkillUsability; its skills, then the basic attack); in basic attack range with none usable now, or when the
    /// target can't be walked to, it waits in place; otherwise it walks until the target is within basic attack range; a
    /// swinging enemy (Swing enabled) gets no ActionIntent until its swing has landed. Without a target it walks back home.
    /// Every enemy's EnemyTarget is set to its target, or Entity.Null without one, every tick. Enemies are processed
    /// per location in registry order, then by PersistentId, so the result is deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup))]
    [UpdateAfter(typeof(EnemySpawnSystem))]
    public partial struct EnemyDecisionSystem : ISystem
    {
        private EntityQuery _enemies;
        private SkillUsability _usability;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _enemies = SystemAPI.QueryBuilder()
                .WithAll<EnemyUnit, PersistentId, LocalTransform, BodyRadius, HomePosition, SkillCooldown, LocationId>()
                .WithAllRW<EnemyTarget>()
                .WithPresentRW<MoveIntent, ActionIntent>()
                .WithPresent<Swing>()
                .WithDisabled<Dead>()
                .Build();
            _usability = new SkillUsability(ref state);
            state.RequireForUpdate(_enemies);
            state.RequireForUpdate<DecisionRules>();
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
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var context = new EnemyDecisionContext
            {
                Rules = SystemAPI.GetSingleton<DecisionRules>(),
                Tick = SystemAPI.GetSingleton<SimClock>().Tick,
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
                Sensor = new UnitSensor(SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld, SystemAPI.GetSingleton<MovementRules>().SensorMargin, persistentIds, SystemAPI.GetComponentLookup<Dead>(true), radii, transforms),
                Transforms = transforms,
                Radii = radii,
                Usability = _usability,
                MoveIntents = SystemAPI.GetComponentLookup<MoveIntent>(),
                ActionIntents = SystemAPI.GetComponentLookup<ActionIntent>(),
                Swings = SystemAPI.GetComponentLookup<Swing>(true),
                Targets = SystemAPI.GetComponentLookup<EnemyTarget>(),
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
            context.Targets[enemy] = new EnemyTarget { Value = target };
            if (!hasTarget)
            {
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
            float distance = body.EdgeDistanceTo(targetBody);
            if (TryPickSkill(enemy, ref definition, distance, ref context, out var skillId))
            {
                context.MoveIntents.SetComponentEnabled(enemy, false);
                if (!context.Swings.IsComponentEnabled(enemy))
                {
                    context.ActionIntents[enemy] = new ActionIntent { SkillId = skillId, Target = target };
                    context.ActionIntents.SetComponentEnabled(enemy, true);
                }

                return;
            }

            ref var basicAttack = ref context.Content.Value.Skills[context.Content.Value.FindSkill(definition.BasicAttackSkillId)];
            if (distance <= basicAttack.Range || !canWalkTo)
            {
                // In reach with no skill usable now, or a target behind walls that a skill reaches: hold position.
                context.MoveIntents.SetComponentEnabled(enemy, false);
                return;
            }

            // The stop distance is measured to the target's center, so its radius is added to reach its edge.
            context.Move(enemy, targetBody.Position, basicAttack.Range + targetBody.Radius);
        }

        /// <summary>
        /// The nearest player unit within AggroRange that the enemy can hit from here (within its longest enemy-targeted
        /// skill range) or walk to. A target it can't walk to would make movement search the whole grid on every replan
        /// and freeze the enemy, so out of skill range it is ignored. <paramref name="canWalkTo"/> tells which case it is.
        /// </summary>
        private bool TryFindTarget(Entity enemy, ref EnemyBlob definition, in NavGridView map, ref EnemyDecisionContext context, out Entity target, out bool canWalkTo)
        {
            var body = context.Body(enemy);
            float reach = LongestReach(ref definition, ref context);
            var startCell = map.ToCell(body.Position);
            context.Sensor.CollectNearestFirst(body, definition.AggroRange, CollisionLayers.Player, enemy, ref context.Sensed);
            for (int i = 0; i < context.Sensed.Length; i++)
            {
                var candidate = context.Sensed[i];
                canWalkTo = map.AreConnected(startCell, map.ToCell(context.Transforms[candidate.Unit].Position.xy));
                if (canWalkTo || candidate.Distance <= reach)
                {
                    target = candidate.Unit;
                    return true;
                }
            }

            target = Entity.Null;
            canWalkTo = false;
            return false;
        }

        /// <summary>The longest range among the enemy's enemy-targeted skills, the basic attack included.</summary>
        private float LongestReach(ref EnemyBlob definition, ref EnemyDecisionContext context)
        {
            float reach = 0f;
            for (int i = 0; i <= definition.SkillIds.Length; i++)
            {
                var skillId = i < definition.SkillIds.Length ? definition.SkillIds[i] : definition.BasicAttackSkillId;
                ref var skill = ref context.Content.Value.Skills[context.Content.Value.FindSkill(skillId)];
                if (skill.Target == SkillTarget.Enemy)
                {
                    reach = math.max(reach, skill.Range);
                }
            }

            return reach;
        }

        /// <summary>The first skill aimed at enemies whose range covers <paramref name="distance"/> and that the enemy can use now: own skills in order, then the basic attack.</summary>
        private bool TryPickSkill(Entity enemy, ref EnemyBlob definition, float distance, ref EnemyDecisionContext context, out ContentId skillId)
        {
            for (int i = 0; i <= definition.SkillIds.Length; i++)
            {
                skillId = i < definition.SkillIds.Length ? definition.SkillIds[i] : definition.BasicAttackSkillId;
                ref var skill = ref context.Content.Value.Skills[context.Content.Value.FindSkill(skillId)];
                if (skill.Target == SkillTarget.Enemy && distance <= skill.Range
                    && context.Usability.Check(enemy, ref skill, default, context.Content, context.Tick) == SkillUseResult.None)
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
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public SkillUsability Usability;
            public ComponentLookup<MoveIntent> MoveIntents;
            public ComponentLookup<ActionIntent> ActionIntents;
            public ComponentLookup<Swing> Swings;
            public ComponentLookup<EnemyTarget> Targets;
            /// <summary>Scratch list for sensor results, reused by every enemy.</summary>
            public NativeList<SensedUnit> Sensed;

            public UnitBody Body(Entity unit)
            {
                return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
            }

            public void Move(Entity unit, float2 targetPosition, float stopDistance)
            {
                MoveIntents[unit] = new MoveIntent { TargetPosition = targetPosition, StopDistance = stopDistance };
                MoveIntents.SetComponentEnabled(unit, true);
            }
        }
    }
}
