using System.Text;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The tooltip of a slot with an item, wherever it is: the item's name with its type at the right, its stats and its
    /// set's line, then its grid's own lines when it has some (the shop's); its card has the rest.
    /// </summary>
    public sealed class ItemTooltip
    {
        private readonly Tooltip _tooltip;
        private readonly ItemText _text;
        private readonly StringBuilder _body = new StringBuilder();
        private RectTransform? _hovered;
        private RectTransform? _over;
        // The selected character's set pieces as written, for an item of no one's that counts them.
        private uint _selectedSets;
        private EquipmentSlotKind _kind;
        private ShownItem _item;
        private IItemTipLines? _lines;
        private int _view;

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
            Show(hovered, over, item, kind, null, 0);
        }

        /// <param name="lines">The grid's own lines under the stats, written by the slot's view index; null for none.</param>
        public void Show(RectTransform hovered, RectTransform over, in ShownItem item, EquipmentSlotKind kind, IItemTipLines? lines, int view)
        {
            _hovered = hovered;
            _over = over;
            _selectedSets = _text.SelectedSetsVersion;
            _kind = kind;
            _item = item;
            _lines = lines;
            _view = view;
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
            if (lines != null)
            {
                int length = _body.Length;
                lines.Write(view, _body.Append('\n'));
                if (_body.Length == length + 1)
                {
                    _body.Length = length;
                }
                else if (length == 0)
                {
                    _body.Remove(0, 1);
                }
            }

            _tooltip.Show(hovered, over, _text.NameOf(item), _text.ColorOf(item), _text.TypeOf(item.Id), _body);
        }

        /// <summary>
        /// Every frame, after the selected character's set pieces were read: the shown tooltip of an item of no one's in a set
        /// follows them while the pointer rests on its slot.
        /// </summary>
        public void Sync()
        {
            if (_hovered != null && _over != null && _tooltip.Hovered == _hovered && _text.CountsSelected(_item) && _text.SelectedSetsVersion != _selectedSets)
            {
                Show(_hovered, _over, _item, _kind, _lines, _view);
            }
        }

        /// <summary>What a slot holds may have changed: its tooltip, while the pointer rests on it, follows.</summary>
        /// <param name="isForced">Written again even for the same item: what the grid's own lines say may have changed (a count).</param>
        public void Refresh(RectTransform slot, in ShownItem item, bool isForced = false)
        {
            if (_over != null && _tooltip.Hovered == slot && (isForced || !item.Equals(_item)))
            {
                Show(slot, _over, item, _kind, _lines, _view);
            }
        }
    }
}
