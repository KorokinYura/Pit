using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Movement
{
    /// <summary>
    /// A knockback in progress (enabled): UnitMovementSystem moves the unit by it instead of its own way, up to and including
    /// EndTick, then disables it. Whoever has it starts nothing new (BusyUnits).
    /// </summary>
    public struct Push : IComponentData, IEnableableComponent
    {
        /// <summary>World units per second.</summary>
        public float2 Velocity;
        /// <summary>The last tick whose movement step it sets.</summary>
        public uint EndTick;
    }
}
