using Pit.Presentation.Map;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Which passage of the watched location (<see cref="PassageMarks"/>) a screen point shows, for an order to go through it: hit
    /// where its entrance is drawn or within a cell of its place, on the ground; its mark is drawn inside that.
    /// </summary>
    public sealed class PassagePointer
    {
        private const float GroundReach = 1f;

        private readonly PresentationScene _scene;
        private readonly IsoProjection _projection;
        private readonly PassageMarks _marks;

        public PassagePointer(PresentationScene scene, IsoProjection projection, PassageMarks marks)
        {
            _scene = scene;
            _projection = projection;
            _marks = marks;
        }

        /// <summary>The marked one drawn at the point, else the one whose place is nearest; a default one with false for none, as always in the hub view.</summary>
        public bool TryPick(Vector2 screenPosition, out VisiblePassage passage)
        {
            passage = default;
            // By index: a foreach over the interface would allocate its enumerator.
            var visible = _marks.Visible;
            if (visible.Count == 0)
            {
                return false;
            }

            var ground = _projection.ToLocal(_scene.ViewPointAt(screenPosition));
            float nearest = GroundReach;
            for (int i = 0; i < visible.Count; i++)
            {
                var candidate = visible[i];
                float distance = candidate.Area.Contains(ground) ? 0f : math.distance(ground, candidate.LocalPosition);
                if (distance <= nearest)
                {
                    passage = candidate;
                    nearest = distance;
                }
            }

            return passage.Entity != Entity.Null;
        }

        /// <summary>The place of a passage not found yet whose entrance is drawn at the point: an order walks there and says nothing of it.</summary>
        public bool TryPickUnfound(Vector2 screenPosition, out float2 localPosition)
        {
            localPosition = default;
            var unfound = _marks.Unfound;
            if (unfound.Count == 0)
            {
                return false;
            }

            var ground = _projection.ToLocal(_scene.ViewPointAt(screenPosition));
            for (int i = 0; i < unfound.Count; i++)
            {
                if (unfound[i].Area.Contains(ground))
                {
                    localPosition = unfound[i].LocalPosition;
                    return true;
                }
            }

            return false;
        }
    }
}
