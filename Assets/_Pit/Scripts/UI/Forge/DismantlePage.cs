using System.Collections.Generic;
using System.Text;
using Pit.Commands;
using Pit.Presentation.Items;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;

namespace Pit.UI.Forge
{
    /// <summary>
    /// The forge's Dismantle tab (decisions 42 to 44): the stash's items that can be dismantled by kind, in the shared
    /// stash order with this page as its item filter and its listed units (a listed slot leaves the grid), searched by
    /// name; a locked one dimmed, listing nothing. A right click lists a slot whole (a line is a slot as it was seen: the
    /// item, its instance and its count), a right click on a line takes it back. The list holds DismantleListCapacity
    /// lines; the crystals its lines give are summed under it. Confirmed, the list goes as one deal (all or nothing) and
    /// waits, frozen, for its answer: emptied when done, kept when refused, the refusal said only when it is the dismantle
    /// system's own words. A line whose slot no longer holds what it saw, unlocked, leaves the list. It reads the stash
    /// only while shown, and asks the simulation's own DismantleRule through the forge's read.
    /// </summary>
    public sealed class DismantlePage : IListedUnits, IStashFilter
    {
        /// <summary>The Dismantle button's tooltip while the list waits for its deal's answer.</summary>
        public const string Waiting = "Waiting for the forge's answer.";
        private const string NothingToDismantle = "Nothing to dismantle.";
        private const string Enhanced = "Enhanced items lose their levels.";

        private readonly ForgeView _view;
        private readonly ForgeReader _reader;
        private readonly StashReader _stash;
        private readonly StashOrder _order;
        private readonly DismantleTips _tips;
        private readonly IItemCommandSender _sender;
        private readonly List<DismantleRequestLine> _lines = new List<DismantleRequestLine>();
        private readonly StringBuilder _question = new StringBuilder(96);
        // The deal it waits for; 0, which no sent deal has, for none.
        private ulong _dealId;

        public DismantlePage(ForgeView view, ForgeReader reader, StashReader stash, StashOrder order, DismantleTips tips, IItemCommandSender sender, int capacity)
        {
            _view = view;
            _reader = reader;
            _stash = stash;
            _order = order;
            _tips = tips;
            _sender = sender;
            List = new PickList(capacity);
            GridTips = new TipLines(WriteGood);
            ListTips = new TipLines(WriteLine);
        }

        public PickList List { get; }

        /// <summary>Its deal was sent and its answer not read yet: the list is frozen.</summary>
        public bool IsWaiting => _dealId != 0;

        /// <summary>Lines listed and none waiting.</summary>
        public bool MayReset => List.Lines.Count > 0 && !IsWaiting;

        /// <summary>The grid's tooltip lines.</summary>
        public IItemTipLines GridTips { get; }

        /// <summary>The list's tooltip lines.</summary>
        public IItemTipLines ListTips { get; }

        /// <summary>The text the grid's names must contain, case ignored: the shared order's, empty at each opening.</summary>
        public string Search => _order.Search;

        /// <summary>
        /// The crystals the lines give, as DismantleItemSystem counts them: one yield per line (a line is a slot of one
        /// item: what can be dismantled doesn't stack), its level adding nothing.
        /// </summary>
        public long Crystals
        {
            get
            {
                long total = 0;
                var lines = List.Lines;
                for (int i = 0; i < lines.Count; i++)
                {
                    total += lines[i].Price;
                }

                return total;
            }
        }

        /// <summary>Every line is a whole slot, so the list's version changes with the set of wholly listed slots.</summary>
        uint IListedUnits.Version => List.Version;

        /// <summary>What the rule answers changes only when it was made again.</summary>
        uint IStashFilter.Version => _reader.DismantleVersion;

        public int ListedOf(int stashSlot)
        {
            return List.CountOf((ulong)stashSlot);
        }

        /// <summary>Only what can be dismantled by its kind; the lock is asked by the grid, which dims it.</summary>
        public bool Shows(in SlotItem item)
        {
            return _reader.CrystalsOf(item.Id) > 0;
        }

