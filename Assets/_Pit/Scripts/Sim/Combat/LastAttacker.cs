using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// The unit of the other side whose damage an enemy took last, and the tick it took it in; on enemies only, written by
    /// ApplyDamageSystem and read by EnemyDecisionSystem, which goes for it for DecisionRules.RetaliationTicks. Damage
    /// without a source leaves it as it is. The unit may have died, left the location or been destroyed since, so it is
    /// asked for only after LivingUnits.IsStillAliveInLocationOf. Not saved, as no enemy is.
    /// </summary>
    public struct LastAttacker : IComponentData
    {
        /// <summary>Entity.Null while nobody has hit the enemy.</summary>
        public Entity Unit;
        public uint Tick;
    }
}
