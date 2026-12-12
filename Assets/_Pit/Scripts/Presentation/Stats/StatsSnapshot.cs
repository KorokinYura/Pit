using System;
using Pit.Presentation.Roster;
using Pit.Sim.Stats;

namespace Pit.Presentation.Stats
{
    /// <summary>One character's stats and the two settings of its autobattle.</summary>
    public readonly struct StatsSnapshot : IEquatable<StatsSnapshot>
    {
        public readonly RosterCharacter Character;
        public readonly StatBlock Stats;
        /// <summary>Below this much of its health, in percent, it heals itself and its allies heal it.</summary>
        public readonly int HealPercent;
        public readonly float SearchRadius;
        /// <summary>The smallest <see cref="SearchRadius"/> a character can have.</summary>
        public readonly float MinSearchRadius;
        public readonly float MaxSearchRadius;

        public StatsSnapshot(in RosterCharacter character, in StatBlock stats, int healPercent, float searchRadius, float minSearchRadius, float maxSearchRadius)
        {
            Character = character;
            Stats = stats;
            HealPercent = healPercent;
            SearchRadius = searchRadius;
            MinSearchRadius = minSearchRadius;
            MaxSearchRadius = maxSearchRadius;
        }

        public bool Equals(StatsSnapshot other)
        {
            return Character.Equals(other.Character)
                && Stats.Equals(other.Stats)
                && HealPercent == other.HealPercent
                && SearchRadius == other.SearchRadius
                && MinSearchRadius == other.MinSearchRadius
                && MaxSearchRadius == other.MaxSearchRadius;
        }

        public override bool Equals(object? obj)
        {
            return obj is StatsSnapshot other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Character, Stats, HealPercent, SearchRadius);
        }
    }
}
