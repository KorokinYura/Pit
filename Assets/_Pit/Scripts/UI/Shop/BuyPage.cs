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
    /// doesn't stack, a stackable's split at its stack size; a line's price is the base price of one. A good the shop no
    /// longer sells leaves the list.
    /// </summary>
    public sealed class BuyPage : ShopPage
    {
        private const string NothingForSale = "Nothing for sale.";

        // The deal's lines, refilled for each confirm (the sender copies them).
        private readonly List<BuyRequestLine> _lines = new List<BuyRequestLine>();

        public BuyPage(ShopView view, ShopReader reader, ShopTips tips, IShopCommandSender sender, int capacity)
            : base(view, reader, tips, sender, capacity)
        {
        }

        public override long Total
        {
            get
            {
                long total = 0;
                var lines = List.Lines;
                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    total += Rules.CalculateBuyPrice((int)line.Price, line.Count);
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

            return isDropped;
        }

        public override string Pick(int view, bool isWhole)
        {
            var goods = Reader.Snapshot.Value.Goods;
            int place = View.Goods.PlaceOf(view);
            if (IsWaiting || place < 0 || place >= goods.Count)
            {
                return "";
            }

            var good = goods[place];
            var item = new SlotItem(good.Item, 1, Entity.Null, 0, false);
            return List.Add(KeyOf(good), item, isWhole ? good.StackSize : 1, good.Price, good.StackSize) == ListAdd.Full ? ShopReasons.Full : "";
        }

        protected override bool CostsGold => true;

        protected override void DrawGoods()
        {
            var data = Reader.Snapshot;
            var goods = data.Value.Goods;
            if (View.Goods.Place(goods.Count, data.Version + List.Version))
            {
                for (int i = 0; i < View.Goods.ViewCount; i++)
                {
                    int place = View.Goods.PlaceOf(i);
                    if (place >= 0)
                    {
                        View.Goods.ViewAt(i).Show(new SlotItem(goods[place].Item, 1, Entity.Null, 0, false), ItemPlace.ShopGood, false);
                    }
                }
            }

            View.DrawEmpty(goods.Count == 0 ? NothingForSale : "");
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
            if (place < goods.Count)
            {
                var good = goods[place];
                Tips.Good(text, good.Item, Rules.CalculateBuyPrice(good.Price, 1), good.StackSize);
            }
        }

        protected override void WriteLine(in ListLine line, StringBuilder text)
        {
            Tips.Line(text, line.Seen.Id, line.Count, Rules.CalculateBuyPrice((int)line.Price, line.Count));
        }

        /// <summary>A good's line key: its content id.</summary>
        private ulong KeyOf(in ShopGood good)
        {
            return (uint)good.Item.Value;
        }
    }
}
