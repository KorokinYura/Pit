using System;
using Pit.Presentation.Items;

namespace Pit.UI.Enhancing
{
    /// <summary>A stack of scrolls in the character's bag that the window offers.</summary>
    public readonly struct OfferedScroll : IEquatable<OfferedScroll>
    {
        /// <summary>The bag's slot it is in.</summary>
        public readonly int Slot;
        public readonly SlotItem Item;

        public OfferedScroll(int slot, in SlotItem item)
        {
            Slot = slot;
            Item = item;
        }

        public bool Equals(OfferedScroll other)
        {
            return Slot == other.Slot && Item.Equals(other.Item);
        }

        public override bool Equals(object? obj)
        {
            return obj is OfferedScroll other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Slot, Item);
        }
    }
}
