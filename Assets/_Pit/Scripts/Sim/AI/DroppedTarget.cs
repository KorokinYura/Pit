using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The enemies a character on autobattle dropped because its path to them failed (Yura, 2026-12-08): autobattle does not
    /// pick one again before its <see cref="DroppedEnemy.RetryTick"/> (DecisionRules.UnreachableRetryTicks after the drop),
    /// unless its attack reach (AutobattleTargets) covers it from where it stands. At most <see cref="Capacity"/>;
    /// a drop when full replaces the entry with the smallest RetryTick (the oldest drop). A unit component of characters
    /// (UnitFactory), so it leaves with the unit; not saved.
    /// </summary>
    public struct DroppedTarget : IComponentData
    {
        public const int Capacity = 4;

        public FixedList64Bytes<DroppedEnemy> Enemies;

        /// <summary>
        /// Set when a drop pushed out an enemy still waiting for its RetryTick (more unreachable enemies than
        /// <see cref="Capacity"/>): the failed search's RepathTick. While the last search failed and this tick has not come,
        /// autobattle starts no walk toward a new target, so cycling through the unreachable enemies costs at most one
        /// failed search per MovementRules.RepathIntervalTicks (coordinator's ruling F0, 2026-12-08).
        /// </summary>
        public uint HoldTick;
    }

    public struct DroppedEnemy
    {
        public Entity Enemy;
        public uint RetryTick;
    }
}
