using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A one-line text field for a group's or a character's name, with a hint while it is empty. It never holds more than
    /// UiConfig.NameMaxLength characters nor more UTF-8 bytes than the simulation's name keeps (its owner says how many: a
    /// group's FixedString32Bytes, a character's FixedString64Bytes), so a name is never cut where the player can't see it.
    /// </summary>
    public sealed class NameField : MonoBehaviour
    {
        public TMP_InputField Field = null!;
        public Image Frame = null!;
        public TMP_Text Hint = null!;
        public Sprite Plain = null!;
        [Tooltip("The frame while the field has the keyboard.")]
        public Sprite Focused = null!;

        private int _maxLength;
        private int _maxBytes;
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
        /// <param name="maxBytes">The UTF-8 bytes the simulation's name holds (FixedString32Bytes.UTF8MaxLengthInBytes for a group).</param>
        public void Attach(UiConfig config, int maxBytes)
        {
            _maxLength = config.NameMaxLength;
            _maxBytes = maxBytes;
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

        /// <summary>Back to what the simulation keeps: at most the characters the config allows, and the bytes its name holds.</summary>
        private void Cut(string text)
        {
            int end = Math.Min(text.Length, _maxLength);
            if (end > 0 && end < text.Length && char.IsHighSurrogate(text[end - 1]))
            {
                end--;
            }

            int bytes = 0;
            for (int i = 0; i < end; i++)
            {
                bool isPair = char.IsHighSurrogate(text[i]) && i + 1 < end && char.IsLowSurrogate(text[i + 1]);
                int size = isPair ? 4 : text[i] < 0x80 ? 1 : text[i] < 0x800 ? 2 : 3;
                if (bytes + size > _maxBytes)
                {
                    end = i;
                    break;
                }

                bytes += size;
                i += isPair ? 1 : 0;
            }

            if (end < text.Length)
            {
                Field.SetTextWithoutNotify(text.Substring(0, end));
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
