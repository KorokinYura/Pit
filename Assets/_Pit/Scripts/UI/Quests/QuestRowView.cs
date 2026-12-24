using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Quests
{
    /// <summary>
    /// One row of the quests window's list, on its prefab: the quest's name, cut with an ellipsis before the mark and whole
    /// in its tooltip, in the ready color while the quest can be claimed, else the chosen row's or the text color; the mark
    /// at its right while ready. It draws only what changed.
    /// </summary>
    public sealed class QuestRowView : MonoBehaviour, IViewReset
    {
        [Tooltip("The row's background; Plain row, Chosen row_selected, highlighted row_hover; no navigation.")]
        public ChoiceButton Button = null!;
        public TMP_Text Name = null!;
        public FullNameTip NameTip = null!;
        [Tooltip("At the row's right while the quest is ready to claim; decoration.")]
        public Image Mark = null!;

        private UiConfig _config = null!;
        private string _name = "";
        private bool _isReady;
        private bool _isChosen;
        private bool _isDrawn;

        /// <summary>The quest the row shows; none for a hidden row.</summary>
        public ContentId Quest { get; private set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _config = config;
            NameTip.Attach(tooltip);
            Forget();
        }

        /// <param name="name">A kept string: compared by reference.</param>
        public void Show(ContentId quest, string name, bool isReady, bool isChosen)
        {
            Quest = quest;
            if (!ReferenceEquals(name, _name))
            {
                _name = name;
                Name.SetText(name);
                NameTip.Refresh();
            }

            if (_isDrawn && isReady == _isReady && isChosen == _isChosen)
            {
                return;
            }

            _isDrawn = true;
            _isReady = isReady;
            _isChosen = isChosen;
            Button.Choose(isChosen);
            // Ready wins over chosen: the row says it can be claimed whichever is chosen.
            Name.color = isReady ? _config.SuccessColor : isChosen ? _config.TitleColor : _config.TextColor;
            Mark.gameObject.SetActive(isReady);
        }

        /// <summary>Nothing drawn: the next show writes everything.</summary>
        public void Forget()
        {
            Quest = default;
            _name = "";
            Name.SetText("");
            NameTip.Refresh();
            _isDrawn = false;
            Button.Choose(false);
            Mark.gameObject.SetActive(false);
        }
    }
}
