using System;
using System.Text;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.TopBar
{
    /// <summary>
    /// The top bar's prefab, a strip at the screen's top center under every window: the player's gold and the characters in
    /// groups of the limit, each with a tooltip hanging below the bar, and at its right end the gear that opens the settings
    /// window. It writes only what changed and decides nothing.
    /// </summary>
    public sealed class TopBarView : MonoBehaviour
    {
        private const string GoldName = "Gold";
        private const string CharactersName = "Characters";
        private const string SettingsName = "Settings";

        [Tooltip("The player's gold, right of its coin.")]
        public TMP_Text Gold = null!;
        public PixelText GoldPixels = null!;
        public HoverTip GoldTip = null!;
        [Tooltip("The characters in groups and the limit: \"3/4\".")]
        public TMP_Text Characters = null!;
        public PixelText CharactersPixels = null!;
        public HoverTip CharactersTip = null!;
        [Tooltip("At the strip's right end: opens and closes the settings window; no navigation.")]
        public Button Gear = null!;
        [Tooltip("On the gear: 'Settings' and the key that opens the window too.")]
        public HoverTip GearTip = null!;

        private readonly StringBuilder _text = new StringBuilder();
        private UiConfig _config = null!;
        private long _drawnGold = -1;
        private int _drawnActive = -1;
        private int _drawnLimit = -1;

        public RectTransform Rect => (RectTransform)transform;

        public Action? GearClicked { get; set; }

        /// <summary>Colors it and wires its tooltips; once, before the first draw.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _config = config;
            Gold.color = config.DigitColor;
            Characters.color = config.DigitColor;
            GoldPixels.Ring(config.TextShadowColor);
            CharactersPixels.Ring(config.TextShadowColor);
            GoldTip.Attach(tooltip, GoldName, "", TipSide.Below, Rect);
            CharactersTip.Attach(tooltip, CharactersName, "", TipSide.Below, Rect);
            GearTip.Attach(tooltip, SettingsName, "", TipSide.Below, Rect);
            Gear.onClick.AddListener(() => GearClicked?.Invoke());
        }

        /// <summary>Once the input has started: the gear's tooltip names the key that opens the settings too.</summary>
        public void NameKey(string key)
        {
            GearTip.Say(key.Length > 0 ? $"{SettingsName} ({key})" : SettingsName, "");
        }

        /// <summary>The player's gold, written only when it changed: grouped, or in whole millions from a hundred of them.</summary>
        public void DrawGold(long gold)
        {
            if (gold == _drawnGold)
            {
                return;
            }

            _drawnGold = gold;
            var number = default(NumberText);
            Gold.SetText(number.AppendAmount(_text.Clear(), gold));
            GoldTip.Say(GoldName, number.AppendGrouped(_text.Clear(), gold).ToString());
        }

        /// <summary>The characters in groups of how many may be, written only when either changed; in the warning color at the limit.</summary>
        public void DrawCharacters(int active, int limit)
        {
            if (active == _drawnActive && limit == _drawnLimit)
            {
                return;
            }

            _drawnActive = active;
            _drawnLimit = limit;
            var number = default(NumberText);
            number.AppendWhole(number.AppendWhole(_text.Clear(), active).Append('/'), limit);
            Characters.SetText(_text);
            Characters.color = active >= limit ? _config.WarningColor : _config.DigitColor;
            _text.Clear().Append("In groups: ");
            number.AppendWhole(number.AppendWhole(_text, active).Append(" of "), limit).Append('.');
            CharactersTip.Say(CharactersName, _text.ToString());
        }
    }
}
