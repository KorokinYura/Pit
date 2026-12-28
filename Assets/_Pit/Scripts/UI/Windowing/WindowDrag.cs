using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Windowing
{
    /// <summary>
    /// On a window's title band (added by who shows the window: <see cref="WindowStack"/>, the main menu): moves the window with the left mouse button. The
    /// window may leave the screen, but a handle to take it back by stays: the band's whole height, and beside the close
    /// button a part of its width. It stays on whole canvas units, so its pixels stay crisp.
    /// </summary>
    public sealed class WindowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _window = null!;
        private RectTransform _closeButton = null!;
        private float _handleWidth;
        private Canvas _canvas = null!;
        private Action _moved = null!;
        private Vector2 _start;
        // Begun since the last Attach: a drag held through a pooled window's close and reopening moves nothing.
        private bool _isDragging;

        /// <summary>The window to move, in a layer that fills the canvas, the width of the handle that stays on the screen, and what to tell that it moved.</summary>
        public void Attach(WindowView window, Canvas canvas, float handleWidth, Action moved)
        {
            _window = window.Rect;
            _closeButton = (RectTransform)window.CloseButton.transform;
            _handleWidth = handleWidth;
            _canvas = canvas;
            _moved = moved;
            _isDragging = false;
        }

        public void OnBeginDrag(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                _start = _window.anchoredPosition;
                _isDragging = true;
            }
        }

        public void OnDrag(PointerEventData pointer)
        {
            if (!_isDragging || pointer.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            // From where the drag started, not step by step: after an edge stopped it, the window meets the pointer again.
            _window.anchoredPosition = _start + (pointer.position - pointer.pressPosition) / _canvas.scaleFactor;
            KeepOnScreen();
            _moved();
        }

        /// <summary>
        /// Moves the window so that it is wholly on the screen and above a strip along its bottom (the bottom bar), if it
        /// fits there; else wholly on the screen, if it fits; and onto whole units.
        /// </summary>
        /// <param name="floor">The strip's height, in canvas units.</param>
        public void KeepWhole(float floor)
        {
            var screen = Screen();
            _window.GetWorldCorners(_corners);
            Vector2 min = _canvas.transform.InverseTransformPoint(_corners[0]);
            Vector2 max = _canvas.transform.InverseTransformPoint(_corners[2]);
            float lowest = max.y - min.y <= screen.height - floor ? screen.yMin + floor : screen.yMin;
            _window.anchoredPosition += new Vector2(ShiftInto(min.x, max.x, screen.xMin, screen.xMax), ShiftInto(min.y, max.y, lowest, screen.yMax));
            KeepOnScreen();
        }

        /// <summary>Moves the window so that its handle is on the screen, and onto whole units.</summary>
        public void KeepOnScreen()
        {
            var canvas = (RectTransform)_canvas.transform;
            var screen = Screen();
            ((RectTransform)transform).GetWorldCorners(_corners);
            Vector2 min = canvas.InverseTransformPoint(_corners[0]);
            Vector2 max = canvas.InverseTransformPoint(_corners[2]);
            // The close button is at the band's right end and takes the pointer there.
            _closeButton.GetWorldCorners(_corners);
            float right = Mathf.Min(max.x, canvas.InverseTransformPoint(_corners[0]).x);
            // Swapped ends, so that only this much of it has to be inside.
            var shift = new Vector2(ShiftInto(right - _handleWidth, min.x + _handleWidth, screen.xMin, screen.xMax), ShiftInto(min.y, max.y, screen.yMin, screen.yMax));
            _window.anchoredPosition += shift;
            SnapToUnits(screen.min);
        }

        /// <summary>The canvas's whole units; a canvas may end between two.</summary>
        private Rect Screen()
        {
            var canvas = ((RectTransform)_canvas.transform).rect;
            return new Rect(canvas.min, new Vector2(Mathf.Floor(canvas.width), Mathf.Floor(canvas.height)));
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
