using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The target a unit goes round something after, and how much farther it follows that one once the ordinary rules hold nobody.
    /// Without any walk left it is only a note of whom the unit set out after, which counts for one tick (ChaseMemory.TryRecall).
    /// Only ChaseMemory reads and writes it, but for the systems that empty it when what it was picked by changes: a
    /// setting (SetSearchRadiusSystem, SetGroupTacticsSystem, SetAutoAttackSystem), the control mode or an order (ManualCommandSystem).
    /// The target may have died, left the location or been destroyed since. Not saved: a loaded unit has set out after nobody yet.
    /// </summary>
    public struct ChasedTarget : IComponentData
    {
        /// <summary>Entity.Null while there is none.</summary>
        public Entity Unit;
        /// <summary>World units the unit may still walk after it while only this holds it; 0 once it has given up, and in a note.</summary>
        public float WalkLeft;
        /// <summary>The last tick the ordinary rules held the target with a long way to it, or with none planned yet: a fall since then ends the chase.</summary>
        public uint RememberedTick;
    }
}
