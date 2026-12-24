using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Forge
{
    /// <summary>
    /// One row of the forge's recipe list, on its prefab: the result's icon and name (cut with an ellipsis, whole in its
    /// tooltip), in the chosen row's color when chosen, dimmed while the stash allows no run of it. It draws only what
    /// changed.
    /// </summary>
    public sealed class RecipeRowView : MonoBehaviour, IViewReset
    {
        [Tooltip("The row's background; Plain row, Chosen row_selected, highlighted row_hover; no navigation.")]
        public ChoiceButton Button = null!;
        [Tooltip("The result's icon, scaled from 32; decoration.")]
        public Image Icon = null!;
        public TMP_Text Name = null!;
        public FullNameTip NameTip = null!;

        private UiConfig _config = null!;
        private DimmedLook _dimmed;
        // The icon's tint on the prefab, while it is not dimmed.
        private Color _plainIcon;
        private string _name = "";
        private Sprite? _icon;
        private bool _isDimmed;
        private bool _isChosen;
        private bool _isDrawn;

        /// <summary>The recipe the row shows; none for a hidden row.</summary>
        public ContentId Recipe { get; private set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _config = config;
            _dimmed = new DimmedLook(config);
            _plainIcon = Icon.color;
            NameTip.Attach(tooltip);
            Forget();
        }

        /// <param name="name">A kept string: compared by reference.</param>
        public void Show(ContentId recipe, Sprite? icon, string name, bool isDimmed, bool isChosen)
        {
            Recipe = recipe;
            if (!ReferenceEquals(name, _name))
            {
                _name = name;
                Name.SetText(name);
                NameTip.Refresh();
            }

            if (icon != _icon || !_isDrawn)
            {
                _icon = icon;
                Icon.sprite = icon;
                Icon.enabled = icon != null;
            }

            if (_isDrawn && isDimmed == _isDimmed && isChosen == _isChosen)
            {
                return;
            }

            _isDrawn = true;
            _isDimmed = isDimmed;
            _isChosen = isChosen;
            Button.Choose(isChosen);
            Name.color = isDimmed ? _config.DisabledTextColor : isChosen ? _config.TitleColor : _config.TextColor;
            _dimmed.Paint(Icon, isDimmed, _plainIcon);
        }

        /// <summary>Nothing drawn: the next show writes everything.</summary>
        public void Forget()
        {
            Recipe = default;
            _name = "";
            Name.SetText("");
            NameTip.Refresh();
            _icon = null;
            _isDrawn = false;
            Button.Choose(false);
        }
    }
}
