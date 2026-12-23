using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Which of two units is the more wounded, the one an ally skill goes to: shared by a use by hand (HandUseTarget) and by a
    /// looped heal (LoopedSkills). Built in OnUpdate from up-to-date read-only lookups.
    /// </summary>
    public struct HealthShares
    {
        [ReadOnly] private ComponentLookup<Health> _healths;
        [ReadOnly] private ComponentLookup<FinalStats> _stats;
        [ReadOnly] private ComponentLookup<PersistentId> _persistentIds;

        public HealthShares(ComponentLookup<Health> healths, ComponentLookup<FinalStats> stats, ComponentLookup<PersistentId> persistentIds)
        {
            _healths = healths;
            _stats = stats;
            _persistentIds = persistentIds;
        }

        /// <summary>Whether the unit's share of its max health is lower than the other's, or equal with a lower PersistentId; integers only.</summary>
        public bool IsLower(Entity unit, Entity other)
        {
            // Read in place: the indexer would copy the whole StatBlock.
            long share = (long)_healths[unit].Current * _stats.GetRefRO(other).ValueRO.Value.MaxHp;
            long otherShare = (long)_healths[other].Current * _stats.GetRefRO(unit).ValueRO.Value.MaxHp;
            return share < otherShare || (share == otherShare && _persistentIds[unit].Value < _persistentIds[other].Value);
        }
    }
}
