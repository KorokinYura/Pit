using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEngine;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// One row of the tavern's Looks list, on its prefab (manifest tavern.hub.list.row, decision 53): the character's head
    /// (a <see cref="CharacterPortrait"/> in a 40x40 mask, wearing what it wears, at the idle's first frame and never
    /// animated), its name and "Level N, &lt;class&gt;" (each cut with an ellipsis, whole in its tooltip), the chosen row's
    /// look and name color when chosen. Its head follows the helmet setting too (<see cref="FollowHelmets"/>).
    /// It draws only what changed, so a steady frame draws nothing.
    /// </summary>
    public sealed class HubRowView : MonoBehaviour, IViewReset
    {
        [Tooltip("The row's background; Plain row, Chosen row_selected, highlighted row_hover; no navigation.")]
        public ChoiceButton Button = null!;
        [Tooltip("The head: the unit frame at scale 1 in a 40x40 RectMask2D, the crop's corner at the mask's.")]
        public CharacterPortrait Head = null!;
        public TMP_Text Name = null!;
        public FullNameTip NameTip = null!;
        [Tooltip("'Level N, <class>', cut with an ellipsis.")]
        public TMP_Text Class = null!;
        public FullNameTip ClassTip = null!;

        private UiConfig _config = null!;
        private PortraitLook _head = null!;
        private HubCharacter? _shown;
        private uint _version;
        // The texts drawn, kept strings compared by reference.
        private string _name = "";
        private string _classLine = "";
        private bool? _isChosen;

        /// <summary>The character the row shows; none for a hidden row.</summary>
        public Entity Character => _shown?.Character ?? Entity.Null;

        /// <summary>Once, when the view is made.</summary>
        /// <param name="head">What its head draws, made for <see cref="Head"/>.</param>
        public void Attach(UiConfig config, Tooltip tooltip, PortraitLook head)
        {
            _config = config;
            _head = head;
            NameTip.Attach(tooltip);
            ClassTip.Attach(tooltip);
            Class.color = config.DisabledTextColor;
            Forget();
        }

        public void Show(HubCharacter character, bool isChosen)
        {
            if (character != _shown || character.Version != _version)
            {
                if (!ReferenceEquals(character.Name, _name))
                {
                    _name = character.Name;
                    Name.SetText(_name);
                    NameTip.Refresh();
                }

                if (!ReferenceEquals(character.ClassLine, _classLine))
                {
                    _classLine = character.ClassLine;
                    Class.SetText(_classLine);
                    ClassTip.Refresh();
                }

                _shown = character;
                _version = character.Version;
                DrawHead(character);
            }

            if (isChosen != _isChosen)
            {
                _isChosen = isChosen;
                Button.Choose(isChosen);
                Name.color = isChosen ? _config.TitleColor : _config.TextColor;
            }
        }

        /// <summary>Every frame while the row is shown: its head drawn again when the helmet setting changed.</summary>
        public void FollowHelmets()
        {
            if (_shown != null && _head.IsHelmetSwitched)
            {
                DrawHead(_shown);
            }
        }

        /// <summary>Nothing drawn: the next show writes everything.</summary>
        public void Forget()
        {
            _shown = null;
            _version = 0;
            _isChosen = null;
            _name = "";
            _classLine = "";
            Name.SetText("");
            NameTip.Refresh();
            Class.SetText("");
            ClassTip.Refresh();
            _head?.Forget();
            Button.Choose(false);
        }

        /// <summary>The idle's first frame: time 0, never animated.</summary>
        private void DrawHead(HubCharacter character)
        {
            _head.Show(character.ClassId, character.Look, character.Worn, false, 0f);
        }
    }
}
