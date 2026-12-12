using System;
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
        private bool _isTyping;
        // The text when the typing began.
        private string _before = "";
        // The text that comes back when the typing changes nothing.
        private string _kept = "";

        public string Text => Field.text;

        /// <summary>Esc brings back the text from before the typing; otherwise it only leaves the field.</summary>
        public bool RestoresOnEsc { get; set; }

        /// <summary>The player typed another text and left the field, unless Esc restored it.</summary>
        public Action<string>? Edited { get; set; }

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
            Field.onSelect.AddListener(_ => Begin());
            Field.onDeselect.AddListener(_ => Deselect());
            Field.onEndEdit.AddListener(End);
        }

        /// <summary>For a pooled window's next opening: empty, not typed in, no hint, the plain frame.</summary>
        public void Forget()
        {
            // First: leaving the field ends an edit, which nobody hears now.
            Edited = null;
            Leave();
            _isTyping = false;
            _before = "";
            Clear();
            Hint.SetText("");
            Frame.sprite = Plain;
        }

        public void Clear()
        {
            Show("");
        }

        /// <summary>The text from now on; while the player types, what is typed stays.</summary>
        public void Show(string text)
        {
            _kept = text;
            if (!_isTyping)
            {
                Restore();
            }
        }

        /// <summary>The last text shown comes back.</summary>
        public void Restore()
        {
            Field.SetTextWithoutNotify(_kept);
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

        private void Begin()
        {
            Frame.sprite = Focused;
            _isTyping = true;
            _before = Field.text;
            _kept = _before;
        }

        private void End(string text)
        {
            if (_isTyping)
            {
                _isTyping = false;
                if ((RestoresOnEsc && Field.wasCanceled) || text == _before)
                {
                    Restore();
                }
                else
                {
                    Edited?.Invoke(text);
                }
            }

            Leave();
        }

        /// <summary>After the typing ended, or before it could begin.</summary>
        private void Deselect()
        {
            Frame.sprite = Plain;
            if (_isTyping)
            {
                _isTyping = false;
                Restore();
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
