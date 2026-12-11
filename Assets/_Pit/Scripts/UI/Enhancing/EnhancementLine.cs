using System;

namespace Pit.UI.Enhancing
{
    /// <summary>The enhancement window's result line: how the last attempt ended, or why something can't be done. The default value is none.</summary>
    public readonly struct EnhancementLine : IEquatable<EnhancementLine>
    {
        public readonly EnhancementLineKind Kind;
        /// <summary>The level an attempt raised the item to.</summary>
        public readonly int Level;
        /// <summary>Why something can't be done.</summary>
        public readonly string? Reason;

        public EnhancementLine(EnhancementLineKind kind, int level = 0)
        {
            Kind = kind;
            Level = level;
            Reason = null;
        }

        public EnhancementLine(string reason)
        {
            Kind = EnhancementLineKind.Refused;
            Level = 0;
            Reason = reason;
        }

        public bool Equals(EnhancementLine other)
        {
            return Kind == other.Kind && Level == other.Level && Reason == other.Reason;
        }

        public override bool Equals(object? obj)
        {
            return obj is EnhancementLine other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Kind, Level, Reason);
        }
    }
}
