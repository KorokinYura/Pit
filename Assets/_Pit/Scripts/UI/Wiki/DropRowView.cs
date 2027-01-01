using System;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>An item with a value right of it (a drop with its chance), on its prefab: the small slot, the name, which gives way to the value, and the value; a closed one is "?", "???" and "?".</summary>
    public sealed class DropRowView : MonoBehaviour
    {
        private const string ClosedValue = "?";

        public WikiSlotView Slot = null!;
        public LinkView Name = null!;
        [Tooltip("Right aligned, never cut.")]
        public TMP_Text Value = null!;
        [Tooltip("Between the name and the value at least.")]
        public float Gap;

        private UiConfig _config = null!;

        /// <summary>Once, when the view is made.</summary>
        /// <param name="clicked">Takes the item's entry when its name is clicked.</param>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, Action<ContentId, WikiTab> clicked)
        {
            _config = config;
            Slot.Attach(config, looks, tooltip, itemTooltip);
            Name.Attach(config, tooltip, clicked);
        }

        public void Show(ContentId item, string name, string value)
        {
            Slot.Show(item);
            DrawValue(value, _config.TextColor);
            Name.ShowLink(name, item, WikiTab.Items, RoomForName());
        }

        public void ShowClosed()
        {
            Slot.ShowClosed();
            DrawValue(ClosedValue, _config.DisabledTextColor);
            Name.ShowClosed(RoomForName());
        }

        private void DrawValue(string value, Color color)
        {
            Value.SetText(value);
            Value.color = color;
        }

        private float RoomForName()
        {
            var value = Value.rectTransform;
            return value.anchoredPosition.x + value.rect.width - Mathf.Ceil(Value.preferredWidth) - Gap - Name.Text.rectTransform.anchoredPosition.x;
        }
    }
}
