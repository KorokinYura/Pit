using System.Collections.Generic;
using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Shop
{
    /// <summary>
    /// The shop window (decision 13), opened by the shop building. Buy lists the hub's shop's goods and buys one, or a whole
    /// stack with Shift, into the stash or, with Into toggled, into the bag of the character selected in the village. Sell
    /// lists the stash's items (the stash window's order, searched) and sells one, or the whole stack with Shift. Buyback
    /// lists the recent sales, newest first, and buys one back. A click sends a one-line deal at once and holds nothing (its
    /// answer unused): the simulation refuses what the gold or the stash can't do, and its refusal shows in the rejection
    /// line. Only the shown tab reads the world. The window belongs to its building: it closes itself when the view leaves
    /// the hub view.
    /// </summary>
    public sealed class ShopController : IWindow
    {
        private const string IntoStash = "Into: Stash";

        private readonly ShopView _view;
        private readonly ShopReader _reader;
        private readonly StashReader _stash;
        private readonly StashOrder _order;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly RosterReader _roster;
        private readonly IShopCommandSender _sender;
        private readonly ItemCard _card;
        private readonly Controls _controls;
        private readonly IWindowOpener _windows;
        private readonly List<Place> _places = new List<Place>();
        // A row's one-line deal, refilled for each click (the sender copies the lines).
        private readonly List<BuyRequestLine> _buyLines = new List<BuyRequestLine>(1);
        private readonly List<SellRequestLine> _sellLines = new List<SellRequestLine>(1);
        private readonly List<BuybackRequestLine> _buybackLines = new List<BuybackRequestLine>(1);
        // Whose bag a buy goes to; none for the stash.
        private Entity _into;
        // The Into line, made again only when the character changes.
        private string _intoLine = "";
        private Entity _intoOwner;
        private FixedString64Bytes _intoOwnerName;
        private bool _isClosed;

        public ShopController(ShopView view, ShopReader reader, StashReader stash, StashOrder order, WatchedLocation watched, Selection selection, RosterReader roster, IShopCommandSender sender, ItemCard card, Controls controls, IWindowOpener windows)
        {
            _view = view;
            _reader = reader;
            _stash = stash;
            _order = order;
            _watched = watched;
            _selection = selection;
            _roster = roster;
            _sender = sender;
            _card = card;
            _controls = controls;
            _windows = windows;
            view.TabClicked = ShowTab;
            view.IntoClicked = ToggleInto;
            view.ButtonClicked = Use;
            view.Search.Changed = Find;
            for (int i = 0; i < view.Rows.Count; i++)
            {
                _places.Add(new Place(this, i));
            }

            Draw();
        }

        public WindowId Id => WindowId.Shop;

        public WindowKind Kind => WindowKind.Global;

        public Entity Character => Entity.Null;

        public void Refresh(float now)
        {
            if (!_watched.IsHub)
            {
                _windows.Close(this);
                return;
            }

            Draw();
        }

        public void Close()
        {
            _isClosed = true;
            // Its view is pooled for another opening: a card on its rows goes now, unless the scene took both.
            if (_view != null && _card != null)
            {
                _card.TryCloseIn(_view.transform);
            }
        }

        private void Draw()
        {
            _reader.ReadGoods();
            long gold = _roster.Snapshot.Value.Gold;
            switch (_view.Tab)
            {
                case ShopTab.Buy:
                    DrawInto();
                    _view.DrawBuy(_reader.Snapshot, gold);
                    break;
                case ShopTab.Sell:
                    _stash.Read();
                    _order.Update(_stash.Snapshot);
                    _view.DrawSell(_order, _stash.Snapshot, _reader.Snapshot);
                    break;
                default:
                    _reader.ReadSales();
                    _view.DrawBuyback(_reader.Snapshot, gold);
                    break;
            }
        }

        private void ShowTab(ShopTab tab)
        {
            _view.ShowTab(tab);
            Draw();
        }

        /// <summary>A new search shows the list from its top.</summary>
        private void Find(string text)
        {
            _order.Find(text);
            _view.Scroll.Rewind();
            Draw();
        }

        /// <summary>The stash, or the selected character in the village's bag, and back.</summary>
        private void ToggleInto()
        {
            _into = _into == Entity.Null && TryFindTaker(out var taker, out _) ? taker : Entity.Null;
            DrawInto();
        }

        /// <summary>
        /// Into names the character while it is still the one selected, in the hub and alive; otherwise it goes back to the
        /// stash. It can be toggled only while such a character is selected.
        /// </summary>
        private void DrawInto()
        {
            bool hasTaker = TryFindTaker(out var taker, out var character);
            if (_into != Entity.Null && (!hasTaker || taker != _into))
            {
                _into = Entity.Null;
            }

            _view.DrawInto(_into == Entity.Null ? IntoStash : IntoLine(_into, character.Name), hasTaker, VillageLines.SelectFirst);
        }

        private string IntoLine(Entity owner, in FixedString64Bytes name)
        {
            if (owner != _intoOwner || name != _intoOwnerName)
            {
                _intoOwner = owner;
                _intoOwnerName = name;
                _intoLine = $"Into: {name}";
            }

            return _intoLine;
        }

        /// <summary>The character selected in the village; none while none is, or it is out or dead.</summary>
        private bool TryFindTaker(out Entity taker, out RosterCharacter character)
        {
            taker = _selection.Selected;
            return _roster.Snapshot.Value.TryFindLivingInHub(taker, out character);
        }

        /// <summary>A row's button: what it showed when the frame drew it, bought, sold or bought back.</summary>
        private void Use(int row)
        {
            int line = _view.LineOf(row);
            if (_isClosed || line < 0)
            {
                return;
            }

            bool isWhole = _controls.IsShiftHeld;
            var shop = _reader.Snapshot.Value;
            switch (_view.Tab)
            {
                case ShopTab.Buy:
                    var good = shop.Goods[line];
                    if (!good.IsHeader)
                    {
                        var target = _into == Entity.Null ? _stash.FindStash() : new ItemContainerRef { Owner = _into, Kind = ContainerKind.Inventory };
                        _buyLines.Clear();
                        _buyLines.Add(new BuyRequestLine { ItemId = good.Item, Count = isWhole ? good.StackSize : 1 });
                        _sender.Buy(shop.ShopId, target, _buyLines);
                    }

                    break;
                case ShopTab.Sell:
                    var stash = _stash.Snapshot.Value;
                    int index = _order.IndexAt(line);
                    var item = stash.Items[index];
                    _sellLines.Clear();
                    _sellLines.Add(new SellRequestLine { Slot = stash.Slots[index], ItemId = item.Id, Instance = item.Instance, Count = isWhole ? item.Count : 1 });
                    _sender.Sell(_sellLines);
                    break;
                default:
                    _buybackLines.Clear();
                    _buybackLines.Add(new BuybackRequestLine { SaleId = shop.Sales[line].SaleId });
                    _sender.Buyback(_buybackLines);
                    break;
            }
        }

        /// <summary>One row's slot, as the player uses it: whatever line it shows now. A left click shows the item's card.</summary>
        private sealed class Place : ICardSlot
        {
            private readonly ShopController _window;
            private readonly int _index;
            private readonly ItemSlotView _view;
            // The tab and line the card was opened for: a row shown again for another line no longer holds the card's item.
            private ShopTab _cardTab;
            private int _cardLine = -1;

            public Place(ShopController window, int index)
            {
                _window = window;
                _index = index;
                _view = window._view.Rows[index].Slot;
                _view.Slot.Clicked = OnClicked;
            }

            public RectTransform Rect => _view.Rect;

            public ShownItem Item => _window._isClosed || _cardLine < 0 || _window._view.Tab != _cardTab || _window._view.LineOf(_index) != _cardLine ? default : _view.Item;

            /// <summary>The shop's items have no padlock: the stash's are locked in the stash window.</summary>
            public bool CanLock => false;

            public string ShiftTarget => "";

            public void ToggleLock()
            {
            }

            private void OnClicked(PointerEventData.InputButton button)
            {
                if (button != PointerEventData.InputButton.Left || _view.Item.IsNone || _window._isClosed)
                {
                    return;
                }

                _cardTab = _window._view.Tab;
                _cardLine = _window._view.LineOf(_index);
                _window._card.Toggle(this);
            }
        }
    }
}
