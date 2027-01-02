using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// When a blow or a shot last hit a character, a parried one too (damage over time is none); on characters' units only, written by
    /// ApplyDamageSystem, cleared by a passage to another location (UnitFactory.MoveUnit) and read by the interface: no rule
    /// reads it. Unlike a HitEvent it outlives its tick, so a frame that ran several ticks misses none. It leaves with the unit
    /// and is not saved.
    /// </summary>
    public struct LastBlow : IComponentData
    {
        /// <summary>0 while nothing has.</summary>
        public uint Tick;
    }
}
