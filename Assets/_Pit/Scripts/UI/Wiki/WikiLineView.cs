using System;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>A line of a page, on its prefab: a name, which gives way to the value at the line's right end when it has one.</summary>
    public class WikiLineView : MonoBehaviour
    {
        public LinkView Name = null!;
        [Tooltip("Right aligned, never cut.")]
        public TMP_Text Value = null!;
        [Tooltip("Between the name and the value at least.")]
        public float Gap;

        private UiConfig _config = null!;

        protected virtual Color ValueColor => _config.DigitColor;

        protected UiConfig Config => _config;

        /// <summary>Once, when the view is made.</summary>
        /// <param name="clicked">Takes the entry a clicked name leads to, and its tab.</param>
        public void Attach(UiConfig config, Tooltip tooltip, Action<ContentId, WikiTab> clicked)
        {
            _config = config;
            Name.Attach(config, tooltip, clicked);
        }

        public void ShowLink(string name, ContentId target, WikiTab tab, string value = "")
        {
            DrawValue(value, ValueColor);
            Name.ShowLink(name, target, tab, RoomForName(value));
        }

        public void ShowPlain(string name, string value = "")
        {
            DrawValue(value, ValueColor);
            Name.ShowPlain(name, RoomForName(value));
        }

        /// <summary>Words that say there is nothing.</summary>
        public void ShowMuted(string words)
        {
            DrawMuted(words, "");
        }

        /// <param name="value">What stands for its value; empty for a line without one.</param>
        public void ShowClosed(string value)
        {
            DrawMuted(WikiEntry.ClosedName, value);
        }

        private void DrawMuted(string name, string value)
        {
            DrawValue(value, _config.DisabledTextColor);
            Name.ShowMuted(name, RoomForName(value));
        }

        private void DrawValue(string value, Color color)
        {
            Value.SetText(value);
            Value.color = color;
        }

        private float RoomForName(string value)
        {
            var place = Value.rectTransform;
            float taken = value.Length == 0 ? 0f : Mathf.Ceil(Value.preferredWidth) + Gap;
            return place.anchoredPosition.x + place.rect.width - taken - Name.Text.rectTransform.anchoredPosition.x;
        }
    }
}
