using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Enhancing
{
    /// <summary>
    /// A character's enhancement window, or the stash's (keyed by the stash's entity, its items and scrolls the stash's):
    /// an item and a scroll are dragged into its places, or the scroll is picked from the bag's (the stash's), and Enhance
    /// sends one attempt, after a question when it could break the item. Until a tick has handled
    /// it nothing more is sent and the places stay; then the line tells how it ended. An item or a scroll that is no
    /// longer where it was seen leaves its place.
    /// </summary>
    public sealed class EnhancementController : IWindow
    {
        private readonly EnhancementView _view;
        private readonly EnhancementReader _reader;
        private readonly ItemOrders _orders;
        private readonly EnhancementChoice _choice;
        private readonly ContentAssetIndex _assets;
        private readonly UiDrag _drag;
        private readonly ConfirmDialog _confirm;
        private readonly Place _itemPlace;
        private readonly Place _scrollPlace;
        // What is in the places, and what goes there next: at once, or after the attempt under way.
        private DragPayload _item;
        private DragPayload _scroll;
        private DragPayload _nextItem;
        private DragPayload _nextScroll;
        private EnhancementLine _line;
        // The attempt under way, held by the character until a tick has run, and the item's level when it was sent.
        private readonly TickHold<Entity> _attempt;
        private int _sentLevel;
        private bool _isClosed;

        public EnhancementController(EnhancementView view, Entity character, EnhancementReader reader, TickClock clock, ItemOrders orders, EnhancementChoice choice, ContentAssetIndex assets, UiDrag drag, ConfirmDialog confirm)
        {
            _view = view;
            Character = character;
            _reader = reader;
            _attempt = new TickHold<Entity>(clock);
            _orders = orders;
            _choice = choice;
            _assets = assets;
            _drag = drag;
            _confirm = confirm;
            view.ScrollPicked = PickScroll;
            view.EnhanceClicked = Enhance;
            Draw();
            // Last: a window that couldn't be made leaves no target behind.
            _itemPlace = new Place(this, view.ItemSlot, false);
            _scrollPlace = new Place(this, view.ScrollSlot, true);
            drag.Add(_itemPlace);
            drag.Add(_scrollPlace);
        }

        public WindowId Id => WindowId.Enhancement;

        public WindowKind Kind => WindowKind.Character;

        public Entity Character { get; }

        public void Refresh(float now)
        {
            Draw();
        }

        public void Close()
        {
            _isClosed = true;
            _drag.Remove(_itemPlace);
            _drag.Remove(_scrollPlace);
        }

        private void Draw()
        {
            _reader.ReadItems();
            if (_attempt.HasLetGo())
            {
                EndAttempt();
            }

            if (_choice.TryTakeScroll(Character, out var chosen))
            {
                _nextScroll = chosen;
            }

            Show();
        }

        /// <summary>Puts what waits for it into the places, takes what is gone out of them, and draws.</summary>
        private void Show()
        {
            bool isPut = !_attempt.IsAny && (_nextItem.Kind != DragKind.None || _nextScroll.Kind != DragKind.None);
            if (isPut)
            {
                _item = _nextItem.Kind != DragKind.None ? _nextItem : _item;
                _scroll = _nextScroll.Kind != DragKind.None ? _nextScroll : _scroll;
                _nextItem = default;
                _nextScroll = default;
            }

            _item = IsThere(_item) ? _item : default;
            _scroll = IsThere(_scroll) ? _scroll : default;
            _reader.Read(_item, _scroll);
            if (isPut)
            {
                SayRefusal(_reader.Snapshot.Value.Refusal);
            }

            _view.Draw(_reader.Snapshot, _line, _attempt.IsAny);
        }

        /// <summary>Says why not; with nothing against it, no longer says why not before.</summary>
        private void SayRefusal(string? reason)
        {
            if (reason != null)
            {
                _line = new EnhancementLine(reason);
            }
            else if (_line.Kind == EnhancementLineKind.Refused)
            {
                _line = default;
            }
        }

        private bool IsThere(in DragPayload seen)
        {
            var now = _reader.Find(seen);
            return now.Id == seen.ItemId && now.Instance == seen.Instance;
        }

        /// <summary>An item or a scroll for its place, unless it changed since it was seen.</summary>
        private void Put(in DragPayload payload, bool isScroll)
        {
            if (!_orders.IsStill(payload))
            {
                return;
            }

            if (isScroll)
            {
                _nextScroll = payload;
            }
            else
            {
                _nextItem = payload;
            }

            _reader.ReadItems();
            Show();
        }

        private void PickScroll(int bagSlot)
        {
            foreach (var scroll in _reader.Snapshot.Value.Scrolls)
            {
                if (scroll.Slot == bagSlot)
                {
                    var bag = new ItemContainerRef { Owner = Character, Kind = ContainerKind.Inventory };
                    Put(new DragPayload(Character, bag, bagSlot, scroll.Item.Id, scroll.Item.Instance), true);
                    return;
                }
            }
        }

        private void Enhance()
        {
            var item = _item;
            var scroll = _scroll;
            if (_reader.Snapshot.Value.IsRisky)
            {
                _confirm.Ask(_view, "Enhance", "If it fails, the item breaks. Enhance?", () => Send(item, scroll));
            }
            else
            {
                Send(item, scroll);
            }
        }

        /// <summary>Only what was asked about, and only while it is still so.</summary>
        private void Send(in DragPayload item, in DragPayload scroll)
        {
            var shown = _reader.Snapshot.Value;
            if (_isClosed || _attempt.IsAny || !shown.CanEnhance || !item.IsSameItemAs(_item) || !scroll.IsSameItemAs(_scroll) || !_orders.TryEnhance(item, scroll))
            {
                return;
            }

            _attempt.Hold(Character);
            _sentLevel = shown.Item.Level;
            _line = default;
            _view.Draw(_reader.Snapshot, _line, true);
        }

        /// <summary>Tells how the attempt ended: from its event, or from the item when a later tick of the frame removed that.</summary>
        private void EndAttempt()
        {
            // The item was taken out of its place meanwhile (moved away): nothing to tell.
            if (_item.Kind == DragKind.None)
            {
                return;
            }

            var now = _reader.Find(_item);
            // An item that was fresh has an instance now.
            bool isSame = now.Id == _item.ItemId && (now.Instance == _item.Instance || _item.Instance == Entity.Null);
            if (_reader.TryFindResult(_item, out var result))
            {
                _line = result.Outcome switch
                {
                    EnhanceOutcome.Succeeded => new EnhancementLine(EnhancementLineKind.Enhanced, result.Level),
                    EnhanceOutcome.Destroyed => new EnhancementLine(result.BagCrystalCount, result.StashCrystalCount),
                    _ => new EnhancementLine(EnhancementLineKind.Kept),
                };
                isSame &= result.Outcome != EnhanceOutcome.Destroyed;
            }
            else if (isSame && now.Level > _sentLevel)
            {
                _line = new EnhancementLine(EnhancementLineKind.Enhanced, now.Level);
            }
            else if (_reader.IsGone(_item.Instance))
            {
                _line = new EnhancementLine(EnhancementLineKind.Broken);
            }

            _item = isSame ? new DragPayload(Character, _item.Container, _item.Slot, _item.ItemId, now.Instance) : default;
        }

        /// <summary>Where an item, or a scroll, is dropped. It sends nothing.</summary>
        private sealed class Place : IDropTarget
        {
            private readonly EnhancementController _window;
            private readonly ItemSlotView _view;
            private readonly bool _isScroll;

            public Place(EnhancementController window, ItemSlotView view, bool isScroll)
            {
                _window = window;
                _view = view;
                _isScroll = isScroll;
                view.Slot.Dropped = () => window._drag.DropOn(this);
            }

            public bool Accepts(in DragPayload payload)
            {
                return FindRefusal(payload) == null;
            }

            public void Light(bool isLit)
            {
                _view.Slot.ShowLit(isLit);
            }

            public void Drop(in DragPayload payload)
            {
                var refusal = FindRefusal(payload);
                if (refusal == null)
                {
                    _window.Put(payload, _isScroll);
                }
                else
                {
                    _window.SayRefusal(refusal);
                    _window.Show();
                }
            }

            /// <summary>Why it can't take it, whatever the other place holds.</summary>
            private string? FindRefusal(in DragPayload payload)
            {
                if (payload.Kind != DragKind.Item)
                {
                    return _isScroll ? "Only a scroll goes here." : "Only an item goes here.";
                }

                if (payload.Character != _window.Character)
                {
                    return _window._reader.OthersRefusal;
                }

                var item = _window._assets.TryGetItem(payload.ItemId, out var asset) ? asset : null;
                if (_isScroll)
                {
                    return item != null && item.Kind == ItemKind.Scroll ? null : "Only a scroll goes here.";
                }

                return item != null && item.MaxEnhancementLevel > 0 ? null : "This item can't be enhanced.";
            }
        }
    }
}
