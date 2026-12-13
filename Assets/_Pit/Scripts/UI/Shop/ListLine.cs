using Pit.Presentation.Items;

namespace Pit.UI.Shop
{
    /// <summary>One line of a shop tab's list: what was listed, as it was seen then, how many, and the price of one.</summary>
    public readonly struct ListLine
    {
        public ListLine(ulong key, in SlotItem seen, int count, long price)
        {
            Key = key;
            Seen = seen;
            Count = count;
            Price = price;
        }

        /// <summary>Buy: the good's ContentId value; Sell: the stash slot; Buyback: the sale's id.</summary>
        public ulong Key { get; }

        /// <summary>The item as the grid showed it when it was listed; the deal names it.</summary>
        public SlotItem Seen { get; }

        public int Count { get; }

        /// <summary>
        /// Buy and Sell: the item's base price of one, an int in the content (the pages cast it back for
        /// <c>EconomyRules</c>'s formulas); Buyback: the sale's whole price, a long. One field for the list's one line type.
        /// </summary>
        public long Price { get; }

        public ListLine WithCount(int count)
        {
            return new ListLine(Key, Seen, count, Price);
        }
    }
}
