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

        public RosterEffect(ContentId id, bool isDebuff, int secondsLeft)
        {
            Id = id;
            IsDebuff = isDebuff;
            SecondsLeft = secondsLeft;
        }

        public bool Equals(RosterEffect other)
        {
            return Id == other.Id && IsDebuff == other.IsDebuff && SecondsLeft == other.SecondsLeft;
        }

        public override bool Equals(object? obj)
        {
            return obj is RosterEffect other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Id, IsDebuff, SecondsLeft);
        }
    }
}
