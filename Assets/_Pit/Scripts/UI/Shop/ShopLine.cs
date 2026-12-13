using Pit.Sim.Content;

namespace Pit.UI.Shop
{
    /// <summary>One line of the Buy tab: a group's header (a rank, or the rest), or one of the goods with its base price.</summary>
    public readonly struct ShopLine
    {
        /// <summary>The rank of the group "Other" sorts under: after every rank.</summary>
        public const int OtherRank = int.MaxValue;

        /// <summary>The header of a rank's group, or of <see cref="OtherRank"/>'s.</summary>
        public ShopLine(int rank)
        {
            IsHeader = true;
            Rank = rank;
            Item = default;
            Price = 0;
            StackSize = 0;
        }

        public ShopLine(ContentId item, int price, int stackSize)
        {
            IsHeader = false;
            Rank = 0;
            Item = item;
            Price = price;
            StackSize = stackSize;
        }

        public bool IsHeader { get; }

        /// <summary>A header's rank; <see cref="OtherRank"/> for the group of items without one.</summary>
        public int Rank { get; }

        public bool IsOther => Rank == OtherRank;

        public ContentId Item { get; }

        /// <summary>The item's base price, from the simulation's content.</summary>
        public int Price { get; }

        /// <summary>How many make a stack (the item's MaxStack): a Shift+click buys that many.</summary>
        public int StackSize { get; }
    }
}
