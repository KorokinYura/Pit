using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// On a window's title band (<see cref="WindowStack"/> adds it): moves the window with the left mouse button, keeping
    /// the whole band on the screen and the window on whole canvas units, so its pixels stay crisp.
    /// </summary>
    public sealed class WindowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _window = null!;
        private Canvas _canvas = null!;
        private Action<Vector2> _moved = null!;
        private Vector2 _start;

        /// <summary>The window to move, a child of the canvas, and what to tell its new place to.</summary>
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

        /// <summary>Moves the window so that its whole title band is on the screen, and onto whole units.</summary>
        public void KeepOnScreen()
        {
            var canvas = (RectTransform)_canvas.transform;
            var screen = canvas.rect;
            // A canvas may end between two units.
            var end = screen.min + new Vector2(Mathf.Floor(screen.width), Mathf.Floor(screen.height));
            ((RectTransform)transform).GetWorldCorners(_corners);
            Vector2 min = canvas.InverseTransformPoint(_corners[0]);
            Vector2 max = canvas.InverseTransformPoint(_corners[2]);
            var shift = new Vector2(ShiftInto(min.x, max.x, screen.xMin, end.x), ShiftInto(min.y, max.y, screen.yMin, end.y));
            _window.anchoredPosition += shift;
            SnapToUnits(screen.min);
        }

        /// <summary>Puts the window's bottom left corner a whole number of units from the canvas's.</summary>
        private void SnapToUnits(Vector2 canvasCorner)
        {
            var corner = (Vector2)_window.localPosition + _window.rect.min - canvasCorner;
            // The nearest, always up from the middle between two: rounding to even would move it unevenly under the pointer.
            var whole = new Vector2(Mathf.Floor(corner.x + 0.5f), Mathf.Floor(corner.y + 0.5f));
            _window.anchoredPosition += whole - corner;
        }

        /// <summary>How far a span moves to lie inside another; one too long keeps its low end inside.</summary>
        private float ShiftInto(float min, float max, float lowest, float highest)
        {
            return Mathf.Max(Mathf.Min(0f, highest - max), lowest - min);
        }
    }
}
