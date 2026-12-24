using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>A group of touching cells of tall grass, or of a sown field, on the drawn map, and its strips once they are built.</summary>
    internal sealed class Meadow
    {
        public Meadow(int2 first, int2 end, int margin, Rect view, float highest, MeadowEdge edge, MapTile low, MapTile? high)
        {
            First = first;
            End = end;
            Start = first - margin;
            Size = end - first + 2 * margin;
            Cells = new MeadowCell[Size.x * Size.y];
            View = view;
            Highest = highest;
            Edge = edge;
            Low = low;
            High = high;
        }

        /// <summary>The cells its clumps may stand in: the meadow's own and one around them; past the last one.</summary>
        public int2 First { get; }

        /// <inheritdoc cref="First"/>
        public int2 End { get; }

        /// <summary>The first of <see cref="Cells"/> and their number on each axis: some more around, which count at the edge.</summary>
        public int2 Start { get; }

        /// <inheritdoc cref="Start"/>
        public int2 Size { get; }

        /// <summary>Row by row (x first).</summary>
        public MeadowCell[] Cells { get; }

        /// <summary>What it covers in the view root's space.</summary>
        public Rect View { get; }

        /// <summary>The height of its highest blades, in units.</summary>
        public float Highest { get; }

        public MeadowEdge Edge { get; }

        /// <summary>The kind it is of, the lower one of two.</summary>
        public MapTile Low { get; }

        /// <summary>The higher kind; null when there is one only.</summary>
        public MapTile? High { get; }

        /// <summary>What its strips are under; null until some are built.</summary>
        public Transform? Root { get; set; }

        /// <summary>Its strips for the near zooms and for the wide ones, at most one of the two shown; each null until it is built.</summary>
        public GameObject? Near { get; set; }

        /// <inheritdoc cref="Near"/>
        public GameObject? Wide { get; set; }

        public bool IsBuilt(bool isWide)
        {
            return (isWide ? Wide : Near) != null;
        }

        /// <summary>Shows the strips of a zoom and hides the others, those of the two that are built.</summary>
        public void Show(bool isWide)
        {
            if (Near != null)
            {
                Near.SetActive(!isWide);
            }

            if (Wide != null)
            {
                Wide.SetActive(isWide);
            }
        }
    }
}
