using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Wiki
{
    /// <summary>A row of the items' list: the item's slot before its name. A click on the slot is one on the row.</summary>
    public sealed class WikiItemRowView : WikiRowView
    {
        public WikiSlotView Slot = null!;

        // As drawn in the slot; none for a closed one or nothing yet.
        private ContentId _item;
        private bool _isSlotDrawn;

        public override void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            Slot.Attach(config, looks, tooltip, itemTooltip, (_, _) => Button.onClick.Invoke());
            base.Attach(config, looks, tooltip, itemTooltip);
        }

        public override void Show(in WikiEntry entry, bool isChosen)
        {
            base.Show(entry, isChosen);
            var item = entry.IsOpen ? entry.Id : default;
            if (_isSlotDrawn && item == _item)
            {
                return;
            }

            _isSlotDrawn = true;
            _item = item;
            if (item.IsNone)
            {
                Slot.ShowClosed();
            }
            else
            {
                Slot.Show(item);
            }
        }

        public override void Forget()
        {
            base.Forget();
            _isSlotDrawn = false;
        }
    }
}
