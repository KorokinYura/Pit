using System;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>A name on a page and the value at its line's right end, to which the name gives way: what a plain line and an item's row share.</summary>
    public abstract class ValueLineView : MonoBehaviour
    {
        public LinkView Name = null!;
        [Tooltip("Right aligned, never cut.")]
        public TMP_Text Value = null!;
        [Tooltip("Between the name and the value at least.")]
        public float Gap;

        private UiConfig _config = null!;

        protected void AttachName(UiConfig config, Tooltip tooltip, Action<ContentId, WikiTab> clicked)
        {
            _config = config;
            Name.Attach(config, tooltip, clicked);
        }

        protected void DrawLink(string name, ContentId target, WikiTab tab, string value, Color valueColor)
        {
            DrawValue(value, valueColor);
            Name.ShowLink(name, target, tab, RoomForName(value));
        }

        protected void DrawPlain(string name)
        {
            DrawValue("", _config.TextColor);
            Name.ShowPlain(name, RoomForName(""));
        }

        /// <summary>What is closed, or words that there is nothing.</summary>
        protected void DrawMuted(string name, string value)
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
