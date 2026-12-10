using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// The frame every window prefab has at its root: references and drawing only. It knows no window kind and decides
    /// nothing; <see cref="WindowStack"/> sets what its close button does and makes it movable.
    /// </summary>
    public sealed class WindowView : MonoBehaviour
    {
        [Tooltip("The text on the title band.")]
        public TMP_Text Title = null!;
        [Tooltip("The title band: a character window is dragged by it, so it needs a raycast target (an Image).")]
        public RectTransform TitleBand = null!;
        [Tooltip("The close button; no navigation, so no key presses it.")]
        public Button CloseButton = null!;
        [Tooltip("Parent of the window's own content.")]
        public RectTransform Content = null!;

        private UnityAction? _close;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Sets what the close button does, in place of what it did.</summary>
        public void SetClose(Action close)
        {
            if (_close != null)
            {
                CloseButton.onClick.RemoveListener(_close);
            }

            _close = close.Invoke;
            CloseButton.onClick.AddListener(_close);
        }

        public void SetTitle(string title)
        {
            Title.SetText(title);
        }

        /// <summary>Draws the window over every other one.</summary>
        public void BringToFront()
        {
            transform.SetAsLastSibling();
        }
    }
}
