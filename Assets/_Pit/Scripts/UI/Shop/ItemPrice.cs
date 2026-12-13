namespace Pit.UI.Shop
{
    /// <summary>An item's base price and whether a shop buys it, from the simulation's content.</summary>
    public readonly struct ItemPrice
    {
        public ItemPrice(int price, bool isSellable)
        {
            Price = price;
            IsSellable = isSellable;
        }

        public int Price { get; }

        public bool IsSellable { get; }
    }
}
