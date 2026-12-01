using Pit.Sim.Content;
using Pit.Sim.Core;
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
    /// Writes intents for living enemies. Target: the nearest living player unit within AggroRange. With a target the
    /// enemy uses the first ready enemy-targeted skill in range (its skills, then the basic attack); if only cooldowns
    /// stand in the way it waits in place; otherwise it walks until the target is within basic attack range.
    /// Without a target it walks back home. Enemies are processed by PersistentId, so the result is deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup))]
    [UpdateAfter(typeof(EnemySpawnSystem))]
    public partial struct EnemyDecisionSystem : ISystem
    {
        private EntityQuery _enemies;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _enemies = SystemAPI.QueryBuilder()
                .WithAll<EnemyUnit, PersistentId, LocalTransform, BodyRadius, HomePosition, SkillCooldown>()
                .WithPresentRW<MoveIntent, ActionIntent>()
                .WithDisabled<Dead>()
                .Build();
            state.RequireForUpdate(_enemies);
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies and of the previous tick's physics world.
            state.CompleteDependency();
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var radii = SystemAPI.GetComponentLookup<BodyRadius>(true);
            var context = new DecisionContext
            {
                Rules = SystemAPI.GetSingleton<DecisionRules>(),
                Tick = SystemAPI.GetSingleton<SimClock>().Tick,
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
                Sensor = new UnitSensor(SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld, persistentIds, SystemAPI.GetComponentLookup<Dead>(true), radii, transforms),
                Transforms = transforms,
                Radii = radii,
                Cooldowns = SystemAPI.GetBufferLookup<SkillCooldown>(true),
                MoveIntents = SystemAPI.GetComponentLookup<MoveIntent>(),
                ActionIntents = SystemAPI.GetComponentLookup<ActionIntent>(),
            };

            var enemies = _enemies.ToEntityArray(Allocator.Temp);
            enemies.Sort(new PersistentIdComparer(persistentIds));
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemy = enemies[i];
                ref var definition = ref context.Content.Value.Enemies[context.Content.Value.FindEnemy(SystemAPI.GetComponent<EnemyUnit>(enemy).DefinitionId)];
                Decide(enemy, ref definition, SystemAPI.GetComponent<HomePosition>(enemy).Value, ref context);
            }

            enemies.Dispose();
        }

        private void Decide(Entity enemy, ref EnemyBlob definition, float2 home, ref DecisionContext context)
        {
            var body = context.Body(enemy);
            if (!context.Sensor.TryFindNearest(body, definition.AggroRange, CollisionLayers.Player, enemy, out var target))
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
                context.ActionIntents[enemy] = new ActionIntent { SkillId = skillId, Target = target };
                context.ActionIntents.SetComponentEnabled(enemy, true);
                return;
            }

            ref var basicAttack = ref context.Content.Value.Skills[context.Content.Value.FindSkill(definition.BasicAttackSkillId)];
            if (distance <= basicAttack.Range)
            {
                // In reach, only cooldowns are pending: hold position.
                context.MoveIntents.SetComponentEnabled(enemy, false);
                return;
            }

            // The stop distance is measured to the target's center, so its radius is added to reach its edge.
            context.Move(enemy, targetBody.Position, basicAttack.Range + targetBody.Radius);
        }

        /// <summary>The first ready skill aimed at enemies whose range covers <paramref name="distance"/>: own skills in order, then the basic attack.</summary>
        private bool TryPickSkill(Entity enemy, ref EnemyBlob definition, float distance, ref DecisionContext context, out ContentId skillId)
        {
            var cooldowns = new SkillCooldownEditor(context.Cooldowns[enemy]);
            for (int i = 0; i <= definition.SkillIds.Length; i++)
            {
                skillId = i < definition.SkillIds.Length ? definition.SkillIds[i] : definition.BasicAttackSkillId;
                ref var skill = ref context.Content.Value.Skills[context.Content.Value.FindSkill(skillId)];
                if (skill.Target == SkillTarget.Enemy && distance <= skill.Range && cooldowns.IsReady(skillId, context.Tick))
                {
                    return true;
                }
            }

            skillId = default;
            return false;
        }

        /// <summary>Per-update values and lookups shared by every enemy decided this tick.</summary>
        private struct DecisionContext
        {
            public DecisionRules Rules;
            public uint Tick;
            public BlobAssetReference<ContentBlob> Content;
            public UnitSensor Sensor;
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public BufferLookup<SkillCooldown> Cooldowns;
            public ComponentLookup<MoveIntent> MoveIntents;
            public ComponentLookup<ActionIntent> ActionIntents;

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