        /// <summary>A new search, ordered at the next read; the list untouched.</summary>
        public void Find(string text)
        {
            _order.Find(text);
        }

        /// <summary>
        /// While shown, every frame: the stash's read, then, unless it waits, its lines checked against it, then the order.
        /// Returns whether lines dropped out.
        /// </summary>
        public bool Read()
        {
            _stash.Read();
            bool isDropped = !IsWaiting && DropChanged(_stash.Snapshot.Value);
            _order.Update(_stash.Snapshot, this, ItemCategory.All, this);
            return isDropped;
        }

        /// <summary>The grid, the list and what stands under them: what changed since the last draw.</summary>
        public void Draw()
        {
            DrawGrid();
            _view.DrawDismantleList(List);
            _view.DrawDismantleCount(List.Lines.Count, List.Capacity);
            _view.DrawCrystals(Crystals, _reader.CrystalItem);
            _view.DrawDismantle(WhyNotConfirm());
            _view.DrawDismantleReset(MayReset);
        }

        /// <summary>A right click on the grid's view: its slot to the list; returns why nothing was listed, "" for none said.</summary>
        public string Pick(int view)
        {
            int place = _view.DismantleGrid.PlaceOf(view);
            if (IsWaiting || place < 0 || place >= _order.Count)
            {
                return "";
            }

            var stash = _stash.Snapshot.Value;
            int index = _order.IndexAt(place);
            var item = stash.Items[index];
            string why = WhyNot(_reader.Check(item));
            if (why.Length > 0)
            {
                return why;
            }

            return List.Add((ulong)stash.Slots[index], item, item.Count, _reader.CrystalsOf(item.Id)) == PickAdd.Full ? ListTexts.Full : "";
        }

        /// <summary>A right click on a line's view: the line back to the grid.</summary>
        public void Return(int view)
        {
            int line = _view.DismantleList.PlaceOf(view);
            if (!IsWaiting && line >= 0 && line < List.Lines.Count)
            {
                List.Drop(line);
            }
        }

        /// <summary>Reset: the list emptied, unless it waits.</summary>
        public void Clear()
        {
            if (MayReset)
            {
                List.Clear();
            }
        }

        /// <summary>Why Dismantle is off; "" while it can be clicked.</summary>
        public string WhyNotConfirm()
        {
            return IsWaiting ? Waiting : List.Lines.Count == 0 ? ListTexts.Empty : "";
        }

        /// <summary>"Dismantle 3 items into 12 crystals?", and that enhanced items lose their levels when one is listed.</summary>
        public string Question()
        {
            int count = List.Lines.Count;
            long crystals = Crystals;
            var number = default(NumberText);
            _question.Clear().Append("Dismantle ");
            number.AppendGrouped(_question, count).Append(count == 1 ? " item into " : " items into ");
            number.AppendGrouped(_question, crystals).Append(crystals == 1 ? " crystal?" : " crystals?");
            if (HasEnhanced())
            {
                _question.Append('\n').Append(Enhanced);
            }

            return _question.ToString();
        }

        /// <summary>Sends the list as one deal, each line naming its slot, its item and its instance, and waits for the answer.</summary>
        public void Confirm()
        {
            if (WhyNotConfirm().Length > 0)
            {
                return;
            }

            _lines.Clear();
            var lines = List.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                _lines.Add(new DismantleRequestLine { Slot = (int)line.Key, ItemId = line.Seen.Id, Instance = line.Seen.Instance });
            }

            _dealId = _sender.Dismantle(_lines);
        }

        /// <summary>
        /// Every frame, shown or not: when the answer names the deal it waits for, the wait ends; done clears the list and
        /// returns "", refused keeps it and returns the reason when it is the dismantle system's own words, else "".
        /// </summary>
        public string Settle(in ShopDealAnswer answer)
        {
            if (!IsWaiting || answer.DealId != _dealId)
            {
                return "";
            }

            _dealId = 0;
            if (answer.IsDone)
            {
                List.Clear();
                return "";
            }

            // A refusal's reason: the one string an answer makes.
            string reason = answer.Reason.ToString();
            return IsDismantleRefusal(reason) ? reason : "";
        }

