using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Navigation;
using Unity.Mathematics;

namespace Pit.Sim.Loot
{
    /// <summary>
    /// Lays the drops of one death on the ground: each scattered around the victim, or on the victim's spot when the scatter
    /// would land where the victim's region doesn't reach.
    /// </summary>
    public struct DeathDrops
    {
        private readonly UnitDiedEvent _death;
        private readonly NavGridView _map;
        private readonly float _scatter;
        private readonly uint _despawnTick;
        private GroundItemFactory _groundItems;

        public DeathDrops(UnitDiedEvent death, NavGridView map, float scatter, uint despawnTick, GroundItemFactory groundItems)
        {
            _death = death;
            _map = map;
            _scatter = scatter;
            _despawnTick = despawnTick;
            _groundItems = groundItems;
        }

        public void Drop(ContentId itemId, int count, ref SimRandom random, ref PersistentIdAllocator persistentIds)
        {
            var position = _death.Position + random.Value.NextFloat2(-_scatter, _scatter);
            if (!_map.AreConnected(_map.ToCell(_death.Position), _map.ToCell(position)))
            {
                position = _death.Position;
            }

            _groundItems.Create(itemId, count, _death.LocationIndex, position, persistentIds.Allocate(), _despawnTick);
        }
    }
}
