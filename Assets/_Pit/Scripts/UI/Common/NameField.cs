using Pit.Sim.Roster;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>A one-line text field for a group's name, which never holds a name longer than the simulation keeps, with a hint while it is empty.</summary>
    public sealed class NameField : MonoBehaviour
    {
        public TMP_InputField Field = null!;
        public Image Frame = null!;
        public TMP_Text Hint = null!;
        public Sprite Plain = null!;
        [Tooltip("The frame while the field has the keyboard.")]
        public Sprite Focused = null!;

        private int _maxLength;

        public string Text => Field.text;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config)
        {
            _maxLength = config.GroupNameMaxLength;
            Field.characterLimit = _maxLength;
            Field.textComponent.color = config.TextColor;
            Field.customCaretColor = true;
            Field.caretColor = config.TextColor;
            Field.selectionColor = config.SelectionColor;
            Hint.color = config.DisabledTextColor;
            Field.onValueChanged.AddListener(Cut);
            Field.onSelect.AddListener(_ => Frame.sprite = Focused);
            Field.onDeselect.AddListener(_ => Frame.sprite = Plain);
            Field.onEndEdit.AddListener(_ => Leave());
        }

        public void Clear()
        {
            Field.text = "";
        }

        public void ShowHint(string hint)
        {
            Hint.SetText(hint);
        }

        /// <summary>Back to what the simulation keeps: its name holds a number of bytes, not of characters.</summary>
        private void Cut(string text)
        {
            string kept = default(GroupNames).Cut(text.Length > _maxLength ? text.Substring(0, _maxLength) : text).ToString();
            if (kept != text)
            {
                Field.SetTextWithoutNotify(kept);
            }
        }

        /// <summary>The typing ended: a field still selected would start it again at the next Enter.</summary>
        private void Leave()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem != null && !eventSystem.alreadySelecting && eventSystem.currentSelectedGameObject == Field.gameObject)
            {
                eventSystem.SetSelectedGameObject(null);
            }
        }
    }
}
