using Pit.Presentation.Items;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// A slot of an inventory or of the equipment, or one that only shows an item of theirs: it draws the item it was told
    /// of, and shows its tooltip while the pointer rests on it. It writes only what changed and decides nothing.
    /// </summary>
    public sealed class ItemSlotView : MonoBehaviour
    {
        public SlotView Slot = null!;

        private SlotLooks _looks = null!;
        private Tooltip _tooltip = null!;
        private ItemTooltip _itemTooltip = null!;
        private ItemPlace _place;
        private EquipmentSlotKind _kind;
        private Sprite? _silhouette;
        private SlotItem _drawn;
        private SlotItem _held;
        private WornSets _sets;
        private bool _isDrawn;
        private bool _isDimmed;
        private bool _isKnown;
        private IItemTipLines? _lines;
        private int _view;
        // What the hover shows: the slot's item, or the one of another slot drawn darker in it.
        private ShownItem _tipItem;

        /// <summary>As drawn.</summary>
        public ShownItem Item { get; private set; }

        public RectTransform Rect => Slot.Rect;

        /// <summary>Once, before the first draw: a slot of a bag.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            Attach(config, looks, tooltip, itemTooltip, ItemPlace.Inventory);
        }

        /// <summary>Once, before the first draw: a slot of a bag or of the stash.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, ItemPlace place)
        {
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _place = place;
            Slot.Attach(config);
            Slot.Hovered = OnHovered;
        }

        /// <summary>Once, before the first draw: a slot of a grid with its own tooltip lines (the shop's), which tells its place with each item.</summary>
        /// <param name="view">The slot's index among its grid's views, which the lines are written by.</param>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, IItemTipLines lines, int view)
        {
            Attach(config, looks, tooltip, itemTooltip, ItemPlace.Elsewhere);
            _lines = lines;
            _view = view;
            Slot.IsDraggable = false;
        }

        /// <summary>Once, before the first draw: a slot of the equipment, which shows what goes into it while it is empty.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, EquipmentSlotKind kind, Sprite silhouette)
        {
            Attach(config, looks, tooltip, itemTooltip);
            _place = ItemPlace.Equipment;
            _kind = kind;
            _silhouette = silhouette;
        }

        /// <summary>Once, before the first draw: a slot that only shows an item of elsewhere.</summary>
        /// <param name="silhouette">What it shows while it is empty; null for nothing.</param>
        public void AttachShown(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, Sprite? silhouette)
        {
            Attach(config, looks, tooltip, itemTooltip);
            _place = ItemPlace.Elsewhere;
            _silhouette = silhouette;
            Slot.IsDraggable = false;
        }

        /// <summary>For a pooled window's next opening: it shows nothing until it is told of an item, which it then draws.</summary>
        public void Forget()
        {
            _isDrawn = false;
            _isDimmed = false;
            _isKnown = false;
            _drawn = default;
            _held = default;
            _sets = default;
            _tipItem = default;
            Item = default;
            Slot.Forget();
        }

        public void Show(in SlotItem item)
        {
            Show(item, default, default);
        }

        /// <param name="held">
        /// An item of another slot that takes this one too (a two-handed weapon in the off hand), drawn darker while this
        /// one is empty; default for none. It is no item of this slot: <see cref="Item"/> stays empty, so it doesn't drag
        /// and takes no clicks, and its hover shows it as an item of elsewhere.
        /// </param>
        /// <param name="sets">The set pieces the items' owner wears, which their texts count; default for an item of no one's.</param>
        public void Show(in SlotItem item, in SlotItem held, in WornSets sets)
        {
            bool isKnown = _looks.TeachesKnown(item.Id);
            if (_isDrawn && item.Equals(_drawn) && held.Equals(_held) && sets.Equals(_sets) && isKnown == _isKnown)
            {
                return;
            }

            _isDrawn = true;
            _isKnown = isKnown;
            _drawn = item;
            _held = held;
            _sets = sets;
            Item = new ShownItem(item.Id, item.Instance, item.Level, item.IsLocked, _place, sets);
            bool showsHeld = Item.IsNone && !held.Id.IsNone;
            _tipItem = showsHeld ? new ShownItem(held.Id, held.Instance, held.Level, sets: sets) : Item;
            if (showsHeld)
            {
                Slot.Show(_looks.LookOf(default, held.Id, isDimmed: true, level: held.Level));
            }
            else
            {
                Slot.Show(Item.IsNone
                    ? _looks.Empty(_silhouette)
                    : _looks.LookOf(default, item.Id, item.Count > 1 ? item.Count : SlotLook.NoCount, isLocked: item.IsLocked, level: item.Level));
            }

            _itemTooltip.Refresh(Rect, _tipItem);
        }

        /// <summary>A slot of a grid with its own lines: the item at a place, which says what a right click does with it.</summary>
        /// <param name="isDimmed">Drawn darker: nothing can be done with it there (a locked item keeps its padlock).</param>
        public void ShowAt(in SlotItem item, ItemPlace place, bool isDimmed)
        {
            bool isKnown = _looks.TeachesKnown(item.Id);
            if (_isDrawn && item.Equals(_drawn) && place == _place && isDimmed == _isDimmed && isKnown == _isKnown)
            {
                return;
            }

            _isDrawn = true;
            _isKnown = isKnown;
            _drawn = item;
            _place = place;
            _isDimmed = isDimmed;
            Item = new ShownItem(item.Id, item.Instance, item.Level, item.IsLocked, place);
            _tipItem = Item;
            Slot.Show(Item.IsNone
                ? _looks.Empty(null)
                : _looks.LookOf(default, item.Id, item.Count > 1 ? item.Count : SlotLook.NoCount, isDimmed: isDimmed, isLocked: item.IsLocked, level: item.Level));
            _itemTooltip.Refresh(Rect, _tipItem, _lines != null);
        }

        /// <summary>What its grid's own tooltip lines say changed (a count): the tooltip, while the pointer rests on it, follows.</summary>
        public void RefreshTip()
        {
            _itemTooltip.Refresh(Rect, _tipItem, true);
        }

        private void OnHovered(bool isOver)
        {
            if (isOver)
            {
                _itemTooltip.Show(Rect, Rect, _tipItem, _kind, _lines, _view);
            }
            else
            {
                _tooltip.Hide();
            }
        }

        // A hidden one doesn't hear that the pointer left; the tooltip may be gone before it, with the scene.
        private void OnDisable()
        {
            if (_tooltip != null && _tooltip.Hovered == Rect)
            {
                _tooltip.Hide();
            }
        }
    }
}
