using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="IItemCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingItemSender : IItemCommandSender
    {
        public List<SentItemMove> Moves { get; } = new List<SentItemMove>();

        public List<(ItemContainerRef Container, int Slot, ContentId ItemId, bool IsLocked)> Locks { get; } = new List<(ItemContainerRef Container, int Slot, ContentId ItemId, bool IsLocked)>();

        public List<Entity> Unloads { get; } = new List<Entity>();

        public List<SentEnhancement> Enhancements { get; } = new List<SentEnhancement>();

        public List<(ItemContainerRef Container, int Slot, ContentId ItemId)> LearnedRecipes { get; } = new List<(ItemContainerRef Container, int Slot, ContentId ItemId)>();

        /// <summary>The lines of each dismantle deal sent, in order.</summary>
        public List<DismantleRequestLine[]> Dismantles { get; } = new List<DismantleRequestLine[]>();

        public void MoveItem(ItemContainerRef from, int fromSlot, ContentId itemId, ItemContainerRef to, int toSlot, int count)
        {
            Assert.That(count, Is.Zero, "the whole stack");
            Moves.Add(new SentItemMove(from, fromSlot, itemId, to, toSlot));
        }

        public void SetLock(ItemContainerRef container, int slot, ContentId itemId, bool isLocked)
        {
            Locks.Add((container, slot, itemId, isLocked));
        }

        public void Unload(Entity character)
        {
            Unloads.Add(character);
        }

        public void EnhanceItem(ItemContainerRef container, int slot, ContentId itemId, Entity instance, ItemContainerRef scrollContainer, int scrollSlot, ContentId scrollItemId)
        {
            Enhancements.Add(new SentEnhancement(container, slot, itemId, instance, scrollContainer, scrollSlot, scrollItemId));
        }

        public void LearnRecipe(ItemContainerRef container, int slot, ContentId itemId)
        {
            LearnedRecipes.Add((container, slot, itemId));
        }

        /// <summary>Returns the deal's number, counted from 1.</summary>
        public ulong Dismantle(IReadOnlyList<DismantleRequestLine> lines)
        {
            Dismantles.Add(lines.ToArray());
            return (ulong)Dismantles.Count;
        }
    }
}
