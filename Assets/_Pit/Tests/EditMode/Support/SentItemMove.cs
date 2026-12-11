using System;
using Pit.Sim.Content;
using Pit.Sim.Items;

namespace Pit.Tests.Support
{
    /// <summary>One item move a <see cref="RecordingItemSender"/> wrote down; always of the whole stack.</summary>
    public readonly struct SentItemMove : IEquatable<SentItemMove>
    {
        public readonly ItemContainerRef From;
        public readonly int FromSlot;
        public readonly ContentId ItemId;
        public readonly ItemContainerRef To;
        public readonly int ToSlot;

        public SentItemMove(ItemContainerRef from, int fromSlot, ContentId itemId, ItemContainerRef to, int toSlot)
        {
            From = from;
            FromSlot = fromSlot;
            ItemId = itemId;
            To = to;
            ToSlot = toSlot;
        }

        public bool Equals(SentItemMove other)
        {
            return From.Equals(other.From) && FromSlot == other.FromSlot && ItemId == other.ItemId && To.Equals(other.To) && ToSlot == other.ToSlot;
        }

        public override string ToString()
        {
            return $"{From.Owner} {From.Kind} {FromSlot} -> {To.Owner} {To.Kind} {ToSlot}";
        }
    }
}
