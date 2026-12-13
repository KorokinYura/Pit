namespace Pit.UI.Shop
{
    /// <summary>The shop window's tabs, in their order from the left.</summary>
    public enum ShopTab
    {
        /// <summary>The shop's goods by rank, then the rest; the window opens on it.</summary>
        Buy = 0,
        /// <summary>The stash's items, searched.</summary>
        Sell = 1,
        /// <summary>The recent sales, newest first.</summary>
        Buyback = 2,
    }
}
