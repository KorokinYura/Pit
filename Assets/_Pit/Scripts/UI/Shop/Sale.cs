using System;
using Pit.Presentation.Items;

namespace Pit.UI.Shop
{
    /// <summary>A recent sale: what went, for how much, and the id a buyback names.</summary>
    public readonly struct Sale : IEquatable<Sale>
    {
        public Sale(ulong saleId, in SlotItem item, long price)
        {
            SaleId = saleId;
            Item = item;
            Price = price;
        }

        public ulong SaleId { get; }

        public SlotItem Item { get; }

        /// <summary>What the sale paid, and buying it back costs.</summary>
        public long Price { get; }

        public bool Equals(Sale other)
        {
            return SaleId == other.SaleId && Item.Equals(other.Item) && Price == other.Price;
        }

        public override bool Equals(object? obj)
        {
            return obj is Sale other && Equals(other);
        }

        public override int GetHashCode()
        {
            return SaleId.GetHashCode();
        }
    }
}
