using System.Collections.Generic;
using System.Text;
using Pit.Commands;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The Buyback tab: the recent sales, newest first; a right click lists a whole sale, which leaves the grid while
    /// listed, and a line goes back whole. A line is a sale, its price what the sale paid; a sale gone from the buyback list
    /// leaves the list. Its list holds BuybackCapacity lines, the sales there can be (decision 25, question (b)).
    /// </summary>
    public sealed class BuybackPage : ShopPage
    {
        private const string NothingSold = "Nothing sold yet.";

        private readonly List<BuybackRequestLine> _lines = new List<BuybackRequestLine>();
        // The sales the grid shows (those not listed), by their index in the snapshot's sales; made again when either changed.
        private readonly List<int> _shown = new List<int>();
        private uint _shownVersion;

        public BuybackPage(ShopView view, ShopReader reader, ShopTips tips, IShopCommandSender sender, int capacity)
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
                    total += line.Worth;
                }

                return total;
            }
        }

        public override string ConfirmLabel => "Buy back";

        /// <summary>Never set: Buyback has no search field.</summary>
        protected override string SearchText { get; set; } = "";

        protected override ItemPlace LinePlace => ItemPlace.ShopSaleLine;

        public override bool Read()
        {
            Reader.ReadSales();
            if (IsWaiting)
            {
                // A waiting list is frozen (decision 15).
                return false;
            }

            int count = List.Lines.Count;
            List.SetCapacity(Rules.BuybackCapacity);
            bool isDropped = List.Lines.Count < count;
            var sales = Reader.Snapshot.Value.Sales;
            for (int i = List.Lines.Count - 1; i >= 0; i--)
            {
                if (IndexOf(sales, List.Lines[i].Key) < 0)
                {
                    List.Drop(i);
                    isDropped = true;
                }
            }

            return isDropped;
        }

        public override string Pick(int view, bool isWhole)
        {
            int place = View.Goods.PlaceOf(view);
            if (IsWaiting || place < 0 || place >= _shown.Count)
            {
                return "";
            }

            var sale = Reader.Snapshot.Value.Sales[_shown[place]];
            if (List.CountOf(sale.SaleId) > 0)
            {
                // Listed whole already; the grid drops it at the next draw.
                return "";
            }

            return List.Add(sale.SaleId, sale.Item, sale.Item.Count, sale.Price) == PickAdd.Full ? ListTexts.Full : "";
        }

        /// <summary>A sale's line goes back whole.</summary>
        public override void Return(int line, bool isWhole)
        {
            base.Return(line, true);
        }

        protected override bool CostsGold => true;

        protected override void DrawGoods()
        {
            var data = Reader.Snapshot;
            var sales = data.Value.Sales;
            // Both versions only grow, so their sum changes when either did.
            uint version = data.Version + List.Version;
            if (version != _shownVersion)
            {
                _shownVersion = version;
                _shown.Clear();
                for (int i = 0; i < sales.Count; i++)
                {
                    if (List.CountOf(sales[i].SaleId) == 0)
                    {
                        _shown.Add(i);
                    }
                }
            }

            if (View.Goods.Place(_shown.Count, version + View.LooksVersion))
            {
                for (int i = 0; i < View.Goods.ViewCount; i++)
                {
                    int place = View.Goods.PlaceOf(i);
                    if (place >= 0)
                    {
                        View.Goods.ViewAt(i).ShowAt(sales[_shown[place]].Item, ItemPlace.ShopSale, false);
                    }
                }
            }

            View.DrawEmpty(sales.Count == 0 ? NothingSold : _shown.Count == 0 ? ListTexts.Listed : "");
        }

        protected override ulong Send(ItemContainerRef target)
        {
            _lines.Clear();
            var lines = List.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                _lines.Add(new BuybackRequestLine { SaleId = line.Key });
            }

            return Sender.Buyback(_lines);
        }

        protected override void WriteGood(int place, StringBuilder text)
        {
            if (place < _shown.Count)
            {
                var sale = Reader.Snapshot.Value.Sales[_shown[place]];
                Tips.Sale(text, sale.Item.Id, sale.Price);
            }
        }

        protected override void WriteLine(in PickLine line, StringBuilder text)
        {
            Tips.SaleLine(text, line.Seen.Id, line.Count, line.Worth);
        }

        private int IndexOf(IReadOnlyList<Sale> sales, ulong saleId)
        {
            for (int i = 0; i < sales.Count; i++)
            {
                if (sales[i].SaleId == saleId)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
