using System.Collections.Generic;
using System.Text;
using Pit.Commands;
using Pit.Presentation.Items;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The Buy tab: the hub's shop's goods, a right click lists one, Shift+right click a whole stack (one of an item that
    /// doesn't stack). Its lines are the slots the goods will take ([Yura, 2026-12-13]): one per unit of an item that
    /// doesn't stack, a stackable's split at its stack size; a line costs what the simulation would charge for it
    /// now, also after a re-bake changed the price. A good the shop no
    /// longer sells leaves the list. Its left grid shows the goods of the chosen category whose names contain the search
    /// (decisions 21 and 24), in the goods' order: an index list made again only when the goods, the filter or the search
    /// changed, through which every place of the grid is mapped.
    /// </summary>
    public sealed class BuyPage : ShopPage
    {
        private const string NothingForSale = "Nothing for sale.";

        // The deal's lines, refilled for each confirm (the sender copies them).
        private readonly List<BuyRequestLine> _lines = new List<BuyRequestLine>();
        private readonly ItemCategories _categories;
        // The goods shown, as indices into the goods, and what they were made from.
        private readonly List<int> _shown = new List<int>();
        private bool _isShownMade;
        private uint _shownGoodsVersion;
        private uint _shownFilterVersion;

        public BuyPage(ShopView view, ShopReader reader, ShopTips tips, IShopCommandSender sender, int capacity, ItemCategories categories)
            : base(view, reader, tips, sender, capacity)
        {
            _categories = categories;
        }

        public override bool HasFilter => true;

        protected override string SearchText { get; set; } = "";

        public override long Total
        {
            get
            {
                long total = 0;
                var lines = List.Lines;
                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    total += CostOf(line);
                }

                return total;
            }
        }

        public override string ConfirmLabel => "Buy";

        protected override ItemPlace LinePlace => ItemPlace.ShopLine;

        public override bool Read()
        {
            var shop = Reader.Snapshot.Value;
            bool isDropped = false;
            for (int i = List.Lines.Count - 1; i >= 0 && !IsWaiting; i--)
            {
                if (!shop.Sells(List.Lines[i].Seen.Id))
                {
                    List.Drop(i);
                    isDropped = true;
                }
            }

            FindShown();
            return isDropped;
        }

        public override string Pick(int view, bool isWhole)
        {
            var goods = Reader.Snapshot.Value.Goods;
            int place = View.Goods.PlaceOf(view);
            if (IsWaiting || place < 0 || place >= _shown.Count || _shown[place] >= goods.Count)
            {
                return "";
            }

            var good = goods[_shown[place]];
            var item = new SlotItem(good.Item, 1, Entity.Null, 0, false);
            return List.Add(KeyOf(good), item, isWhole ? good.StackSize : 1, 0, good.StackSize) == PickAdd.Full ? ListTexts.Full : "";
        }

        protected override bool CostsGold => true;

        protected override void DrawGoods()
        {
            var data = Reader.Snapshot;
            var goods = data.Value.Goods;
            // Each version only grows, so their sum changes when any did.
            if (View.Goods.Place(_shown.Count, data.Version + List.Version + FilterVersion + View.LooksVersion))
            {
                for (int i = 0; i < View.Goods.ViewCount; i++)
                {
                    int place = View.Goods.PlaceOf(i);
                    if (place >= 0)
                    {
                        View.Goods.ViewAt(i).ShowAt(new SlotItem(goods[_shown[place]].Item, 1, Entity.Null, 0, false), ItemPlace.ShopGood, false);
                    }
                }
            }

            View.DrawEmpty(goods.Count == 0 ? NothingForSale : _shown.Count > 0 ? "" : Search.Length > 0 ? ListTexts.NothingFound : ListTexts.NoneInCategory);
        }

        protected override ulong Send(ItemContainerRef target)
        {
            _lines.Clear();
            var lines = List.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                _lines.Add(new BuyRequestLine { ItemId = line.Seen.Id, Count = line.Count });
            }

            return Sender.Buy(Reader.Snapshot.Value.ShopId, target, _lines);
        }

        protected override void WriteGood(int place, StringBuilder text)
        {
            var goods = Reader.Snapshot.Value.Goods;
            if (place < _shown.Count && _shown[place] < goods.Count)
            {
                var good = goods[_shown[place]];
                Tips.Good(text, good.Item, Rules.CalculateBuyPrice(good.Price, 1), good.StackSize);
            }
        }

        protected override void WriteLine(in PickLine line, StringBuilder text)
        {
            Tips.Line(text, line.Seen.Id, line.Count, CostOf(line));
        }

        /// <summary>At the current price, as BuyItemSystem charges it; nothing for an item the shop no longer sells (in a list that waits): it refuses such a deal.</summary>
        private long CostOf(in PickLine line)
        {
            var shop = Reader.Snapshot.Value;
            return shop.Sells(line.Seen.Id) && shop.TryGetPrice(line.Seen.Id, out var price) ? Rules.CalculateBuyPrice(price.Price, line.Count) : 0;
        }

        /// <summary>
        /// The goods shown, made again when the goods, the filter or the search changed: on All with no search every good
        /// without a lookup, a category looked up only off All, a name only while searching.
        /// </summary>
        private void FindShown()
        {
            var data = Reader.Snapshot;
            if (_isShownMade && data.Version == _shownGoodsVersion && FilterVersion == _shownFilterVersion)
            {
                return;
            }

            _isShownMade = true;
            _shownGoodsVersion = data.Version;
            _shownFilterVersion = FilterVersion;
            _shown.Clear();
            var goods = data.Value.Goods;
            var category = Category;
            string search = Search;
            for (int i = 0; i < goods.Count; i++)
            {
                var item = goods[i].Item;
                if (_categories.Shows(category, item) && _categories.IsFound(item, search))
                {
                    _shown.Add(i);
                }
            }
        }

        /// <summary>A good's line key: its content id.</summary>
        private ulong KeyOf(in ShopGood good)
        {
            return (uint)good.Item.Value;
        }
    }
}
