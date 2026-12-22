using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.Presentation.Loot
{
    /// <summary>
    /// Finds each label a place where it covers no icon and no label placed before it: where it wants to stand, or straight
    /// up from there, on top of what is in its way. All places are in the view root's space.
    /// </summary>
    public sealed class LabelStack
    {
        // Every icon of the location, sorted from the lowest edge up.
        private readonly List<Rect> _icons = new List<Rect>();
        private readonly List<Rect> _labels = new List<Rect>();
        // What stands over or under the label being placed.
        private readonly List<Obstacle> _column = new List<Obstacle>();
        // Kept: a method group given to Sort would allocate a delegate each time.
        private readonly Comparison<Rect> _fromLowest;

        public LabelStack()
        {
            _fromLowest = CompareFromLowest;
        }

        public void ClearIcons()
        {
            _icons.Clear();
        }

        /// <summary>In any order: a place doesn't depend on it, only how fast it is found (<see cref="SortIcons"/>).</summary>
        public void AddIcon(Rect icon)
        {
            _icons.Add(icon);
        }

        /// <summary>
        /// Once after the last icon, to save passes and nothing else: from the lowest up, a climb steps over most of a pile in
        /// one pass (another confirms that nothing is in the way any more), and unsorted it finds the same place in more.
        /// </summary>
        public void SortIcons()
        {
            _icons.Sort(_fromLowest);
        }

        /// <summary>A new layout: the icons stay.</summary>
        public void ClearLabels()
        {
            _labels.Clear();
        }

        /// <summary>Places a label and keeps the place for it.</summary>
        /// <param name="wanted">The middle of its lower edge.</param>
        /// <param name="gap">The least distance to an icon or another label.</param>
        /// <returns>The middle of its lower edge, at or above the one wanted.</returns>
        public Vector2 Place(Vector2 wanted, Vector2 size, float gap)
        {
            _column.Clear();
            float left = wanted.x - size.x * 0.5f - gap;
            float right = wanted.x + size.x * 0.5f + gap;
            Collect(_icons, left, right, wanted.y, gap);
            Collect(_labels, left, right, wanted.y, gap);
            float bottom = Climb(wanted.y, size.y + gap);
            _labels.Add(new Rect(wanted.x - size.x * 0.5f, bottom, size.x, size.y));
            return new Vector2(wanted.x, bottom);
        }

        private void Collect(List<Rect> rects, float left, float right, float bottom, float gap)
        {
            foreach (var rect in rects)
            {
                if (rect.xMin < right && rect.xMax > left && rect.yMax + gap > bottom)
                {
                    _column.Add(new Obstacle(rect.yMin, rect.yMax + gap));
                }
            }
        }

        /// <summary>
        /// The lowest free place reached by stepping onto whatever is in the way. It ends: a step goes to the top of an
        /// obstacle whose top was above, so each is stepped on once at most. The tops are stored, not summed again: a sum
        /// held at a higher precision than the place taken from it could stay above that place for ever.
        /// </summary>
        private float Climb(float bottom, float height)
        {
            bool isBlocked = true;
            while (isBlocked)
            {
                isBlocked = false;
                foreach (var obstacle in _column)
                {
                    if (bottom < obstacle.Top && obstacle.Bottom < bottom + height)
                    {
                        bottom = obstacle.Top;
                        isBlocked = true;
                    }
                }
            }

            return bottom;
        }

        private int CompareFromLowest(Rect a, Rect b)
        {
            return a.yMin.CompareTo(b.yMin);
        }

        private readonly struct Obstacle
        {
            public Obstacle(float bottom, float top)
            {
                Bottom = bottom;
                Top = top;
            }

            public float Bottom { get; }

            /// <summary>The lowest a label on top of it may stand.</summary>
            public float Top { get; }
        }
    }
}
