using System;
using System.Collections.Generic;
using Pit.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// The frame every window prefab has at its root: references and drawing only. It knows no window kind and decides
    /// nothing; <see cref="WindowStack"/> sets what its close button does, makes it movable and pools it.
    /// </summary>
    public sealed class WindowView : MonoBehaviour, IView, IViewReset
    {
        [Tooltip("The text on the title band.")]
        public TMP_Text Title = null!;
        [Tooltip("The title band: the window is dragged by it, so it needs a raycast target (an Image).")]
        public RectTransform TitleBand = null!;
        [Tooltip("The close button; no navigation, so no key presses it.")]
        public Button CloseButton = null!;
        [Tooltip("Parent of the window's own content.")]
        public RectTransform Content = null!;

        private readonly List<IViewReset> _parts = new List<IViewReset>();
        private UnityAction? _close;
        // The prefab's place and size, which every opening starts from; kept by the first Forget, before the first opening.
        private Vector2 _position;
        private Vector2 _size;
        private bool _isKept;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Null once it went with its scene, which <see cref="ViewDestroyer"/> skips.</summary>
        public GameObject Root => this != null ? gameObject : null!;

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

        /// <summary>Back to the prefab's place and size (and so the frames a window grows), then the content's parts forget theirs.</summary>
        public void Forget()
        {
            var rect = Rect;
            if (!_isKept)
            {
                _isKept = true;
                _position = rect.anchoredPosition;
                _size = rect.sizeDelta;
                GetComponents(_parts);
                _parts.Remove(this);
            }

            rect.anchoredPosition = _position;
            rect.sizeDelta = _size;
            foreach (var part in _parts)
            {
                part.Forget();
            }
        }
    }
}
