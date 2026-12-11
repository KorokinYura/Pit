using System;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>An enhancement attempt as it was sent.</summary>
    public readonly struct SentEnhancement : IEquatable<SentEnhancement>
    {
        public readonly ItemContainerRef Container;
        public readonly int Slot;
        public readonly ContentId ItemId;
        public readonly Entity Instance;
        public readonly ItemContainerRef ScrollContainer;
        public readonly int ScrollSlot;
        public readonly ContentId ScrollItemId;

        public SentEnhancement(ItemContainerRef container, int slot, ContentId itemId, Entity instance, ItemContainerRef scrollContainer, int scrollSlot, ContentId scrollItemId)
        {
            Container = container;
            Slot = slot;
            ItemId = itemId;
            Instance = instance;
            ScrollContainer = scrollContainer;
            ScrollSlot = scrollSlot;
            ScrollItemId = scrollItemId;
        }

        /// <summary>The request the simulation gets for it.</summary>
        public EnhanceItemRequest Request => new EnhanceItemRequest { Container = Container, Slot = Slot, ItemId = ItemId, Instance = Instance, ScrollContainer = ScrollContainer, ScrollSlot = ScrollSlot, ScrollItemId = ScrollItemId };

        public bool Equals(SentEnhancement other)
        {
            return Container.Equals(other.Container) && Slot == other.Slot && ItemId == other.ItemId && Instance == other.Instance
                && ScrollContainer.Equals(other.ScrollContainer) && ScrollSlot == other.ScrollSlot && ScrollItemId == other.ScrollItemId;
        }

        public override bool Equals(object? obj)
        {
            return obj is SentEnhancement other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Container, Slot, ItemId, Instance, ScrollContainer, ScrollSlot, ScrollItemId);
        }

        public override string ToString()
        {
            return $"{ItemId} in {Container.Kind} {Slot} ({Instance}) with {ScrollItemId} in {ScrollSlot}";
        }
    }
}
