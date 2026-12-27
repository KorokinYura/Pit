using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// The unit of the other side that attacked an enemy last, or one of its clan near it (CallForHelpSystem), and the tick it did
    /// it in; on enemies only, written through AttackMemory and read by EnemyDecisionSystem: for DecisionRules.RetaliationTicks
    /// the enemy goes for it, and a passive one is angry. An attack without a source leaves it as it is. The unit may have died,
    /// left the location or been destroyed since, so it is asked for only after LivingUnits.IsStillAliveInLocationOf. Not saved,
    /// as no enemy is.
    /// </summary>
    public struct LastAttacker : IComponentData
    {
        /// <summary>Entity.Null while nobody has attacked the enemy.</summary>
        public Entity Unit;
        public uint Tick;
    }
}
