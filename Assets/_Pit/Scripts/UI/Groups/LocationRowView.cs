using Pit.Presentation.Roster;
using Pit.Sim.Locations;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Groups
{
    /// <summary>
    /// A location of the groups window's list: a button with its name. A boss location's is taller, with its key and how many the group
    /// has under the name; without one it is off, and its tooltip says why. It writes only what changed.
    /// </summary>
    public sealed class LocationRowView : MonoBehaviour
    {
        public TextButton Control = null!;
        [Tooltip("The key's line: a child of the button's label, just under it, so it goes down with the pressed button.")]
        public TMP_Text Key = null!;
        [Tooltip("Why the button is off.")]
        public HoverTip Tip = null!;
        [Tooltip("The row's height in the list.")]
        public LayoutElement Box = null!;
        [Tooltip("The height of an ordinary location's row, in canvas units.")]
        public float Height;
        [Tooltip("The height of a boss location's row, in canvas units: the name in the upper half, the key in the lower.")]
        public float KeyHeight;

        private Color _usableColor = Color.white;
        private Color _disabledColor = Color.white;
        private int _keyCount;

        /// <summary>The location drawn; the default for none.</summary>
        public SendableLocation Location { get; private set; }

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect the tooltip stands right of.</param>
        public void Attach(UiConfig config, Tooltip tooltip, RectTransform beside)
        {
            Control.Attach(config);
            _usableColor = config.TextColor;
            _disabledColor = config.DisabledTextColor;
            Tip.Attach(tooltip, "", "", beside);
        }

        /// <param name="keyCount">How many keys the group has for it; of no meaning for a location without one.</param>
        public void Show(in SendableLocation location, int keyCount)
        {
            gameObject.SetActive(true);
            bool isNew = location.Id != Location.Id || location.DisplayName != Location.DisplayName || location.KeyName != Location.KeyName;
            Location = location;
            if (isNew)
            {
                Control.Label.SetText(location.DisplayName);
                MakeRoom(location.NeedsKey);
            }

            if (location.NeedsKey && (isNew || keyCount != _keyCount))
            {
                _keyCount = keyCount;
                Key.SetText($"{location.KeyName}: {keyCount}");
            }

            bool canGo = !location.NeedsKey || keyCount > 0;
            Control.interactable = canGo;
            Key.color = canGo ? _usableColor : _disabledColor;
            Tip.Say(canGo ? "" : location.DisplayName, canGo ? "" : LocationRefusals.NoKey);
        }

        /// <summary>For a pooled window's next opening: nothing drawn.</summary>
        public void Forget()
        {
            Location = default;
            gameObject.SetActive(false);
        }

        /// <summary>The name in the whole row, or in its upper half over the key's line.</summary>
        private void MakeRoom(bool hasKey)
        {
            Box.preferredHeight = hasKey ? KeyHeight : Height;
            Control.Label.rectTransform.anchorMin = new Vector2(0f, hasKey ? 0.5f : 0f);
            Key.gameObject.SetActive(hasKey);
        }
    }
}
