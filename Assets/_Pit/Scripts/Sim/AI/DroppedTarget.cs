using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// What a character on autobattle dropped because its path there failed: enemies (Yura, 2026-12-08) and dead members of its
    /// group it walked to, to raise them (RaiseTargets); or because its walk there was held up while it had somebody to attack: such
    /// members and items on the ground, an item also when no way to it was found. Autobattle does not walk to one again before its
    /// <see cref="DroppedEntry.RetryTick"/> (DecisionRules.UnreachableRetryTicks after the drop, HeldUpRetryTicks for a walk held up and for an item); an enemy its attack reach
    /// (AutobattleTargets) covers from where it stands, or a body in range, counts all the same. At most <see cref="Capacity"/>;
    /// a drop when full replaces the entry with the smallest RetryTick. A unit component of characters
    /// (UnitFactory), so it leaves with the unit; not saved.
    /// </summary>
    public struct DroppedTarget : IComponentData
    {
        public const int Capacity = 4;

        public FixedList64Bytes<DroppedEntry> Entries;

        /// <summary>
        /// Set when a drop pushed out an entry still waiting for its RetryTick (more unreachable targets than
        /// <see cref="Capacity"/>): the failed search's RepathTick. While the last search failed and this tick has not come,
        /// autobattle starts no walk toward a new target, so cycling through the unreachable ones costs at most one
        /// failed search per MovementRules.RepathIntervalTicks (coordinator's ruling F0, 2026-12-08).
        /// </summary>
        public uint HoldTick;
    }

    public struct DroppedEntry
    {
        /// <summary>The enemy, the dead member (the character, not its body) or the item, which may be gone since.</summary>
        public Entity Target;
        public uint RetryTick;
    }
}
