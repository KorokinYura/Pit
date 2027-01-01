using System;
using System.Collections.Generic;
using System.Text;
using Pit.Commands;
using Pit.Presentation.Items;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The Sell tab: the stash's items in the shared order, searched, each with what is left of its stack after the listed
    /// units (a stack wholly listed leaves the grid); a locked item or one the shop doesn't buy is dimmed and lists nothing.
    /// A line is a stash slot as it was seen: a slot sold, moved, locked or holding fewer leaves the list (one that only
    /// grew keeps it). The list holds ShopListCapacity lines (decision 25); a sale longer than the buyback capacity leaves
    /// only its last lines in buyback (decision 14). Its filter goes into the shared order with the category, its search
    /// is the order's own (decisions 21 and 24); neither touches the list. It reads the stash only while shown.
    /// </summary>
    public sealed class SellPage : ShopPage, IListedUnits
    {
        private const string StashEmpty = "The stash is empty.";

        private readonly StashReader _stash;
        private readonly StashOrder _order;
        private readonly List<SellRequestLine> _lines = new List<SellRequestLine>();
        // The stash slots wholly listed, in the list's order, as last seen and now: the order changes only with them.
        private List<ulong> _whole = new List<ulong>();
        private List<ulong> _wholeNow = new List<ulong>();
        private uint _wholeVersion = 1;
        private uint _wholeListVersion;
        private uint _wholeStashVersion;

        public SellPage(ShopView view, ShopReader reader, StashReader stash, StashOrder order, ShopTips tips, IShopCommandSender sender, int slots)
            : base(view, reader, tips, sender, slots)
        {
            _stash = stash;
            _order = order;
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
                    total += PayOf(line);
                }

                return total;
            }
        }

        public override string ConfirmLabel => "Sell";

        public override bool HasFilter => true;

        /// <summary>
        /// The shared order's: one global window is open at a time, and each opening's reset empties it; a new text orders
        /// again at the next read.
        /// </summary>
        protected override string SearchText
        {
            get => _order.Search;
            set => _order.Find(value);
        }

        uint IListedUnits.Version => _wholeVersion;

        protected override ItemPlace LinePlace => ItemPlace.ShopLine;

        public int ListedOf(int stashSlot)
        {
            return List.CountOf((ulong)stashSlot);
        }

        public override bool Read()
        {
            _stash.Read();
            bool isDropped = !IsWaiting && DropChanged(_stash.Snapshot.Value);
            FindWhole();
            _order.Update(_stash.Snapshot, this, Category);
            return isDropped;
        }

        public override string Pick(int view, bool isWhole)
        {
            int place = View.Goods.PlaceOf(view);
            if (IsWaiting || place < 0 || place >= _order.Count)
            {
                return "";
            }

            var stash = _stash.Snapshot.Value;
            int index = _order.IndexAt(place);
            var item = stash.Items[index];
            int slot = stash.Slots[index];
            string why = WhyNotSold(item);
            if (why.Length > 0)
            {
                return why;
            }

            int left = item.Count - ListedOf(slot);
            return List.Add((ulong)slot, item, isWhole ? left : Math.Min(left, 1), 0) == PickAdd.Full ? ListTexts.Full : "";
        }

        protected override void DrawGoods()
        {
            var data = _stash.Snapshot;
            var shop = Reader.Snapshot;
            // Each version only grows, so their sum changes when any did.
            if (View.Goods.Place(_order.Count, _order.Version + shop.Version + List.Version + FilterVersion + View.LooksVersion))
            {
                var stash = data.Value;
                for (int i = 0; i < View.Goods.ViewCount; i++)
                {
                    int place = View.Goods.PlaceOf(i);
                    if (place < 0)
                    {
                        continue;
                    }

                    int index = _order.IndexAt(place);
                    var item = stash.Items[index];
                    var left = new SlotItem(item.Id, item.Count - ListedOf(stash.Slots[index]), item.Instance, item.Level, item.IsLocked);
                    bool isDimmed = WhyNotSold(item).Length > 0;
                    View.Goods.ViewAt(i).ShowAt(left, isDimmed ? ItemPlace.ShopDimmed : ItemPlace.ShopStashItem, isDimmed);
                }
            }

            View.DrawEmpty(_order.Count > 0 ? "" : _order.Total == 0 ? StashEmpty : _order.IsSearching ? ListTexts.NothingFound : _order.Listed > 0 ? ListTexts.Listed : ListTexts.NoneInCategory);
        }

        protected override ulong Send(ItemContainerRef target)
        {
            _lines.Clear();
            var lines = List.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                _lines.Add(new SellRequestLine { Slot = (int)line.Key, ItemId = line.Seen.Id, Instance = line.Seen.Instance, Count = line.Count });
            }

            return Sender.Sell(_lines);
        }

        protected override void WriteGood(int place, StringBuilder text)
        {
            if (place >= _order.Count)
            {
                return;
            }

            var stash = _stash.Snapshot.Value;
            int index = _order.IndexAt(place);
            var item = stash.Items[index];
            string why = WhyNotSold(item);
            if (why.Length > 0)
            {
                Tips.Dimmed(text, item.Id, why);
                return;
            }

            Reader.Snapshot.Value.TryGetPrice(item.Id, out var price);
            Tips.Sold(text, item.Id, Rules.CalculateSellPrice(price.Price, 1), item.Count - ListedOf(stash.Slots[index]));
        }

        protected override void WriteLine(in PickLine line, StringBuilder text)
        {
            Tips.Line(text, line.Seen.Id, line.Count, PayOf(line));
        }

        /// <summary>
        /// Grows the version the stash order sees when the set of wholly listed slots changed: a partial count change only
        /// redraws the counts (the left grid's version has the list's), it doesn't order the stash again.
        /// </summary>
        private void FindWhole()
        {
            var data = _stash.Snapshot;
            if (List.Version == _wholeListVersion && data.Version == _wholeStashVersion)
            {
                return;
            }

            _wholeListVersion = List.Version;
            _wholeStashVersion = data.Version;
            var stash = data.Value;
            var lines = List.Lines;
            _wholeNow.Clear();
            for (int i = 0; i < lines.Count; i++)
            {
                int index = stash.IndexOf((int)lines[i].Key);
                if (index >= 0 && lines[i].Count >= stash.Items[index].Count)
                {
                    _wholeNow.Add(lines[i].Key);
                }
            }

            if (!IsSame(_whole, _wholeNow))
            {
                _wholeVersion++;
                (_whole, _wholeNow) = (_wholeNow, _whole);
            }
        }

        private bool IsSame(List<ulong> first, List<ulong> second)
        {
            if (first.Count != second.Count)
            {
                return false;
            }

            for (int i = 0; i < first.Count; i++)
            {
                if (first[i] != second[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>At the current price, as SellItemSystem pays it; nothing for an item the shop no longer buys (in a list that waits): it refuses such a deal.</summary>
        private long PayOf(in PickLine line)
        {
            return Reader.Snapshot.Value.TryGetPrice(line.Seen.Id, out var price) && price.IsSellable ? Rules.CalculateSellPrice(price.Price, line.Count) : 0;
        }

        /// <summary>Why the shop takes no unit of a stash item; "" when it does.</summary>
        private string WhyNotSold(in SlotItem item)
        {
            if (item.IsLocked)
            {
                return ShopReasons.Locked;
            }

            return Reader.Snapshot.Value.TryGetPrice(item.Id, out var price) && price.IsSellable ? "" : ShopReasons.NotBought;
        }

        /// <summary>Drops each line whose slot no longer holds what it saw, as many or more, unlocked; returns whether any went.</summary>
        private bool DropChanged(StashSnapshot stash)
        {
            bool isDropped = false;
            for (int i = List.Lines.Count - 1; i >= 0; i--)
            {
                var line = List.Lines[i];
                int index = stash.IndexOf((int)line.Key);
                var item = index >= 0 ? stash.Items[index] : default;
                if (index < 0 || item.Id != line.Seen.Id || item.Instance != line.Seen.Instance || item.Count < line.Count || WhyNotSold(item).Length > 0)
                {
                    List.Drop(i);
                    isDropped = true;
                }
            }

            return isDropped;
        }
    }
}
