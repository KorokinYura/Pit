using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// One row of a list of the wiki, on its prefab: an open entry's name, cut with an ellipsis and whole in its tooltip, in the
    /// chosen color when chosen; a closed one's "???", which takes no click. It draws only what changed.
    /// </summary>
    public class WikiRowView : MonoBehaviour, IViewReset
    {
        [Tooltip("The row's background; Plain row, Chosen row_selected, highlighted row_hover; no navigation.")]
        public ChoiceButton Button = null!;
        public TMP_Text Name = null!;
        public FullNameTip NameTip = null!;

        private UiConfig _config = null!;
        private string _name = "";
        private bool _isOpen;
        private bool _isChosen;
        private bool _isDrawn;

        /// <summary>The entry the row shows; none for a hidden row.</summary>
        public ContentId Entry { get; private set; }

        /// <summary>Once, when the view is made.</summary>
        public virtual void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _config = config;
            NameTip.Attach(tooltip);
            Forget();
        }

        public virtual void Show(in WikiEntry entry, bool isChosen)
        {
            Entry = entry.Id;
            if (!ReferenceEquals(entry.Name, _name))
            {
                _name = entry.Name;
                Name.SetText(_name);
                NameTip.Refresh();
            }

            if (_isDrawn && entry.IsOpen == _isOpen && isChosen == _isChosen)
            {
                return;
            }

            _isDrawn = true;
            _isOpen = entry.IsOpen;
            _isChosen = isChosen;
            Button.interactable = _isOpen;
            Button.Choose(isChosen);
            Name.color = !_isOpen ? _config.DisabledTextColor : isChosen ? _config.ChosenColor : _config.TextColor;
        }

        /// <summary>Nothing drawn: the next show writes everything.</summary>
        public virtual void Forget()
        {
            Entry = default;
            _name = "";
            Name.SetText("");
            NameTip.Refresh();
            _isDrawn = false;
            Button.interactable = true;
            Button.Choose(false);
        }
    }
}
