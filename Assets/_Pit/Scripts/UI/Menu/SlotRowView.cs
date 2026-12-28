using System;
using System.Globalization;
using Pit.Commands;
using Pit.Presentation;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Menu
{
    /// <summary>A save slot's row in the menu's list: its number, its first character, the save's date, and what can be done with it.</summary>
    public sealed class SlotRowView : MonoBehaviour
    {
        private const string DateFormat = "d MMM yyyy, HH:mm";

        public TMP_Text Number = null!;
        [Tooltip("The first character's name, or that the slot is free or can't be read.")]
        public TMP_Text Name = null!;
        [Tooltip("The first character's class and level.")]
        public TMP_Text Details = null!;
        public TMP_Text Date = null!;
        [Tooltip("Only on a slot with a save.")]
        public TextButton Continue = null!;
        public TextButton NewGame = null!;
        [Tooltip("On the row itself: a name or a class that is cut, whole.")]
        public FullNameTip Tip = null!;

        /// <summary>Once, when the row is made.</summary>
        public void Draw(SlotSummary slot, ContentAssetIndex assets, UiConfig config, Tooltip tooltip, Action<SlotSummary> continued, Action<SlotSummary> started)
        {
            bool isSaved = slot.State == SlotState.Saved;
            Continue.Attach(config);
            NewGame.Attach(config);
            Tip.Attach(tooltip);
            Tip.Detail = Details;
            Continue.onClick.AddListener(() => continued(slot));
            NewGame.onClick.AddListener(() => started(slot));
            Continue.gameObject.SetActive(isSaved);
            Number.SetText("{0}", slot.Slot);
            Number.color = config.HotkeyColor;
            Details.color = config.HotkeyColor;
            Date.color = config.HotkeyColor;
            Details.SetText(isSaved ? $"{assets.ClassName(slot.ClassId)}, level {slot.Level}" : "");
            // English like the rest of the interface, whatever the system's language.
            Date.SetText(isSaved ? slot.Date.ToLocalTime().ToString(DateFormat, CultureInfo.InvariantCulture) : "");
            if (!isSaved)
            {
                // One line alone stands in the row's middle, as the number does.
                var place = Name.rectTransform.anchoredPosition;
                Name.rectTransform.anchoredPosition = new Vector2(place.x, Number.rectTransform.anchoredPosition.y);
            }

            switch (slot.State)
            {
                case SlotState.Saved:
                    Name.SetText(slot.Name);
                    Name.color = config.TextColor;
                    break;
                case SlotState.Unreadable:
                    Name.SetText("The save can't be read");
                    Name.color = config.WarningColor;
                    break;
                default:
                    Name.SetText("Free slot");
                    Name.color = config.DisabledTextColor;
                    break;
            }
        }
    }
}
