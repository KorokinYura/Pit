using System.Text;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.TopBar
{
    /// <summary>
    /// The top bar's prefab, a strip at the screen's top center under every window: the player's gold and the characters in
    /// groups of the limit, each with a tooltip hanging below the bar. It writes only what changed and decides nothing.
    /// </summary>
    public sealed class TopBarView : MonoBehaviour
    {
        // From here the gold is written in whole millions, so it fits its place.
        private const long MillionsFrom = 100_000_000;
        private const long Million = 1_000_000;
        private const string GoldName = "Gold";
        private const string CharactersName = "Characters";

        [Tooltip("The player's gold, right of its coin.")]
        public TMP_Text Gold = null!;
        public PixelText GoldPixels = null!;
        public HoverTip GoldTip = null!;
        [Tooltip("The characters in groups and the limit: \"3/4\".")]
        public TMP_Text Characters = null!;
        public PixelText CharactersPixels = null!;
        public HoverTip CharactersTip = null!;

        private readonly StringBuilder _text = new StringBuilder();
        private UiConfig _config = null!;
        private long _drawnGold = -1;
        private int _drawnActive = -1;
        private int _drawnLimit = -1;

        public RectTransform Rect => (RectTransform)transform;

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
            _text.Clear();
            if (gold < MillionsFrom)
            {
                number.AppendGrouped(_text, gold);
            }
            else
            {
                number.AppendGrouped(_text, gold / Million).Append('M');
            }

            Gold.SetText(_text);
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
