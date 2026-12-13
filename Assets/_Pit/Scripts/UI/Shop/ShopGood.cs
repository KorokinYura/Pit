using Pit.Sim.Content;

namespace Pit.UI.Shop
{
    /// <summary>One of the shop's goods on the Buy tab: the item, its base price and its stack, and its rank for the tooltip.</summary>
    public readonly struct ShopGood
    {
        public ShopGood(ContentId item, int price, int stackSize, bool hasRank, int rank)
        {
            Item = item;
            Price = price;
            StackSize = stackSize;
            HasRank = hasRank;
            Rank = rank;
        }

        public ContentId Item { get; }

        /// <summary>The item's base price, from the simulation's content.</summary>
        public int Price { get; }

        /// <summary>How many make a stack (the item's MaxStack): a Shift+right click lists that many.</summary>
        public int StackSize { get; }

        /// <summary>Main-slot gear, which the goods are ordered by rank of.</summary>
        public bool HasRank { get; }

        public int Rank { get; }
    }
}
