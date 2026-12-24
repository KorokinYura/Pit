using System.Collections.Generic;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// How often the line from an enemy that shoots to its target opens and closes while the target is in range, by the
    /// simulation's own range and line check from where the two stand after each tick. Characters are not watched: they keep
    /// no target a test could read.
    /// </summary>
    public sealed class ShotLineChanges
    {
        private readonly ContentId _kind;
        private readonly ContentId _shot;
        private readonly Dictionary<Entity, uint> _lastChange = new Dictionary<Entity, uint>();
        private Dictionary<Entity, (Entity Target, bool IsClear)> _inRange = new Dictionary<Entity, (Entity Target, bool IsClear)>();

        /// <param name="kind">The enemies to watch.</param>
        /// <param name="shot">What they shoot.</param>
        public ShotLineChanges(ContentId kind, ContentId shot)
        {
            _kind = kind;
            _shot = shot;
        }

        /// <summary>The enemies in range of their target after a tick, over all ticks.</summary>
        public int InRange { get; private set; }

        /// <summary>Of <see cref="InRange"/>, those without a clear line.</summary>
        public int Blocked { get; private set; }

        /// <summary>From one tick to the next the line opened, the target the same and in range in both.</summary>
        public int Opened { get; private set; }

        /// <summary>As <see cref="Opened"/>, the line closed.</summary>
        public int Closed { get; private set; }

        /// <summary>Of the changes, those within RepathIntervalTicks of the same enemy's last one: a line that flickers.</summary>
        public int Flickers { get; private set; }

        /// <summary>Call it after every tick.</summary>
        public void Look(SimTestWorld sim)
        {
            var entityManager = sim.EntityManager;
            var line = new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
            var combat = sim.GetSingleton<CombatRules>();
            uint interval = (uint)sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            ref var shot = ref content.Skills[content.FindSkill(_shot)];
            // Enableable: None takes only those whose Dead is disabled.
            using var query = entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<EnemyTarget>(), ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<BodyRadius>(), ComponentType.ReadOnly<FinalStats>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var inRange = new Dictionary<Entity, (Entity Target, bool IsClear)>();
            foreach (var enemy in enemies)
            {
                var target = entityManager.GetComponentData<EnemyTarget>(enemy).Value;
                if (entityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId != _kind || !entityManager.HasComponent<LocalTransform>(target))
                {
                    continue;
                }

                var reach = combat.ReachOf(ref shot, 1, entityManager.GetComponentData<FinalStats>(enemy).Value);
                var body = Body(entityManager, enemy);
                var targetBody = Body(entityManager, target);
                if (!reach.IsInRange(body, targetBody))
                {
                    continue;
                }

                bool isClear = reach.Covers(body, targetBody, line);
                InRange++;
                Blocked += isClear ? 0 : 1;
                inRange[enemy] = (target, isClear);
                if (_inRange.TryGetValue(enemy, out var last) && last.Target == target && last.IsClear != isClear)
                {
                    Opened += isClear ? 1 : 0;
                    Closed += isClear ? 0 : 1;
                    Flickers += _lastChange.TryGetValue(enemy, out uint tick) && sim.CurrentTick - tick <= interval ? 1 : 0;
                    _lastChange[enemy] = sim.CurrentTick;
                }
            }

            _inRange = inRange;
        }

        private UnitBody Body(EntityManager entityManager, Entity unit)
        {
            return new UnitBody(entityManager.GetComponentData<LocalTransform>(unit).Position.xy, entityManager.GetComponentData<BodyRadius>(unit).Value);
        }
    }
}
