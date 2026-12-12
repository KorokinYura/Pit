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
        private bool _isDrawn;

        /// <summary>As drawn.</summary>
        public ShownItem Item { get; private set; }

        public RectTransform Rect => Slot.Rect;

        /// <summary>Once, before the first draw: a slot of a bag.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _place = ItemPlace.Inventory;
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
            Item = default;
            Slot.Forget();
        }

        public void Show(in SlotItem item)
        {
            if (_isDrawn && item.Equals(_drawn))
            {
                return;
            }

            _isDrawn = true;
            _drawn = item;
            Item = new ShownItem(item.Id, item.Instance, item.Level, item.IsLocked, _place);
            Slot.Show(Item.IsNone
                ? _looks.Empty(_silhouette)
                : _looks.LookOf(default, item.Id, item.Count > 1 ? item.Count : SlotLook.NoCount, isLocked: item.IsLocked, level: item.Level));
            _itemTooltip.Refresh(Rect, Item);
        }

        private void OnHovered(bool isOver)
        {
            if (isOver)
            {
                _itemTooltip.Show(Rect, Rect, Item, _kind);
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
