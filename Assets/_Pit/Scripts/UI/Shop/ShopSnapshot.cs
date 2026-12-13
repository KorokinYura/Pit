using System.Collections.Generic;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Economy;

namespace Pit.UI.Shop
{
    /// <summary>
    /// What the shop window shows of the hub's shop: its goods (the main-slot gear by rank from the lowest, then the rest),
    /// each item's price facts for the Sell tab, the recent sales newest first, the economy's rules and the deals' kept
    /// answers. <see cref="ShopReader"/> fills it in place.
    /// </summary>
    public sealed class ShopSnapshot
    {
        private readonly List<ShopGood> _goods = new List<ShopGood>();
        private readonly HashSet<ContentId> _sold = new HashSet<ContentId>();
        private readonly Dictionary<ContentId, ItemPrice> _prices = new Dictionary<ContentId, ItemPrice>();
        private readonly List<Sale> _sales = new List<Sale>();

        /// <summary>The shop's id, which a buy names; none while the hub names no shop.</summary>
        public ContentId ShopId { get; internal set; }

        /// <summary>The Buy tab's goods, in its order.</summary>
        public IReadOnlyList<ShopGood> Goods => _goods;

        /// <summary>The recent sales that can be bought back, newest first.</summary>
        public IReadOnlyList<Sale> Sales => _sales;

        public EconomyRules Rules { get; internal set; }

        /// <summary>The newest deals' answers, read every frame; they change no version.</summary>
        public ShopDealAnswers Answers { get; internal set; }

        /// <summary>Whether the shop sells an item now.</summary>
        public bool Sells(ContentId item)
        {
            return _sold.Contains(item);
        }

        /// <summary>An item's base price and whether the shop buys it; false for an item the content doesn't have.</summary>
        public bool TryGetPrice(ContentId item, out ItemPrice price)
        {
            return _prices.TryGetValue(item, out price);
        }

        internal void ClearGoods()
        {
            _goods.Clear();
            _sold.Clear();
            _prices.Clear();
        }

        internal void AddGood(in ShopGood good)
        {
            _goods.Add(good);
            _sold.Add(good.Item);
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
