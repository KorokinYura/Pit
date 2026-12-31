using Pit.Sim.Content;

namespace Pit.UI.Quests
{
    /// <summary>One row of a quest's rewards: the gold, an item (its slot shows the item), the character slots or the free hires.</summary>
    public readonly struct QuestRewardRow
    {
        public readonly QuestRewardKind Kind;
        /// <summary>An item row's item; None for the others.</summary>
        public readonly ContentId ItemId;
        public readonly long Amount;

        public QuestRewardRow(QuestRewardKind kind, ContentId itemId, long amount)
        {
            Kind = kind;
            ItemId = itemId;
            Amount = amount;
        }
    }
}
