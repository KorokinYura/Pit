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
        public override void OnScroll(PointerEventData pointer)
        {
            var turn = pointer.scrollDelta;
            if (horizontal && !vertical && Mathf.Abs(turn.y) > Mathf.Abs(turn.x))
            {
                // The base class goes left then.
                pointer.scrollDelta = new Vector2(turn.y, 0f);
            }

            base.OnScroll(pointer);
            pointer.scrollDelta = turn;
        }

        protected override void SetContentAnchoredPosition(Vector2 position)
        {
            base.SetContentAnchoredPosition(Vector2Int.RoundToInt(position));
        }

        protected override void SetNormalizedPosition(float value, int axis)
        {
            base.SetNormalizedPosition(value, axis);
            SetContentAnchoredPosition(content.anchoredPosition);
        }
    }
}
