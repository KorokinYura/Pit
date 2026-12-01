using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>Request to deal <see cref="Amount"/> damage to <see cref="Target"/>, credited to <see cref="Source"/>.</summary>
    public struct DamageRequest : IComponentData
    {
        public Entity Target;
        public Entity Source;
        public int Amount;
    }

    /// <summary>Event (with SimEvent) created when a unit's health reaches 0; the kill is credited to <see cref="Killer"/>.</summary>
    public struct UnitDiedEvent : IComponentData
    {
        public Entity Victim;
        public Entity Killer;
        public int LocationIndex;
        /// <summary>World position at the moment of death.</summary>
        public float2 Position;
    }
}
