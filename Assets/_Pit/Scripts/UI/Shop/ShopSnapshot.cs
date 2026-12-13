using System.Collections.Generic;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Economy;

namespace Pit.UI.Shop
{
    /// <summary>
    /// What the shop window shows of the hub's shop: its goods as the Buy tab's lines (a header per rank of the main-slot
    /// gear from the lowest, then "Other"), each item's price facts for the Sell tab, the recent sales newest first and the
    /// economy's rules. <see cref="ShopReader"/> fills it in place.
    /// </summary>
    public sealed class ShopSnapshot
    {
        private readonly List<ShopLine> _goods = new List<ShopLine>();
        private readonly Dictionary<ContentId, ItemPrice> _prices = new Dictionary<ContentId, ItemPrice>();
        private readonly List<Sale> _sales = new List<Sale>();

        /// <summary>The shop's id, which a buy names; none while the hub names no shop.</summary>
        public ContentId ShopId { get; internal set; }

        /// <summary>The Buy tab's lines, headers included.</summary>
        public IReadOnlyList<ShopLine> Goods => _goods;

        /// <summary>The recent sales that can be bought back, newest first.</summary>
        public IReadOnlyList<Sale> Sales => _sales;

        public EconomyRules Rules { get; internal set; }

        /// <summary>An item's base price and whether the shop buys it; false for an item the content doesn't have.</summary>
        public bool TryGetPrice(ContentId item, out ItemPrice price)
        {
            return _prices.TryGetValue(item, out price);
        }

        internal void ClearGoods()
        {
            _goods.Clear();
            _prices.Clear();
        }

        internal void AddLine(in ShopLine line)
        {
            _goods.Add(line);
        }

        internal void AddPrice(ContentId item, in ItemPrice price)
        {
            _prices[item] = price;
        }

        /// <summary>Returns whether it differs from before.</summary>
        internal bool SetSale(int index, in Sale sale)
        {
            if (index == _sales.Count)
            {
                _sales.Add(sale);
                return true;
            }

            if (_sales[index].Equals(sale))
            {
                return false;
            }

            _sales[index] = sale;
            return true;
        }

        /// <summary>How many sales there are; returns whether that removed any.</summary>
        internal bool EndSalesAt(int count)
        {
            if (_sales.Count <= count)
            {
                return false;
            }

            _sales.RemoveRange(count, _sales.Count - count);
            return true;
        }
    }
}
