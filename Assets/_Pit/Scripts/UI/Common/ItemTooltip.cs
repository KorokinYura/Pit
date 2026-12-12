using System.Text;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>The tooltip of a slot with an item, wherever it is: the item's name and stats; its card has the rest.</summary>
    public sealed class ItemTooltip
    {
        private readonly Tooltip _tooltip;
        private readonly ItemText _text;
        private readonly StringBuilder _body = new StringBuilder();
        private RectTransform? _over;
        private EquipmentSlotKind _kind;
        private ShownItem _item;

        public ItemTooltip(Tooltip tooltip, ItemText text)
        {
            _tooltip = tooltip;
            _text = text;
        }

        /// <param name="hovered">The slot.</param>
        /// <param name="over">The rect the tooltip stands over.</param>
        /// <param name="kind">What goes into the slot, which it says while the slot is empty; None for anything.</param>
        public void Show(RectTransform hovered, RectTransform over, in ShownItem item, EquipmentSlotKind kind = EquipmentSlotKind.None)
        {
            _over = over;
            _kind = kind;
            _item = item;
            if (item.IsNone && kind == EquipmentSlotKind.None)
            {
                _tooltip.ShowNothing(hovered);
                return;
            }

            if (item.IsNone)
            {
                _tooltip.Show(hovered, over, _text.NameOf(kind), "");
                return;
            }

            _text.WriteStats(_body, item);
            _tooltip.Show(hovered, over, _text.NameOf(item), _text.ColorOf(item), _body);
        }

        /// <summary>What a slot holds may have changed: its tooltip, while the pointer rests on it, follows.</summary>
        public void Refresh(RectTransform slot, in ShownItem item)
        {
            if (_over != null && _tooltip.Hovered == slot && !item.Equals(_item))
            {
                Show(slot, _over, item, _kind);
            }
        }
    }
}
