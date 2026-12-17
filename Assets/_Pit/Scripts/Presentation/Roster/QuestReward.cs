using System;
using Pit.Sim.Content;

namespace Pit.Presentation.Roster
{
    /// <summary>An item a quest gives, as the content blob has it.</summary>
    public readonly struct QuestReward : IEquatable<QuestReward>
    {
        public readonly ContentId ItemId;
        public readonly int Count;

        public QuestReward(ContentId itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }

        public bool Equals(QuestReward other) => ItemId == other.ItemId && Count == other.Count;

        public override bool Equals(object? obj) => obj is QuestReward other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ItemId, Count);
    }
}
