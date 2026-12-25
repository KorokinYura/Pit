using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>Puts a unit back at the start of a round as if it had just come into its location: healthy, on no way, after nobody.</summary>
    public sealed class UnitReset
    {
        /// <summary>So much health that nobody dies in a measurement.</summary>
        public const int SturdyHp = 1_000_000;
        private readonly SimTestWorld _sim;

        public UnitReset(SimTestWorld sim)
        {
            _sim = sim;
        }

        public void PutBack(Entity unit, float2 place)
        {
            var entities = _sim.EntityManager;
            _sim.Teleport(unit, place);
            entities.SetComponentData(unit, new Health { Current = SturdyHp });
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
