using UnityEngine;
using UnityEngine.UI;

namespace Pit.Tests.Support
{
    /// <summary>Where the parts of a stage's canvas are, once laid out.</summary>
    public sealed class UiLayout
    {
        private readonly Canvas _canvas;

        public UiLayout(Canvas canvas)
        {
            _canvas = canvas;
        }

        public void LayOut()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var scroll in _canvas.GetComponentsInChildren<ScrollRect>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            }

            Canvas.ForceUpdateCanvases();
        }

        /// <summary>In canvas units, from the top left corner of a part that holds it: y goes up.</summary>
        public Rect BoundsIn(Component outer, Component part)
        {
            var corner = BoundsOf(outer);
            var bounds = BoundsOf(part);
            bounds.position -= new Vector2(corner.xMin, corner.yMax);
            return bounds;
        }

        public Rect BoundsOf(Component part)
        {
            var corners = new Vector3[4];
            ((RectTransform)part.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        public bool IsInside(Component box, Component part)
        {
            const float Slack = 0.01f;
            var outer = BoundsOf(box);
            var inner = BoundsOf(part);
            return inner.xMin >= outer.xMin - Slack && inner.xMax <= outer.xMax + Slack && inner.yMin >= outer.yMin - Slack && inner.yMax <= outer.yMax + Slack;
        }
    }
}
