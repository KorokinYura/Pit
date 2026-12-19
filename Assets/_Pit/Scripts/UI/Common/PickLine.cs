using Pit.Presentation.Items;

namespace Pit.UI.Common
{
    /// <summary>One line of a pick list: what was listed, as it was seen then, how many, and what it is worth to its page.</summary>
    public readonly struct PickLine
    {
        public PickLine(ulong key, in SlotItem seen, int count, long worth)
        {
            Key = key;
            Seen = seen;
            Count = count;
            Worth = worth;
        }

        /// <summary>The shop's Buy: the good's ContentId value; Sell and Dismantle: the stash slot; Buyback: the sale's id.</summary>
        public ulong Key { get; }

        /// <summary>The item as the grid showed it when it was listed; the deal names it.</summary>
        public SlotItem Seen { get; }

        public int Count { get; }

        /// <summary>
        /// What the line is worth to the page, fixed when it was listed: Buyback the sale's whole price, a long; Dismantle the
        /// crystals one gives. Buy and Sell leave it 0: they price their lines at the current price. One field for the list's
        /// one line type.
        /// </summary>
        public long Worth { get; }

        public PickLine WithCount(int count)
        {
            return new PickLine(Key, Seen, count, Worth);
        }
    }
}
