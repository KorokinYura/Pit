using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Stash
{
    /// <summary>
    /// The stash window (decision 11), opened by the storehouse: the stash's items sorted and searched for the window only
    /// (the stash's slots don't move, so a drop inside it sends nothing). An item dropped anywhere on the grid from an
    /// inventory window goes to the stash, into any slot; a stash item dragged onto an inventory window goes there. A left
    /// click shows the item's card with its padlock, a right click on a scroll opens the stash's enhancement window, a
    /// Shift+click sends the whole stack to the bag of the character selected in the village. The slots are pooled and
    /// shown again for other stash slots as the grid scrolls, so an action names the stash slot it saw, never a view. The
    /// window belongs to its building: it closes itself when the view leaves the hub view.
    /// </summary>
    public sealed class StashController : IWindow, IDragSource
    {
        /// <summary>A target slot the simulation picks.</summary>
        private const int AnySlot = -1;

        private readonly StashView _view;
        private readonly StashReader _reader;
        private readonly StashOrder _order;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly RosterReader _roster;
        private readonly ItemOrders _orders;
        private readonly ContentAssetIndex _assets;
        private readonly UiDrag _drag;
        private readonly ItemCard _card;
        private readonly EnhancementChoice _choice;
        private readonly UiConfig _config;
        private readonly IWindowOpener _windows;
        private readonly GridTarget _grid;
        private readonly List<Place> _places = new List<Place>();
        private float _now;
        // When the window's line goes; 0 while there is none.
        private float _messageEnd;
        // The card's Shift+click line and whose bag it names, made again only when that character changes.
        private string _bagLine = "";
        private Entity _bagOwner;
        private FixedString64Bytes _bagOwnerName;
        private bool _isClosed;

        public StashController(StashView view, StashReader reader, StashOrder order, WatchedLocation watched, Selection selection, RosterReader roster, ItemOrders orders, ContentAssetIndex assets, UiDrag drag, ItemCard card, EnhancementChoice choice, Controls controls, UiConfig config, IWindowOpener windows)
        {
            _view = view;
            _reader = reader;
            _order = order;
            _watched = watched;
            _selection = selection;
            _roster = roster;
            _orders = orders;
            _assets = assets;
            _drag = drag;
            _card = card;
            _choice = choice;
            _config = config;
            _windows = windows;
            _grid = new GridTarget(this);
            view.SortClicked = SortBy;
            view.Search.Changed = Find;
            view.GridArea.Dropped = () => drag.DropOn(_grid);
            Draw();
            // Last: a window that couldn't be made leaves no target behind.
            drag.Add(_grid);
            for (int i = 0; i < view.Slots.Count; i++)
            {
                _places.Add(new Place(this, i, controls));
            }
        }

        public WindowId Id => WindowId.Stash;

        public WindowKind Kind => WindowKind.Global;

        public Entity Character => Entity.Null;

        public bool IsStillValid => !_isClosed && _orders.IsStill(_drag.Payload);

        /// <summary>The stash's own inventory container.</summary>
        private ItemContainerRef Stash => new ItemContainerRef { Owner = _reader.Snapshot.Value.Owner, Kind = ContainerKind.Inventory };

        public void Refresh(float now)
        {
            _now = now;
            if (!_watched.IsHub)
            {
                _windows.Close(this);
                return;
            }

            if (_messageEnd > 0f && now >= _messageEnd)
            {
                _messageEnd = 0f;
                _view.ShowMessage("");
            }

            Draw();
        }

        public void Close()
        {
            _isClosed = true;
            _drag.Remove(_grid);
            // Its view is pooled for another opening: a card on its slots goes now, unless the scene took both.
            if (_view != null && _card != null)
            {
                _card.TryCloseIn(_view.transform);
            }
        }

        public bool IsOver(GameObject hovered)
        {
            return hovered.transform.IsChildOf(_view.transform);
        }

        public void Ended(in DragPayload payload, DragEnd end)
        {
        }

        private void Draw()
        {
            _reader.Read();
            _order.Update(_reader.Snapshot);
            _view.Draw(_order, _reader.Snapshot);
        }

        /// <summary>A new sort shows the grid from its top.</summary>
        private void SortBy(StashSort sort)
        {
            _order.SortBy(sort);
            _view.ShowSort(sort);
            _view.Scroll.Rewind();
            Draw();
        }

        /// <summary>A new search shows the grid from its top.</summary>
        private void Find(string text)
        {
            _order.Find(text);
            _view.Scroll.Rewind();
            Draw();
        }

        private void Say(string message)
        {
            _view.ShowMessage(message);
            _messageEnd = _now + _config.RejectionSeconds;
        }

        /// <summary>The character selected in the village, which a Shift+click sends to; none while none is, or it is out or dead.</summary>
        private bool TryFindTaker(out Entity taker, out RosterCharacter character)
        {
            taker = _selection.Selected;
            return _roster.Snapshot.Value.TryFindLivingInHub(taker, out character);
        }

        /// <summary>The bag a Shift+click sends to, for the card ("Aldric's bag"); empty while none is.</summary>
        private string BagLine()
        {
            if (!TryFindTaker(out var taker, out var character))
            {
                return "";
            }

            if (taker != _bagOwner || character.Name != _bagOwnerName)
            {
                _bagOwner = taker;
                _bagOwnerName = character.Name;
                _bagLine = $"{character.Name}'s bag";
            }

            return _bagLine;
        }

        private void StartDrag(Place place)
        {
            var item = place.Shown;
            if (!item.IsNone)
            {
                _card.TryClose();
                _drag.Start(this, place.Origin, place.Seen, _assets.ItemIcon(item.Id));
            }
        }

        private void ToBag(Place place)
        {
            if (place.Shown.IsNone)
            {
                return;
            }

            if (!TryFindTaker(out var taker, out _))
            {
                Say(VillageLines.SelectFirst);
                return;
            }

            _card.TryClose();
            _orders.Move(place.Seen, new ItemContainerRef { Owner = taker, Kind = ContainerKind.Inventory }, AnySlot);
        }

        /// <summary>The right click: a scroll opens the stash's enhancement window, beside this one; a recipe is learned; anything else does nothing.</summary>
        private void Use(Place place)
        {
            var seen = place.Seen;
            if (_assets.TryGetItem(seen.ItemId, out var item) && item.Kind == ItemKind.Scroll)
            {
                _card.TryClose();
                _choice.SetScroll(seen);
                _windows.TryOpen(WindowId.Enhancement, seen.Character);
            }
            else if (item != null && item.Kind == ItemKind.Recipe)
            {
                // A double click learns one: by its second click the next recipe may stand in the slot.
                if (!place.IsRepeatedClick)
                {
                    _card.TryClose();
                    _orders.Learn(seen);
                }
            }
        }

        /// <summary>The whole grid: an item of elsewhere goes to the stash, into any slot. Never lit itself.</summary>
        private sealed class GridTarget : IDropTarget
        {
            private readonly StashController _window;

            public GridTarget(StashController window)
            {
                _window = window;
            }

            public bool Accepts(in DragPayload payload)
            {
                return payload.Kind == DragKind.Item && !payload.Container.Equals(_window.Stash) && !_window._isClosed;
            }

            public void Light(bool isLit)
            {
            }

            public void Drop(in DragPayload payload)
            {
                if (Accepts(payload))
                {
                    _window._orders.Move(payload, _window.Stash, AnySlot);
                }
            }
        }

        /// <summary>One slot view of the grid, as the player uses it: whatever stash slot it shows now.</summary>
        private sealed class Place : ICardSlot
        {
            private readonly StashController _window;
            private readonly int _index;
            private readonly ItemSlotView _view;
            // The stash slot the card was opened for: a view shown again for another slot no longer holds the card's item.
            private int _cardSlot = -1;

            public Place(StashController window, int index, Controls controls)
            {
                _window = window;
                _index = index;
                _view = window._view.Slots[index];
                var slot = _view.Slot;
                slot.Clicked = OnClicked;
                slot.ShiftClicked = () => window.ToBag(this);
                slot.IsShiftHeld = () => controls.IsShiftHeld;
                slot.DragStarted = () => window.StartDrag(this);
                slot.DragMoved = window._drag.MoveTo;
                slot.DragEnded = window._drag.Release;
                slot.Dropped = () => window._drag.DropOn(window._grid);
            }

            public RectTransform Rect => _view.Rect;

            public ShownItem Item => _window._isClosed || _cardSlot < 0 || _window._view.SlotOf(_index) != _cardSlot ? default : _view.Item;

            public bool CanLock => true;

            /// <summary>The selected character in the village's bag; nowhere while none is.</summary>
            public string ShiftTarget => _window.BagLine();

            /// <summary>What the view shows now.</summary>
            public ShownItem Shown => _window._isClosed || _window._view.SlotOf(_index) < 0 ? default : _view.Item;

            public bool IsRepeatedClick => _view.Slot.IsRepeatedClick;

            /// <summary>The object a drag starts from.</summary>
            public GameObject Origin => _view.Slot.gameObject;

            /// <summary>What the slot shows, as the stash's.</summary>
            public DragPayload Seen
            {
                get
                {
                    var stash = _window.Stash;
                    return new DragPayload(stash.Owner, stash, _window._view.SlotOf(_index), Shown.Id, Shown.Instance);
                }
            }

            public void ToggleLock()
            {
                var item = Item;
                if (!item.IsNone)
                {
                    _window._orders.SetLock(_window.Stash, _cardSlot, item.Id, !item.IsLocked);
                }
            }

            private void OnClicked(PointerEventData.InputButton button)
            {
                if (Shown.IsNone)
                {
                    return;
                }

                if (button == PointerEventData.InputButton.Left)
                {
                    _cardSlot = _window._view.SlotOf(_index);
                    _window._card.Toggle(this);
                }
                else if (button == PointerEventData.InputButton.Right)
                {
                    _window.Use(this);
                }
            }
        }
    }
}
