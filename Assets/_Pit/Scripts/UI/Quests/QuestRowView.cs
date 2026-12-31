using Pit.Presentation.Roster;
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
    /// in its tooltip, in the ready color while the quest can be claimed, gray while it waits for a level, else the chosen row's or the
    /// text color; the mark at its right while ready. It draws only what changed.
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
        private QuestState _state;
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
        public void Show(ContentId quest, string name, QuestState state, bool isChosen)
        {
            Quest = quest;
            if (!ReferenceEquals(name, _name))
            {
                _name = name;
                Name.SetText(name);
                NameTip.Refresh();
            }

            if (_isDrawn && state == _state && isChosen == _isChosen)
            {
                return;
            }

            _isDrawn = true;
            _state = state;
            _isChosen = isChosen;
            Button.Choose(isChosen);
            Name.color = ColorOf(state, isChosen);
            Mark.gameObject.SetActive(state == QuestState.Ready);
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

        /// <summary>Ready and waiting for a level win over chosen: the row says so whichever is chosen.</summary>
        private Color ColorOf(QuestState state, bool isChosen)
        {
            switch (state)
            {
                case QuestState.Ready:
                    return _config.SuccessColor;
                case QuestState.NeedsLevel:
                    return _config.DisabledTextColor;
                default:
                    return isChosen ? _config.TitleColor : _config.TextColor;
            }
        }
    }
}
