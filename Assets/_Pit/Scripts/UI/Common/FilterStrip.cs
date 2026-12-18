using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A window's row of category tabs over a list of items (the shop's, the forge's, the Debug window's): the chosen tab
    /// chosen with its glyph lit, the others plain, each saying its category's name in its tooltip below it, and the chosen
    /// name in the row's label when it has one. A plain class a view makes in its Attach from its own serialized fields; it
    /// writes only when the choice changed.
    /// </summary>
    public sealed class FilterStrip
    {
        private readonly ChoiceButton[] _tabs;
        private readonly Image[] _glyphs;
        private readonly string[] _names;
        private readonly TMP_Text? _label;
        private readonly IReadOnlyList<ItemCategory> _categories;
        private readonly UiConfig _config;
        // The tab chosen as last drawn; null for not drawn since the view was made or forgotten.
        private int? _chosen;

        /// <param name="glyphs">Each tab's glyph, in the tabs' order; the tips and the names too.</param>
        /// <param name="label">Where the chosen category's name shows; null for nowhere.</param>
        /// <param name="categories">The tabs' categories, in the tabs' order.</param>
        public FilterStrip(ChoiceButton[] tabs, Image[] glyphs, HoverTip[] tips, string[] names, TMP_Text? label, IReadOnlyList<ItemCategory> categories, UiConfig config, Tooltip tooltip)
        {
            _tabs = tabs;
            _glyphs = glyphs;
            _names = names;
            _label = label;
            _categories = categories;
            _config = config;
            if (_label != null)
            {
                _label.color = config.TitleColor;
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                var category = categories[i];
                tabs[i].onClick.AddListener(() => Clicked?.Invoke(category));
                tips[i].Attach(tooltip, names[i], "", TipSide.Below, (RectTransform)tabs[i].transform);
                glyphs[i].color = config.TextColor;
            }
        }

        /// <summary>A tab was clicked: its category.</summary>
        public Action<ItemCategory>? Clicked { get; set; }

        public void Draw(ItemCategory chosen)
        {
            int index = IndexOf(chosen);
            if (index == _chosen)
            {
                return;
            }

            _chosen = index;
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool isChosen = i == index;
                _tabs[i].Choose(isChosen);
                _glyphs[i].color = isChosen ? _config.DigitColor : _config.TextColor;
            }

            if (_label != null)
            {
                _label.SetText(index >= 0 ? _names[index] : "");
            }
        }

        /// <summary>For a pooled window's next opening: nobody hears a click, drawn anew.</summary>
        public void Forget()
        {
            Clicked = null;
            _chosen = null;
        }

        private int IndexOf(ItemCategory category)
        {
            for (int i = 0; i < _categories.Count; i++)
            {
                if (_categories[i] == category)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
