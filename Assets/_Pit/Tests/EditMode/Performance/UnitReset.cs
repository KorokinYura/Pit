using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// Gives a unit its place in a measurement: makes it an enemy's home, once, and puts the unit back there at the start of a round as
    /// if it had just come into its location: healthy, on no way, after nobody.
    /// </summary>
    public sealed class UnitReset
    {
        /// <summary>So much health that nobody dies in a measurement.</summary>
        public const int SturdyHp = 1_000_000;
        private readonly SimTestWorld _sim;

        public UnitReset(SimTestWorld sim)
        {
            _sim = sim;
        }

        /// <summary>Makes a place of the measurement the enemy's home, so that its Territory lies round it and not round its spawn cell.</summary>
        public void Settle(Entity enemy, float2 place)
        {
            var origin = _sim.EntityManager.GetComponentData<LocalTransform>(enemy).Position.xy - _sim.LocalPosition(enemy);
            _sim.EntityManager.SetComponentData(enemy, new HomePosition { Value = origin + place });
        }

        public void PutBack(Entity unit, float2 place)
        {
            var entities = _sim.EntityManager;
            _sim.Teleport(unit, place);
            entities.SetHealth(unit, SturdyHp);
            entities.SetComponentData(unit, default(ChasedTarget));
            entities.SetComponentData(unit, default(ChosenStand));
            entities.SetComponentData(unit, default(PathState));
            entities.GetBuffer<PathWaypoint>(unit).Clear();
            entities.SetComponentEnabled<MoveIntent>(unit, false);
            entities.SetComponentEnabled<ActionIntent>(unit, false);
            entities.SetComponentEnabled<Swing>(unit, false);
            if (entities.HasComponent<EnemyTarget>(unit))
            {
                entities.SetComponentData(unit, default(EnemyTarget));
            }

            if (entities.HasComponent<DroppedTarget>(unit))
            {
                entities.SetComponentData(unit, default(DroppedTarget));
            }
        }
    }
}
