using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// On a movable window's title band (<see cref="WindowStack"/> adds it): moves the window with the left mouse button,
    /// keeping the whole band on the screen.
    /// </summary>
    public sealed class WindowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _window = null!;
        private Canvas _canvas = null!;
        private Action<Vector2> _moved = null!;
        private Vector2 _start;

        /// <summary>The window to move over the canvas, and what to tell its new place to.</summary>
        public void Attach(RectTransform window, Canvas canvas, Action<Vector2> moved)
        {
            _window = window;
            _canvas = canvas;
            _moved = moved;
        }

        public void OnBeginDrag(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                _start = _window.anchoredPosition;
            }
        }

        public void OnDrag(PointerEventData pointer)
        {
            if (pointer.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            // From where the drag started, not step by step: after the edge stopped it, the window meets the pointer again.
            _window.anchoredPosition = _start + (pointer.position - pointer.pressPosition) / _canvas.scaleFactor;
            KeepOnScreen();
            _moved(_window.anchoredPosition);
        }

        /// <summary>Moves the window so that its whole title band is on the screen.</summary>
        public void KeepOnScreen()
        {
            var canvas = (RectTransform)_canvas.transform;
            var screen = canvas.rect;
            ((RectTransform)transform).GetWorldCorners(_corners);
            Vector2 min = canvas.InverseTransformPoint(_corners[0]);
            Vector2 max = canvas.InverseTransformPoint(_corners[2]);
            var shift = new Vector2(ShiftInto(min.x, max.x, screen.xMin, screen.xMax), ShiftInto(min.y, max.y, screen.yMin, screen.yMax));
            _window.anchoredPosition += shift;
        }

        /// <summary>How far a span moves to lie inside another; one too long keeps its low end inside.</summary>
        private float ShiftInto(float min, float max, float lowest, float highest)
        {
            return Mathf.Max(Mathf.Min(0f, highest - max), lowest - min);
        }
    }
}
