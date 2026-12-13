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
        /// <summary>A broken item's crystals that went into the bag, and into the stash; 0 and 0 when not known.</summary>
        public readonly int BagCrystals;
        public readonly int StashCrystals;

        public EnhancementLine(EnhancementLineKind kind, int level = 0)
        {
            Kind = kind;
            Level = level;
            Reason = null;
            BagCrystals = 0;
            StashCrystals = 0;
        }

        public EnhancementLine(string reason)
        {
            Kind = EnhancementLineKind.Refused;
            Level = 0;
            Reason = reason;
            BagCrystals = 0;
            StashCrystals = 0;
        }

        /// <summary>A broken item, with where its crystals went.</summary>
        public EnhancementLine(int bagCrystals, int stashCrystals)
        {
            Kind = EnhancementLineKind.Broken;
            Level = 0;
            Reason = null;
            BagCrystals = bagCrystals;
            StashCrystals = stashCrystals;
        }

        public bool Equals(EnhancementLine other)
        {
            return Kind == other.Kind && Level == other.Level && Reason == other.Reason && BagCrystals == other.BagCrystals && StashCrystals == other.StashCrystals;
        }

        public override bool Equals(object? obj)
        {
            return obj is EnhancementLine other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Kind, Level, Reason, BagCrystals, StashCrystals);
        }
    }
}
