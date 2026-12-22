using System;
using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>One buff or debuff on a character, as the interface shows it.</summary>
    public readonly struct RosterEffect : IEquatable<RosterEffect>
    {
        public readonly ContentId Id;
        public readonly bool IsDebuff;
        /// <summary>Whole seconds, rounded up: they change once a second, so the roster does too.</summary>
        public readonly int SecondsLeft;

        /// <summary>Its strength on the unit: a percent of its asset's modifiers and damage per second (ActiveEffect.PowerPercent).</summary>
        public readonly int PowerPercent;

        public RosterEffect(ContentId id, bool isDebuff, int secondsLeft, int powerPercent)
        {
            PowerPercent = powerPercent;
            Id = id;
            IsDebuff = isDebuff;
            SecondsLeft = secondsLeft;
        }

        public bool Equals(RosterEffect other)
        {
            return Id == other.Id && IsDebuff == other.IsDebuff && SecondsLeft == other.SecondsLeft && PowerPercent == other.PowerPercent;
        }

        public override bool Equals(object? obj)
        {
            return obj is RosterEffect other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Id, IsDebuff, SecondsLeft, PowerPercent);
        }
    }
}
