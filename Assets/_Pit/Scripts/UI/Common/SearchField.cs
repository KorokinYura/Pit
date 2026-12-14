using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A one-line text field a list is searched with: a plain TMP field with no navigation (so Controls treats it as typing
    /// and the game's keys are off while it has the keyboard), the magnifier at its left, the hint while it is empty and
    /// not typed in, the focused frame while typed in. It tells its owner each change of the text.
    /// </summary>
    public sealed class SearchField : MonoBehaviour
    {
        public TMP_InputField Field = null!;
        public Image Frame = null!;
        [Tooltip("What shows while the field is empty and not typed in.")]
        public TMP_Text Hint = null!;
        public Sprite Plain = null!;
        [Tooltip("The frame while the field has the keyboard.")]
        public Sprite Focused = null!;

        public string Text => Field.text;

        /// <summary>The text changed: typed, deleted or cleared by the player.</summary>
        public Action<string>? Changed { get; set; }

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config)
        {
            Field.textComponent.color = config.TextColor;
            Field.customCaretColor = true;
            Field.caretColor = config.TextColor;
            Field.selectionColor = config.SelectionColor;
            Hint.color = config.DisabledTextColor;
            Field.onValueChanged.AddListener(text => Changed?.Invoke(text));
            Field.onSelect.AddListener(_ => Frame.sprite = Focused);
            Field.onDeselect.AddListener(_ => Frame.sprite = Plain);
            Field.onEndEdit.AddListener(_ => Release());
        }

        /// <summary>For a pooled window's next opening: empty, not typed in, the plain frame; nobody hears of it.</summary>
        public void Forget()
        {
            Changed = null;
            Release();
            Field.SetTextWithoutNotify("");
            Frame.sprite = Plain;
        }

        /// <summary>
        /// Shows a text, its owner not told (a tab switched to shows its own search, decision 24): released first, so the
        /// hint follows the text.
        /// </summary>
        public void Show(string text)
        {
            Release();
            if (!string.Equals(text, Field.text, StringComparison.Ordinal))
            {
                Field.SetTextWithoutNotify(text);
            }
        }

        /// <summary>
        /// The typing ended, its text kept (the end of typing, or a click elsewhere in the window such as a filter tab): a
        /// field still selected would start it again at the next Enter.
        /// </summary>
        public void Release()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem != null && !eventSystem.alreadySelecting && eventSystem.currentSelectedGameObject == Field.gameObject)
            {
                eventSystem.SetSelectedGameObject(null);
            }
        }
    }
}
