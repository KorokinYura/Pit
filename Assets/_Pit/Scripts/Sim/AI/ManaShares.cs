using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Which of two units is shorter of mana, the one a looped skill that gives mana to an ally goes to (LoopedSkills).
    /// Built in OnUpdate from up-to-date read-only lookups.
    /// </summary>
    public struct ManaShares
    {
        [ReadOnly] private ComponentLookup<Mana> _manas;
        [ReadOnly] private ComponentLookup<FinalStats> _stats;
        [ReadOnly] private ComponentLookup<PersistentId> _persistentIds;

        public ManaShares(ComponentLookup<Mana> manas, ComponentLookup<FinalStats> stats, ComponentLookup<PersistentId> persistentIds)
        {
            _manas = manas;
            _stats = stats;
            _persistentIds = persistentIds;
        }

        /// <summary>Whether the unit's share of its max mana is lower than the other's, or equal with a lower PersistentId; whole points only.</summary>
        public bool IsLower(Entity unit, Entity other)
        {
            // Read in place: the indexer would copy the whole StatBlock.
            long share = (long)_manas[unit].Current * _stats.GetRefRO(other).ValueRO.Value.MaxMana;
            long otherShare = (long)_manas[other].Current * _stats.GetRefRO(unit).ValueRO.Value.MaxMana;
            return share < otherShare || (share == otherShare && _persistentIds[unit].Value < _persistentIds[other].Value);
        }
    }
}
