using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A scroll view whose content stays on whole canvas units, so its texts stay on whole pixels. One that only scrolls
    /// sideways goes right when the wheel turns down, as a page goes on down.
    /// </summary>
    public sealed class PixelScroll : ScrollRect
    {
        /// <summary>The content moves by whole multiples of this, in canvas units. The base class's editor doesn't show it: set in Inspector's Debug mode or by a script.</summary>
        [Min(1f)]
        public float Step = 1f;

        // The wheel's turn that was too little for a step.
        private Vector2 _rest;

        /// <summary>The wheel turned over it, whether or not that moved it.</summary>
        public Action? Turned { get; set; }

        /// <summary>Back to the start, where its content hangs from the viewport's top left: stopped, nothing left of a turn.</summary>
        public void Rewind()
        {
            StopMovement();
            _rest = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
        }

        public override void OnScroll(PointerEventData pointer)
        {
            var turn = pointer.scrollDelta;
            if (horizontal && !vertical && Mathf.Abs(turn.y) > Mathf.Abs(turn.x))
            {
                // The base class goes left then.
                pointer.scrollDelta = new Vector2(turn.y, 0f);
            }

            if (Vector2.Dot(pointer.scrollDelta, _rest) < 0f)
            {
                // Turned back.
                _rest = Vector2.zero;
            }

            pointer.scrollDelta += _rest;
            var asked = pointer.scrollDelta;
            var before = content.anchoredPosition;
            base.OnScroll(pointer);
            // One that moved it, or that can't be a step, leaves nothing for the next.
            _rest = content.anchoredPosition == before && IsLessThanStep(asked) ? asked : Vector2.zero;
            pointer.scrollDelta = turn;
            Turned?.Invoke();
        }

        protected override void SetContentAnchoredPosition(Vector2 position)
        {
            base.SetContentAnchoredPosition((Vector2)Vector2Int.RoundToInt(position / Step) * Step);
        }

        protected override void SetNormalizedPosition(float value, int axis)
        {
            base.SetNormalizedPosition(value, axis);
            SetContentAnchoredPosition(content.anchoredPosition);
            // The thumb stays with the content it moved.
            var scrollbar = axis == 0 ? horizontalScrollbar : verticalScrollbar;
            if (scrollbar != null)
            {
                scrollbar.SetValueWithoutNotify(normalizedPosition[axis]);
            }
        }

        private bool IsLessThanStep(Vector2 turn)
        {
            return turn.sqrMagnitude * scrollSensitivity * scrollSensitivity < Step * Step;
        }
    }
}
