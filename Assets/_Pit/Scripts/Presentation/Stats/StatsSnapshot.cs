using System;
using Pit.Presentation.Roster;
using Pit.Sim.Stats;

namespace Pit.Presentation.Stats
{
    /// <summary>One character's stats and its settings.</summary>
    public readonly struct StatsSnapshot : IEquatable<StatsSnapshot>
    {
        public readonly RosterCharacter Character;
        /// <summary>Gear and effects counted; the attack speed is its basic attack's (<see cref="StatRules.CalculateBasicAttackSpeed"/>).</summary>
        public readonly ShownStats Stats;
        /// <summary>Below this much of its health, in percent, it heals itself and its allies heal it.</summary>
        public readonly int HealPercent;
        /// <summary>Below this much of its mana, in percent, it drinks a mana potion and skills that restore mana are used on it.</summary>
        public readonly int ManaPercent;
        public readonly float SearchRadius;
        /// <summary>The smallest <see cref="SearchRadius"/> a character can have.</summary>
        public readonly float MinSearchRadius;
        public readonly float MaxSearchRadius;

        /// <summary>It doesn't use its basic attack while its looped attack skills cool down.</summary>
        public readonly bool HoldsBackBasicAttack;

        /// <summary>Under manual control and without an order it attacks enemies nearby.</summary>
        public readonly bool AutoAttacks;

        public StatsSnapshot(in RosterCharacter character, in ShownStats stats, int healPercent, int manaPercent, float searchRadius, float minSearchRadius, float maxSearchRadius, bool holdsBackBasicAttack, bool autoAttacks)
        {
            Character = character;
            Stats = stats;
            HealPercent = healPercent;
            ManaPercent = manaPercent;
            SearchRadius = searchRadius;
            MinSearchRadius = minSearchRadius;
            MaxSearchRadius = maxSearchRadius;
            HoldsBackBasicAttack = holdsBackBasicAttack;
            AutoAttacks = autoAttacks;
        }

        public bool Equals(StatsSnapshot other)
        {
            return Character.Equals(other.Character)
                && Stats.Equals(other.Stats)
                && HealPercent == other.HealPercent
                && ManaPercent == other.ManaPercent
                && SearchRadius == other.SearchRadius
                && MinSearchRadius == other.MinSearchRadius
                && MaxSearchRadius == other.MaxSearchRadius
                && HoldsBackBasicAttack == other.HoldsBackBasicAttack
                && AutoAttacks == other.AutoAttacks;
        }

        public override bool Equals(object? obj)
        {
            return obj is StatsSnapshot other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Character, Stats, HealPercent, ManaPercent, SearchRadius, HoldsBackBasicAttack, AutoAttacks);
        }
    }
}
