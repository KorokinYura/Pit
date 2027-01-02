using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Inventory
{
    /// <summary>
    /// A character's inventory window: its items are dragged between slots, bags and the equipment, a left click shows an
    /// item's card, a right click puts gear on or takes it off, uses a consumable (<see cref="BagUse"/>) and opens the
    /// enhancement window for a scroll. A move of anything that changed since it was drawn does nothing. Only the targets the
    /// simulation would take a drag on are lit (out in a location another character's bag only while HandOverReach allows it
    /// now, the off hand for a one-handed weapon only while the character may pair it; a stash item lights the bag in the
    /// hub and never the equipment); a drop on another is sent too, so that the refusal says why. A Shift+click sends an item's
    /// whole stack to the stash, a worn one taken off into it, whether or not the stash window is open, while the character is
    /// in the hub.
    /// </summary>
    public sealed class InventoryController : IWindow, IDragSource
    {
        /// <summary>A target slot the simulation picks.</summary>
        private const int AnySlot = -1;
        /// <summary>Why a Shift+click out of the hub sends nothing.</summary>
        private const string OutOfVillage = "Items go to the stash this way only in the village.";

        private readonly InventoryView _view;
        private readonly HandOverReach _handOvers;
        private readonly TickClock _clock;
        private readonly ItemsReader _items;
        private readonly PortraitLook _portrait;
        private readonly ItemOrders _orders;
        private readonly BagUse _uses;
        private readonly ContentAssetIndex _assets;
        private readonly UiDrag _drag;
        private readonly ItemCard _card;
        private readonly EnhancementChoice _choice;
        private readonly IWindowOpener _windows;
        private readonly StashReader _stash;
        private readonly Rejections _rejections;
        private readonly Controls _controls;
        private readonly ItemContainerRef _bag;
        private readonly ItemContainerRef _equipment;
        private readonly List<Place> _places = new List<Place>();
        // What was dragged last, and which slots it fits: every target is asked on every frame of a drag.
        private ContentId _fitItem;
        private EquipmentType _fitType;
        private WeaponType _fitWeapon;
        // Whether another's item reaches this character, as of a giver, its container's kind and a tick.
        private bool _hasHandOver;
        private Entity _handOverGiver;
        private ContainerKind _handOverFrom;
        private uint _handOverTick;
        private HandOver _handOver;
        private bool _isClosed;

        public InventoryController(InventoryView view, Entity character, HandOverReach handOvers, TickClock clock, ItemsReader items, PortraitLook portrait, ItemOrders orders, BagUse uses, ContentAssetIndex assets, UiDrag drag, ItemCard card, EnhancementChoice choice, StashReader stash, Rejections rejections, Controls controls, IWindowOpener windows)
        {
            _view = view;
            Character = character;
            _handOvers = handOvers;
            _clock = clock;
            _items = items;
            _portrait = portrait;
            _orders = orders;
            _uses = uses;
            _assets = assets;
            _drag = drag;
            _card = card;
            _choice = choice;
            _windows = windows;
            _stash = stash;
            _rejections = rejections;
            _controls = controls;
            _bag = new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory };
            _equipment = new ItemContainerRef { Owner = character, Kind = ContainerKind.Equipment };
            var bagArea = new BagTarget(this);
            view.BagArea.Dropped = () => drag.DropOn(bagArea);
            view.UnloadClicked = () => orders.Unload(character);
            Draw();
            // Last: a window that couldn't be made leaves no target behind.
            for (int i = 0; i < view.Equipment.Length; i++)
            {
                AddPlace(view.Equipment[i], _equipment, i);
            }

            for (int i = 0; i < view.Bag.Count; i++)
            {
                AddBagPlace(i);
            }

            view.BagSlotMade = AddBagPlace;
        }

        public WindowId Id => WindowId.Inventory;

        public WindowKind Kind => WindowKind.Character;

        public Entity Character { get; }

        /// <summary>What the window shows.</summary>
        public ObservableData<ItemsSnapshot> Items => _items.Snapshot;

        public bool IsStillValid => !_isClosed && ShowsDragged();

        public void Refresh(float now)
        {
            Draw();
            var items = _items.Snapshot.Value;
            _portrait.Show(items.ClassId, items.Appearance, items.Worn, items.IsDead, now);
        }

        public void Close()
        {
            _isClosed = true;
            foreach (var place in _places)
            {
                _drag.Remove(place);
            }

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
            _items.Read();
            _view.Draw(_items.Snapshot);
        }

        private void AddBagPlace(int index)
        {
            AddPlace(_view.Bag[index], _bag, index);
        }

        private void AddPlace(ItemSlotView slot, in ItemContainerRef container, int index)
        {
            var place = new Place(this, slot, container, index);
            _places.Add(place);
            _drag.Add(place);
        }

        private bool ShowsDragged()
        {
            ref readonly var dragged = ref _drag.Payload;
            foreach (var place in _places)
            {
                if (place.Shows(dragged))
                {
                    return true;
                }
            }

            return false;
        }

        private void StartDrag(Place place)
        {
            if (!place.Item.IsNone)
            {
                _card.TryClose();
                _drag.Start(this, place.Origin, place.Seen, _assets.ItemIcon(place.Item.Id));
            }
        }

        /// <summary>
        /// The Shift+click: in the hub, the whole stack to the stash, into any slot (a worn item is taken off into it); out of
        /// it nothing is sent and the line over the bar says why.
        /// </summary>
        private void ToStash(Place place)
        {
            if (place.Item.IsNone)
            {
                return;
            }

            _card.TryClose();
            if (!_items.Snapshot.Value.IsInHub)
            {
                _rejections.Say(OutOfVillage);
                return;
            }

            _orders.Move(place.Seen, _stash.FindStash(), AnySlot);
        }

        /// <summary>The right click: what is most often done with the item.</summary>
        private void Use(Place place)
        {
            var seen = place.Seen;
            if (place.IsWorn)
            {
                _card.TryClose();
                _orders.Move(seen, _bag, AnySlot);
            }
            else if (_assets.TryGetItem(seen.ItemId, out var item) && item.Kind == ItemKind.Equipment)
            {
                _card.TryClose();
                _orders.Move(seen, _equipment, AnySlot);
            }
            else if (item != null && item.Kind == ItemKind.Scroll)
            {
                _card.TryClose();
                _choice.SetScroll(seen);
                _windows.TryOpen(WindowId.Enhancement, Character);
            }
            else if (item != null && item.Kind == ItemKind.Consumable)
            {
                _card.TryClose();
                _uses.Use(Character, seen.ItemId);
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

        /// <summary>Whether the simulation lets this character have an item of that one's.</summary>
        private bool MayTake(in DragPayload payload)
        {
            var items = _items.Snapshot.Value;
            if (items.IsDead)
            {
                return false;
            }

            if (payload.Character == Character)
            {
                return true;
            }

            return HandOverOf(payload.Container) == HandOver.Allowed;
        }

        /// <summary>Whether another's item reaches this character, in the hub or out in a location: asked once per giver, container kind and tick.</summary>
        private HandOver HandOverOf(in ItemContainerRef from)
        {
            uint tick = _clock.Tick;
            if (!_hasHandOver || from.Owner != _handOverGiver || from.Kind != _handOverFrom || tick != _handOverTick)
            {
                _hasHandOver = true;
                _handOverGiver = from.Owner;
                _handOverFrom = from.Kind;
                _handOverTick = tick;
                _handOver = _handOvers.Check(from.Owner, from.Kind, Character);
            }

            return _handOver;
        }

        private bool Fits(ContentId item, EquipmentSlotKind kind)
        {
            CacheType(item);
            return default(EquipmentFit).Fits(_fitType, kind);
        }

        /// <summary>Whether the hands rule lets the item into the off hand now; any other slot isn't asked.</summary>
        private bool MayHold(ContentId item, EquipmentSlotKind kind)
        {
            CacheType(item);
            return kind != EquipmentSlotKind.OffHand || default(EquipmentFit).AreHandsValid(WeaponType.None, _fitWeapon, _items.Snapshot.Value.HandRights);
        }

        private void CacheType(ContentId item)
        {
            if (item != _fitItem)
            {
                _fitItem = item;
                (_fitType, _fitWeapon) = _assets.TryGetItem(item, out var asset) ? (asset.Equipment, asset.Weapon) : (EquipmentType.None, WeaponType.None);
            }
        }

        /// <summary>The bag around its slots. Never lit itself: its slots are.</summary>
        private sealed class BagTarget : IDropTarget
        {
            private readonly InventoryController _window;

            public BagTarget(InventoryController window)
            {
                _window = window;
            }

            public bool Accepts(in DragPayload payload)
            {
                return IsFor(payload) && _window.MayTake(payload);
            }

            public void Light(bool isLit)
            {
            }

            public void Drop(in DragPayload payload)
            {
                if (IsFor(payload))
                {
                    _window._orders.Move(payload, _window._bag, AnySlot);
                }
            }

            /// <summary>An item of elsewhere: one of this bag is there already.</summary>
            private bool IsFor(in DragPayload payload)
            {
                return payload.Kind == DragKind.Item && !payload.Container.Equals(_window._bag);
            }
        }

        /// <summary>One slot of the bag or of the equipment, as the player uses it.</summary>
        private sealed class Place : IDropTarget, ICardSlot
        {
            private readonly InventoryController _window;
            private readonly ItemSlotView _view;
            private readonly ItemContainerRef _container;
            private readonly int _index;

            public Place(InventoryController window, ItemSlotView view, in ItemContainerRef container, int index)
            {
                _window = window;
                _view = view;
                _container = container;
                _index = index;
                Rect = view.Rect;
                var slot = view.Slot;
                slot.Clicked = OnClicked;
                slot.ShiftClicked = () => window.ToStash(this);
                slot.IsShiftHeld = () => window._controls.IsShiftHeld;
                slot.DragStarted = () => window.StartDrag(this);
                slot.DragMoved = window._drag.MoveTo;
                slot.DragEnded = window._drag.Release;
                slot.Dropped = () => window._drag.DropOn(this);
            }

            public RectTransform Rect { get; }

            public ShownItem Item => _window._isClosed ? default : _view.Item;

            public bool IsWorn => _container.Kind == ContainerKind.Equipment;

            /// <summary>A worn item locks as a bag item does (Yura, 2026-12-12).</summary>
            public bool CanLock => true;

            /// <summary>A Shift+click sends it to the stash; the card says so in the hub, where the stash is at hand.</summary>
            public string ShiftTarget => _window._items.Snapshot.Value.IsInHub ? "the stash" : "";

            public bool IsRepeatedClick => _view.Slot.IsRepeatedClick;

            /// <summary>The object a drag starts from.</summary>
            public GameObject Origin => _view.Slot.gameObject;

            /// <summary>What the slot shows.</summary>
            public DragPayload Seen => new DragPayload(_window.Character, _container, _index, _view.Item.Id, _view.Item.Instance);

            /// <summary>Whether a payload is what the slot shows.</summary>
            public bool Shows(in DragPayload payload)
            {
                return IsHere(payload) && payload.ItemId == _view.Item.Id && payload.Instance == _view.Item.Instance;
            }

            public bool Accepts(in DragPayload payload)
            {
                return IsFor(payload) && _window.MayTake(payload)
                    && (!IsWorn || (payload.Character == _window.Character && _window.MayHold(payload.ItemId, default(EquipmentLayout).KindAt(_index))));
            }

            public void Light(bool isLit)
            {
                _view.Slot.ShowLit(isLit);
            }

            public void Drop(in DragPayload payload)
            {
                if (IsFor(payload) && _window._orders.IsStill(Seen))
                {
                    _window._orders.Move(payload, _container, _index);
                }
            }

            public void ToggleLock()
            {
                _window._orders.SetLock(_container, _index, _view.Item.Id, !_view.Item.IsLocked);
            }

            private void OnClicked(PointerEventData.InputButton button)
            {
                if (_view.Item.IsNone)
                {
                    return;
                }

                if (button == PointerEventData.InputButton.Left)
                {
                    _window._card.Toggle(this);
                }
                else if (button == PointerEventData.InputButton.Right)
                {
                    _window.Use(this);
                }
            }

            /// <summary>An item of elsewhere that fits, whoever's it is.</summary>
            private bool IsFor(in DragPayload payload)
            {
                return payload.Kind == DragKind.Item
                    && !IsHere(payload)
                    && (!IsWorn || _window.Fits(payload.ItemId, default(EquipmentLayout).KindAt(_index)));
            }

            private bool IsHere(in DragPayload payload)
            {
                return payload.Slot == _index && payload.Container.Equals(_container);
            }
        }
    }
}
