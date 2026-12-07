using Pit.Sim.Content;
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

    /// <summary>
    /// A unit's attack or skill between its start and its impact: enabled when the skill is used (its cooldown starts
    /// then) and disabled once SkillImpactSystem has landed it at <see cref="ImpactTick"/>, or when a manual move order
    /// cancels it. While it is enabled the unit stands still and starts nothing new. Every unit has one (UnitFactory); it
    /// leaves with the unit, so a swing never lands after death or recall, and it is not saved.
    /// </summary>
    public struct Swing : IComponentData, IEnableableComponent
    {
        public ContentId SkillId;
        /// <summary>The chosen target of the intent; Self and Group skills ignore it.</summary>
        public Entity Target;
        /// <summary>The consumable used up at the start; none for a plain skill.</summary>
        public ContentId ItemId;
        public uint StartTick;
        /// <summary>The tick the hit lands in; equal to <see cref="StartTick"/> for an instant skill.</summary>
        public uint ImpactTick;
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