        /// <summary>The window closed: the list empty, no wait.</summary>
        public void Forget()
        {
            List.Clear();
            _dealId = 0;
        }

        /// <summary>The words the dismantle deal system refuses with (decision 38's pattern: a window says its own system's).</summary>
        private bool IsDismantleRefusal(string reason)
        {
            return reason == ShopRefusals.Empty || reason == ShopRefusals.SlotTwice || reason == ItemRefusals.SlotChanged
                || reason == ItemRefusals.NotDismantlable || reason == ItemRefusals.Locked;
        }

        private bool HasEnhanced()
        {
            var lines = List.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Seen.Level > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private string WhyNot(DismantleCheck check)
        {
            return check switch
            {
                DismantleCheck.Locked => ItemRefusals.Locked,
                DismantleCheck.NotDismantlable => ItemRefusals.NotDismantlable,
                _ => "",
            };
        }

        /// <summary>Its grid: placed, and its shown views drawn when what they show changed; the empty text.</summary>
        private void DrawGrid()
        {
            var grid = _view.DismantleGrid;
            // Each version only grows, so their sum changes when any did.
            if (grid.Place(_order.Count, _order.Version + List.Version + _reader.DismantleVersion))
            {
                var stash = _stash.Snapshot.Value;
                for (int i = 0; i < grid.ViewCount; i++)
                {
                    int place = grid.PlaceOf(i);
                    if (place < 0)
                    {
                        continue;
                    }

                    var item = stash.Items[_order.IndexAt(place)];
                    bool isDimmed = _reader.Check(item) != DismantleCheck.Allowed;
                    grid.ViewAt(i).Show(item, isDimmed ? ItemPlace.DismantleDimmed : ItemPlace.DismantleItem, isDimmed);
                }
            }

            _view.DrawDismantleEmpty(_order.Count > 0 ? "" : _order.IsSearching ? ListTexts.NothingFound : _order.Listed > 0 ? ListTexts.Listed : NothingToDismantle);
        }

        /// <summary>
        /// Drops each line whose slot no longer holds what it saw (the item, its instance, its level and count) or can no
        /// longer be dismantled (locked); returns whether any went.
        /// </summary>
        private bool DropChanged(StashSnapshot stash)
        {
            bool isDropped = false;
            for (int i = List.Lines.Count - 1; i >= 0; i--)
            {
                var line = List.Lines[i];
                int index = stash.IndexOf((int)line.Key);
                var item = index >= 0 ? stash.Items[index] : default;
                if (index < 0 || item.Id != line.Seen.Id || item.Instance != line.Seen.Instance || item.Level != line.Seen.Level
                    || item.Count != line.Count || _reader.Check(item) != DismantleCheck.Allowed)
                {
                    List.Drop(i);
                    isDropped = true;
                }
            }

            return isDropped;
        }

        private void WriteGood(int view, StringBuilder text)
        {
            int place = _view.DismantleGrid.PlaceOf(view);
            if (place < 0 || place >= _order.Count)
            {
                return;
            }

            var item = _stash.Snapshot.Value.Items[_order.IndexAt(place)];
            string why = WhyNot(_reader.Check(item));
            if (why.Length > 0)
            {
                _tips.Dimmed(text, item.Id, why);
                return;
            }

            _tips.Item(text, item.Id, _reader.CrystalsOf(item.Id));
        }

        private void WriteLine(int view, StringBuilder text)
        {
            int line = _view.DismantleList.PlaceOf(view);
            if (line >= 0 && line < List.Lines.Count)
            {
                var listed = List.Lines[line];
                _tips.Line(text, listed.Seen.Id, (int)listed.Price);
            }
        }
    }
}
