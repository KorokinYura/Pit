using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>
    /// A character's mana while it is a unit in a location (UnitFactory adds it with the player's unit set, full, and removes
    /// it with that set); a character in the hub and an enemy have none. The maximum is a stat (StatType.MaxMana).
    /// </summary>
    public struct Mana : IComponentData
    {
        /// <summary>The words of a refusal for too little mana: said for a slot used by hand, and by the bottom bar when an aiming ends for it.</summary>
        public const string NotEnough = "Not enough mana.";

        public int Current;
        /// <summary>Hundredths of a point on top of <see cref="Current"/>, 0…99; 0 when it is empty or full.</summary>
        public int Fraction;
    }

    /// <summary>
    /// The hundredths of a point (0…99) a character's health regeneration keeps for its next step; it comes and goes with
    /// <see cref="Mana"/>.
    /// </summary>
    public struct HealthRegen : IComponentData
    {
        public int Fraction;
    }
}
