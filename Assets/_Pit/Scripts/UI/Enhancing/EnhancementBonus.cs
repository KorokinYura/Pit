using System;

namespace Pit.UI.Enhancing
{
    /// <summary>What an item gives a stat that its enhancement raises.</summary>
    public readonly struct EnhancementBonus : IEquatable<EnhancementBonus>
    {
        /// <summary>The stat's index in <see cref="UiConfig.StatLines"/>.</summary>
        public readonly int Line;
        /// <summary>A share of the stat, not a number of it.</summary>
        public readonly bool IsPercent;
        /// <summary>At the item's level, its own modifiers included.</summary>
        public readonly int Now;
        /// <summary>One level higher.</summary>
        public readonly int Next;

        public EnhancementBonus(int line, bool isPercent, int now, int next)
        {
            Line = line;
            IsPercent = isPercent;
            Now = now;
            Next = next;
        }

        public bool Equals(EnhancementBonus other)
        {
            return Line == other.Line && IsPercent == other.IsPercent && Now == other.Now && Next == other.Next;
        }

        public override bool Equals(object? obj)
        {
            return obj is EnhancementBonus other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Line, IsPercent, Now, Next);
        }
    }
}
