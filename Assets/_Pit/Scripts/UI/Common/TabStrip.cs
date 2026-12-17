using TMPro;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// A window's row of tabs over its panel (the shop's, the quests', the forge's, the skills'; the stash's sorts): the
    /// chosen one chosen, its label in the title color and joining the panel under it; the others in the text color,
    /// standing UiConfig.TabLift higher on its edge.
    /// </summary>
    public sealed class TabStrip
    {
        private readonly ChoiceButton[] _tabs;
        private readonly TMP_Text[] _labels;
        private readonly UiConfig _config;

        /// <param name="labels">Each tab's label, in the tabs' order.</param>
        public TabStrip(ChoiceButton[] tabs, TMP_Text[] labels, UiConfig config)
        {
            _tabs = tabs;
            _labels = labels;
            _config = config;
        }

        /// <param name="chosen">The chosen tab's index.</param>
        public void Choose(int chosen)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool isChosen = i == chosen;
                _tabs[i].Choose(isChosen);
                _labels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
                var rect = (RectTransform)_tabs[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, isChosen ? 0f : _config.TabLift);
            }
        }
    }
}
