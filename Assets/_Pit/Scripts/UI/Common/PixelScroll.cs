using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>A scroll view whose content stays on whole canvas units, so its texts stay on whole pixels.</summary>
    public sealed class PixelScroll : ScrollRect
    {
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
