using System;
using Pit.ContentAssets;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Menu
{
    /// <summary>A work in the menu's credits: its title and author, its license and its source as links, and what we changed in it.</summary>
    public sealed class CreditRowView : MonoBehaviour
    {
        public TMP_Text Title = null!;
        public TMP_Text Author = null!;
        [Tooltip("Under the others, wrapped, as high as its text; hidden without changes.")]
        public TMP_Text Changes = null!;
        [Tooltip("Under the changes, to the row's end.")]
        public float ChangesBottom;
        [Tooltip("Named as the license; opens its text.")]
        public TextButton License = null!;
        [Tooltip("Opens the page the work is from.")]
        public TextButton Source = null!;
        [Tooltip("Around the title and the author alone, or it would write over a link's: one that is cut, whole.")]
        public FullNameTip Tip = null!;
        public HoverTip LicenseTip = null!;
        public HoverTip SourceTip = null!;

        /// <summary>Once, when the row is made and shown.</summary>
        /// <param name="opened">Gets the address of a clicked link.</param>
        /// <returns>The row's height.</returns>
        public float Draw(CreditEntry credit, UiConfig config, Tooltip tooltip, Action<string> opened)
        {
            License.Attach(config);
            Source.Attach(config);
            Tip.Attach(tooltip);
            Tip.Detail = Author;
            LicenseTip.Attach(tooltip, credit.LicenseUrl, "");
            SourceTip.Attach(tooltip, credit.SourceUrl, "");
            License.onClick.AddListener(() => opened(credit.LicenseUrl));
            Source.onClick.AddListener(() => opened(credit.SourceUrl));
            Title.SetText(credit.Title);
            Title.color = config.TextColor;
            Author.SetText($"by {credit.Author}");
            Author.color = config.HotkeyColor;
            License.Label.SetText(credit.License);
            Changes.color = config.HotkeyColor;

            var row = (RectTransform)transform;
            bool isChanged = credit.Changes.Length > 0;
            Changes.gameObject.SetActive(isChanged);
            if (isChanged)
            {
                Changes.SetText($"Changes: {credit.Changes}");
                var place = Changes.rectTransform;
                // Whole units, or the rows under it leave the pixels.
                float height = Mathf.Ceil(Changes.GetPreferredValues(Changes.text, place.rect.width, 0f).y);
                place.sizeDelta = new Vector2(place.sizeDelta.x, height);
                row.sizeDelta = new Vector2(row.sizeDelta.x, height - place.anchoredPosition.y + ChangesBottom);
            }

            return row.sizeDelta.y;
        }
    }
}
