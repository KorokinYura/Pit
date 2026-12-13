using System;

namespace Pit.UI.Shop
{
    /// <summary>What a row's button tooltip says: built only while it is hovered, so a scroll writes no text for it.</summary>
    public readonly struct RowTip : IEquatable<RowTip>
    {
        public RowTip(RowTipKind kind, int count = 0, long gold = 0, bool isShort = false)
        {
            Kind = kind;
            Count = count;
            Gold = gold;
            IsShort = isShort;
        }

        public RowTipKind Kind { get; }

        /// <summary>How many a Shift+click takes.</summary>
        public int Count { get; }

        /// <summary>What they cost or pay.</summary>
        public long Gold { get; }

        /// <summary>The gold is short of what they cost: the tooltip in the warning color.</summary>
        public bool IsShort { get; }

        public bool Equals(RowTip other)
        {
            return Kind == other.Kind && Count == other.Count && Gold == other.Gold && IsShort == other.IsShort;
        }

        public override bool Equals(object? obj)
        {
            return obj is RowTip other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Kind, Count, Gold, IsShort);
        }
    }
}
