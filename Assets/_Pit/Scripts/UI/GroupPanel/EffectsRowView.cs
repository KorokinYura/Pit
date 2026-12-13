using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// A member's buffs and debuffs, right of the panel: so many icons, and the number of the others. It writes only what
    /// changed, decides nothing and is reused for any member.
    /// </summary>
    public sealed class EffectsRowView : MonoBehaviour
    {
        [Tooltip("An inactive icon; the row makes its icons from it.")]
        public EffectIconView Template = null!;
        [Tooltip("How many more there are.")]
        public TMP_Text More = null!;

        private readonly List<EffectIconView> _icons = new List<EffectIconView>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private ContentFacts _facts = null!;
        private Tooltip _tooltip = null!;
        private int _shown;
        private int _more;

        /// <summary>Every icon made so far; those past the effects are hidden.</summary>
        public IReadOnlyList<EffectIconView> Icons => _icons;

        /// <summary>Whether there is anything to see.</summary>
        public bool HasIcons => _shown > 0;

        /// <summary>As wide as what it shows.</summary>
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, ContentFacts facts, Tooltip tooltip)
        {
            _config = config;
            _assets = assets;
            _facts = facts;
            _tooltip = tooltip;
            More.color = config.DigitColor;
            More.gameObject.SetActive(false);
        }

        /// <param name="isShown">Whether the player wants to see this group's effects.</param>
        public void Show(RosterSnapshot roster, in RosterCharacter member, bool isShown)
        {
            gameObject.SetActive(true);
            int count = isShown ? member.EffectCount : 0;
            int shown = Mathf.Min(count, _config.MaxEffectIcons);
            for (int i = 0; i < shown; i++)
            {
                if (i == _icons.Count)
                {
                    MakeIcon();
                }

                _icons[i].Show(roster.EffectOf(member, i));
            }

            for (int i = shown; i < _icons.Count; i++)
            {
                _icons[i].Hide();
            }

            DrawMore(shown, count - shown);
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            gameObject.SetActive(false);
            foreach (var icon in _icons)
            {
                icon.Hide();
            }
        }

        private void DrawMore(int shown, int more)
        {
            if (shown == _shown && more == _more)
            {
                return;
            }

            if (more != _more)
            {
                More.gameObject.SetActive(more > 0);
                More.SetText("+{0}", more);
            }

            _shown = shown;
            _more = more;
            float width = shown * _config.EffectIconPitch;
            var text = More.rectTransform;
            text.anchoredPosition = new Vector2(width, text.anchoredPosition.y);
            Rect.sizeDelta = new Vector2(more > 0 ? width + text.rect.width : width, Rect.sizeDelta.y);
        }

        private void MakeIcon()
        {
            var icon = Instantiate(Template, Template.transform.parent, false);
            icon.Attach(_assets, _facts, _tooltip, Rect);
            var rect = (RectTransform)icon.transform;
            rect.anchoredPosition = new Vector2(_icons.Count * _config.EffectIconPitch, rect.anchoredPosition.y);
            _icons.Add(icon);
        }
    }
}
