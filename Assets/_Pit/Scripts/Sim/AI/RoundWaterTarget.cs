using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The target an enemy goes round deep water after, and the last tick in which it held that one by the ordinary rules (its
    /// taunter, one in its aggro range or its attacker) with the water on the straight line between them. The way to a bridge or
    /// a ford may lead it out of its aggro range or take longer than RetaliationTicks, so EnemyDecisionSystem, the only one that
    /// writes and reads this, keeps the target for DecisionRules.WaterChaseTicks from that tick. It may have died, left the
    /// location or been destroyed since, so it is asked for only after LivingUnits.IsStillAliveInLocationOf. Not saved, as no
    /// enemy is.
    /// </summary>
    public struct RoundWaterTarget : IComponentData
    {
        /// <summary>Entity.Null while there is none.</summary>
        public Entity Unit;
        public uint Tick;
    }
}
