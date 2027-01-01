using System;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// A name on a page of the wiki, on its prefab: a link to an open entry (the link color, the chosen one under the pointer, a
    /// left click tells the owner), a plain one, or "???" for what is closed. It is as wide as its text, so only the name takes the
    /// click; one cut with an ellipsis is whole in its tooltip.
    /// </summary>
    public sealed class LinkView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        // TextMeshPro gives a preferred width a hundredth wider than the text.
        private const float Excess = 0.02f;

        public TMP_Text Text = null!;
        public FullNameTip Tip = null!;

        private UiConfig _config = null!;
        private Action<ContentId, WikiTab> _clicked = null!;
        private WikiTab _tab;
        private Color _color;
        private bool _isHovered;

        /// <summary>The entry a click opens; none for a plain or a closed name.</summary>
        public ContentId Target { get; private set; }

        /// <summary>Once, when the view is made.</summary>
        /// <param name="clicked">Takes the entry and the tab it is on.</param>
        public void Attach(UiConfig config, Tooltip tooltip, Action<ContentId, WikiTab> clicked)
        {
            _config = config;
            _clicked = clicked;
            Tip.Attach(tooltip);
        }

        /// <param name="width">The room for the name.</param>
        public void ShowLink(string name, ContentId target, WikiTab tab, float width)
        {
            Draw(name, _config.LinkColor, target, tab, width);
        }

        public void ShowPlain(string name, float width)
        {
            Draw(name, _config.TextColor, default, WikiTab.None, width);
        }

        /// <summary>What is closed, or a word that there is nothing.</summary>
        public void ShowMuted(string name, float width)
        {
            Draw(name, _config.DisabledTextColor, default, WikiTab.None, width);
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            _isHovered = true;
            DrawColor();
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            _isHovered = false;
            DrawColor();
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left && !Target.IsNone)
            {
                _clicked(Target, _tab);
            }
        }

        private void Draw(string name, Color color, ContentId target, WikiTab tab, float width)
        {
            Target = target;
            _tab = tab;
            _color = color;
            Text.SetText(name);
            var rect = Text.rectTransform;
            float needed = Mathf.Ceil(Text.preferredWidth - Excess);
            // A unit more, past its room too: a width just as wide as the text may cut it.
            rect.sizeDelta = new Vector2(needed <= width ? needed + 1f : width, rect.sizeDelta.y);
            DrawColor();
            Tip.Refresh();
        }

        private void DrawColor()
        {
            Text.color = _isHovered && !Target.IsNone ? _config.ChosenColor : _color;
        }

        // A hidden one doesn't hear that the pointer left.
        private void OnDisable()
        {
            _isHovered = false;
        }
    }
}
