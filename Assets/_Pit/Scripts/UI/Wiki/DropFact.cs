using Pit.Sim.Content;

namespace Pit.UI.Wiki
{
    /// <summary>One entry of an enemy's loot table: a kill drops Min to Max of the item at this chance (0…1).</summary>
    public readonly struct DropFact
    {
        public readonly ContentId ItemId;
        public readonly double Chance;
        public readonly int Min;
        public readonly int Max;

        public DropFact(ContentId itemId, double chance, int min, int max)
        {
            ItemId = itemId;
            Chance = chance;
            Min = min;
            Max = max;
        }
    }
}
