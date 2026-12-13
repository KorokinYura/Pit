namespace Pit.UI.Shop
{
    /// <summary>What a row's button tooltip is about.</summary>
    public enum RowTipKind
    {
        None = 0,
        /// <summary>A Shift+click buys a whole stack.</summary>
        BuyStack = 1,
        /// <summary>A Shift+click sells the whole stack.</summary>
        SellStack = 2,
        /// <summary>Off: the item is locked.</summary>
        Locked = 3,
        /// <summary>Off: the shop doesn't buy the item.</summary>
        NotBought = 4,
    }
}
