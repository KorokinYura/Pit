using System;
using Pit.Presentation.Input;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// The one question before an action, over the windows: Yes acts; No, Esc and a click outside don't. While it is open
    /// nothing else takes the pointer or a key. It closes with what asked it.
    /// </summary>
    public sealed class ConfirmDialog : MonoBehaviour
    {
        [Tooltip("Over the whole screen, under the dialog: it keeps the pointer from everything else.")]
        public Image Shade = null!;
        public ClickArea Outside = null!;
        public RectTransform Box = null!;
        [Tooltip("Names the action.")]
        public TMP_Text Title = null!;
        public TMP_Text Question = null!;
        public TextButton YesButton = null!;
        public TextButton NoButton = null!;

        private Controls _controls = null!;
        private Tooltip _tooltip = null!;
        private Component? _asker;
        private Action? _yes;

        public bool IsOpen => _yes != null;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config, Controls controls, Tooltip tooltip)
        {
            _controls = controls;
            _tooltip = tooltip;
            Shade.color = config.ModalShadeColor;
            Title.color = config.TitleColor;
            Question.color = config.TextColor;
            YesButton.Attach(config);
            NoButton.Attach(config);
            YesButton.onClick.AddListener(Confirm);
            NoButton.onClick.AddListener(Close);
            Outside.Clicked = Close;
            gameObject.SetActive(false);
        }

        /// <param name="asker">The dialog closes when it is gone or hidden.</param>
        /// <param name="yes">What Yes does.</param>
        public void Ask(Component asker, string title, string question, Action yes)
        {
            if (!IsOpen)
            {
                _controls.OpenModal();
            }

            _asker = asker;
            _yes = yes;
            Title.SetText(title);
            Question.SetText(question);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Center();
            _tooltip.Hide();
        }

        /// <summary>Answers No, as Esc does; false when nothing is asked.</summary>
        public bool TryCancel()
        {
            if (!IsOpen)
            {
                return false;
            }

            Close();
            return true;
        }

        /// <summary>Every frame: closes with what asked, and stays in the middle of a screen that changes.</summary>
        public void Sync()
        {
            if (!IsOpen)
            {
                return;
            }

            if (_asker == null || !_asker.gameObject.activeInHierarchy)
            {
                Close();
            }
            else
            {
                Center();
            }
        }

        private void Confirm()
        {
            var yes = _yes;
            Close();
            yes?.Invoke();
        }

        private void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            _asker = null;
            _yes = null;
            gameObject.SetActive(false);
            _controls.CloseModal();
        }

        /// <summary>In the middle of the canvas, on whole units.</summary>
        private void Center()
        {
            var middle = (((RectTransform)transform.parent).rect.size - Box.rect.size) / 2f;
            var place = new Vector2(Mathf.Floor(middle.x), Mathf.Floor(middle.y));
            // Called every open frame: a screen that didn't change writes nothing.
            if (Box.anchoredPosition != place)
            {
                Box.anchoredPosition = place;
            }
        }
    }
}
