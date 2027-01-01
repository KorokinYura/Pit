using System;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// An item with a value right of it (a drop with its chance, an ingredient with its count), on its prefab: the small slot, the
    /// name, which leads to the item's entry, and the value; a closed one is "?", "???" and "?".
    /// </summary>
    public sealed class DropRowView : ValueLineView
    {
        public WikiSlotView Slot = null!;

        private UiConfig _config = null!;

        /// <summary>Once, when the view is made.</summary>
        /// <param name="clicked">Takes the item's entry when its slot or its name is clicked.</param>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, Action<ContentId, WikiTab> clicked)
        {
            _config = config;
            AttachName(config, tooltip, clicked);
            Slot.Attach(config, looks, tooltip, itemTooltip, clicked);
        }

        public void Show(ContentId item, string name, string value)
        {
            Slot.Show(item);
            DrawLink(name, item, WikiTab.Items, value, _config.TextColor);
        }

        public void ShowClosed()
        {
            Slot.ShowClosed();
            DrawMuted(WikiEntry.ClosedName, WikiEntry.ClosedValue);
        }
    }
}
