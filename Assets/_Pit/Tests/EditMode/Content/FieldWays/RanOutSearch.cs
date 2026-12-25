namespace Pit.Tests.Content.FieldWays
{
    /// <summary>A search for a stand that ran out of its cells, and what the same one finds without a bound.</summary>
    public readonly struct RanOutSearch
    {
        public RanOutSearch(bool hasStand, bool isOnOwnBank, int cells, float way)
        {
            HasStand = hasStand;
            IsOnOwnBank = isOnOwnBank;
            Cells = cells;
            Way = way;
        }

        /// <summary>There was one, nearer than the way left round.</summary>
        public bool HasStand { get; }

        /// <summary>It is on the bank of the stream the searcher is on.</summary>
        public bool IsOnOwnBank { get; }

        /// <summary>What finding it would have cost, rays among them.</summary>
        public int Cells { get; }

        /// <summary>The way there, in tiles.</summary>
        public float Way { get; }
    }
}
