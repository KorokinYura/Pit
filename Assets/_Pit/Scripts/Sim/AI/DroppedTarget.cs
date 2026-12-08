using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The enemies a character on autobattle dropped because its path to them failed (Yura, 2026-12-08): autobattle does
    /// not pick one again before its <see cref="DroppedEnemy.RetryTick"/> (DecisionRules.UnreachableRetryTicks after the
    /// drop), unless it is within basic attack range. At most <see cref="Capacity"/>; a drop when full replaces the entry
    /// with the smallest RetryTick (the oldest drop). A unit component of characters (UnitFactory), so it leaves with the
    /// unit; not saved.
    /// </summary>
    public struct DroppedTarget : IComponentData
    {
        public const int Capacity = 4;

        public FixedList64Bytes<DroppedEnemy> Enemies;
    }

    public struct DroppedEnemy
    {
        public Entity Enemy;
        public uint RetryTick;
    }
}
