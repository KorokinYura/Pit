using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A one-line field a count is typed in, from 1 to a cap: a plain TMP field of whole numbers with no navigation (so
    /// Controls treats it as typing and the game's keys are off while it has the keyboard), as many characters as the cap
    /// has digits, the focused frame while typed in. The typing's end (Enter, which does nothing else, or a click
    /// elsewhere) clamps what was typed to 1..cap, an empty field, 0 or text that is no number (a lone "-") giving 1, and
    /// tells its owner the count.
    /// </summary>
    public sealed class CountField : MonoBehaviour
    {
        public TMP_InputField Field = null!;
        public Image Frame = null!;
        public Sprite Plain = null!;
        [Tooltip("The frame while the field has the keyboard.")]
        public Sprite Focused = null!;

        private Color _usable = Color.white;
        private Color _disabled = Color.white;
        private int _max = 1;
        private int _shown = -1;

        /// <summary>The count the field shows; 1 until told otherwise.</summary>
        public int Value { get; private set; } = 1;

        /// <summary>A typed count, clamped, when the typing ended.</summary>
        public Action<int>? Changed { get; set; }

        /// <summary>Once, before it is shown: the cap, which sets how many digits can be typed.</summary>
        public void Attach(UiConfig config, int max)
        {
            _max = Math.Max(max, 1);
            Field.contentType = TMP_InputField.ContentType.IntegerNumber;
            Field.characterLimit = _max.ToString().Length;
            _usable = config.DigitColor;
            _disabled = config.DisabledTextColor;
            Field.textComponent.color = _usable;
            Field.customCaretColor = true;
            Field.caretColor = config.TextColor;
            Field.selectionColor = config.SelectionColor;
            Field.onSelect.AddListener(_ => Frame.sprite = Focused);
            Field.onDeselect.AddListener(_ => Frame.sprite = Plain);
            Field.onEndEdit.AddListener(End);
            Show(1);
        }

        /// <summary>For a pooled window's next opening: 1, not typed in, the plain frame; nobody hears of it.</summary>
        public void Forget()
        {
            Changed = null;
            Release();
            Frame.sprite = Plain;
            _shown = -1;
            Show(1);
        }

        /// <summary>Shows a count, clamped, its owner not told; nothing while the player types (the typing wins).</summary>
        public void Show(int count)
        {
            if (Field.isFocused)
            {
                return;
            }

            Value = Clamp(count);
            if (Value != _shown)
            {
                _shown = Value;
                Field.SetTextWithoutNotify(Value.ToString());
            }
        }

        /// <summary>Whether a count can be typed in; its text is muted while not.</summary>
        public void SetUsable(bool isUsable)
        {
            Field.interactable = isUsable;
            Field.textComponent.color = isUsable ? _usable : _disabled;
        }

        /// <summary>What a typed text counts: 1..cap, and 1 for an empty field, 0 or a text that is no number.</summary>
        public int Parse(string text)
        {
            return int.TryParse(text, out int count) ? Clamp(count) : 1;
        }

        /// <summary>The typing ended, its count kept.</summary>
        public void Release()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem != null && !eventSystem.alreadySelecting && eventSystem.currentSelectedGameObject == Field.gameObject)
            {
                eventSystem.SetSelectedGameObject(null);
            }
        }

        private void End(string text)
        {
            Value = Parse(text);
            _shown = Value;
            Field.SetTextWithoutNotify(Value.ToString());
            Release();
            Changed?.Invoke(Value);
        }

        private int Clamp(int count)
        {
            return count < 1 ? 1 : Math.Min(count, _max);
        }
    }
}
