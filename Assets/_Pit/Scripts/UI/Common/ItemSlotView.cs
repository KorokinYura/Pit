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
        private bool _isDrawn;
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
            _drawn = default;
            _held = default;
            _tipItem = default;
            Item = default;
            Slot.Forget();
        }

        public void Show(in SlotItem item)
        {
            Show(item, default);
        }

        /// <param name="held">
        /// An item of another slot that takes this one too (a two-handed weapon in the off hand), drawn darker while this
        /// one is empty; default for none. It is no item of this slot: <see cref="Item"/> stays empty, so it doesn't drag
        /// and takes no clicks, and its hover shows it as an item of elsewhere.
        /// </param>
        public void Show(in SlotItem item, in SlotItem held)
        {
            if (_isDrawn && item.Equals(_drawn) && held.Equals(_held))
            {
                return;
            }

            _isDrawn = true;
            _drawn = item;
            _held = held;
            Item = new ShownItem(item.Id, item.Instance, item.Level, item.IsLocked, _place);
            bool showsHeld = Item.IsNone && !held.Id.IsNone;
            _tipItem = showsHeld ? new ShownItem(held.Id, held.Instance, held.Level) : Item;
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

        private void OnHovered(bool isOver)
        {
            if (isOver)
            {
                _itemTooltip.Show(Rect, Rect, _tipItem, _kind);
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
