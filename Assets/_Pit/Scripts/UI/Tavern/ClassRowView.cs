using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// One row of the tavern's class list, on its prefab (manifest tavern.classes.list.row): the class's icon and name (cut
    /// with an ellipsis, whole in its tooltip), "Starter class" under a starter class's name, the chosen row's look and
    /// name color when chosen; dimmed while it can't be the first character, its reason in the row's tooltip and under the
    /// name's. It draws only what changed.
    /// </summary>
    public sealed class ClassRowView : MonoBehaviour, IViewReset
    {
        [Tooltip("The row's background; Plain row, Chosen row_selected, highlighted row_hover; no navigation.")]
        public ChoiceButton Button = null!;
        [Tooltip("On the row: why the class is dimmed; nothing while it isn't.")]
        public HoverTip Tip = null!;
        [Tooltip("The class's icon at 1x, centered in its box; decoration.")]
        public Image Icon = null!;
        public TMP_Text Name = null!;
        public FullNameTip NameTip = null!;
        [Tooltip("'Starter class', under a starter class's name.")]
        public TMP_Text Starter = null!;

        private UiConfig _config = null!;
        private DimmedLook _dimmed;
        private Color _plainIcon;
        private ClassFacts? _shown;
        private bool _isDimmed;
        private bool _isChosen;
        private string _reason = "";
        private bool _isDrawn;

        /// <summary>The class the row shows; none for a hidden row.</summary>
        public ContentId Class => _shown?.Id ?? default;

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _config = config;
            _dimmed = new DimmedLook(config);
            _plainIcon = Icon.color;
            Tip.Attach(tooltip, "", "");
            NameTip.Attach(tooltip);
            Starter.color = config.SuccessColor;
            Forget();
        }

        /// <param name="reason">Why it is dimmed; a kept string, compared by reference; empty while it isn't.</param>
        public void Show(ClassFacts facts, bool isChosen, string reason)
        {
            bool isDimmed = reason.Length > 0;
            bool isAnotherClass = facts != _shown;
            if (isAnotherClass)
            {
                _shown = facts;
                Name.SetText(facts.Name);
                Icon.sprite = facts.Icon;
                Icon.enabled = facts.Icon != null;
                Starter.gameObject.SetActive(facts.IsStarter);
            }

            if (isAnotherClass || !ReferenceEquals(reason, _reason) || !_isDrawn)
            {
                _reason = reason;
                Tip.Say(isDimmed ? facts.Name : "", reason);
                NameTip.Hint = reason;
                NameTip.Refresh();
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
            Starter.color = isDimmed ? _config.DisabledTextColor : _config.SuccessColor;
        }

        /// <summary>Nothing drawn: the next show writes everything.</summary>
        public void Forget()
        {
            _shown = null;
            _reason = "";
            Name.SetText("");
            Tip.Say("", "");
            NameTip.Hint = "";
            NameTip.Refresh();
            _isDrawn = false;
            Button.Choose(false);
        }
    }
}
