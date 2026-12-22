using System;
using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>One buff or debuff on a character, as the interface shows it.</summary>
    public readonly struct RosterEffect : IEquatable<RosterEffect>
    {
        public readonly ContentId Id;
        public readonly bool IsDebuff;
        /// <summary>Whole seconds, rounded up: they change once a second, so the roster does too. 0 for an endless one.</summary>
        public readonly int SecondsLeft;

        /// <summary>A toggle's: it lasts while its toggle works (ActiveEffect.Endless).</summary>
        public readonly bool IsEndless;

        /// <summary>Its strength on the unit: a percent of its asset's modifiers and damage per second (ActiveEffect.PowerPercent).</summary>
        public readonly int PowerPercent;

        public RosterEffect(ContentId id, bool isDebuff, int secondsLeft, int powerPercent, bool isEndless)
        {
            Id = id;
            IsDebuff = isDebuff;
            SecondsLeft = secondsLeft;
            PowerPercent = powerPercent;
            IsEndless = isEndless;
        }

        public bool Equals(RosterEffect other)
        {
            return Id == other.Id && IsDebuff == other.IsDebuff && SecondsLeft == other.SecondsLeft && PowerPercent == other.PowerPercent && IsEndless == other.IsEndless;
        }

        public override bool Equals(object? obj)
        {
            return obj is RosterEffect other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Id, IsDebuff, SecondsLeft, PowerPercent, IsEndless);
        }
    }
}
