using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>A group of touching cells of tall grass, or of a sown field, on the drawn map, and its strips once they are built.</summary>
    internal sealed class Meadow
    {
        // Not in the config: they follow the cells. A line of cells (x + y the same) lies CellAbove over the last one, so what stands
        // in the middle of a cell has its foot where a band starts or, in a wide one, also in its middle.
        private const int NearBand = PlaceClumps.CellAbove;
        private const int WideBand = 2 * PlaceClumps.CellAbove;
        private const int RowsPerLine = PlaceClumps.CellAbove / PlaceClumps.RowHeight;

        public Meadow(int2 first, int2 end, int margin, Rect view, float highest, float aside, MeadowEdge edge, MapTile low, MapTile? high)
        {
            First = first;
            End = end;
            Start = first - margin;
            Size = end - first + 2 * margin;
            Cells = new MeadowCell[Size.x * Size.y];
            View = view;
            Highest = highest;
            Aside = aside;
            Edge = edge;
            Low = low;
            High = high;
            // A cell's lowest corner is a line of cells above the map's origin for each cell on either axis.
            FirstRow = (first.x + first.y) * RowsPerLine;
            EndRow = (end.x + end.y) * RowsPerLine;
            Near = new MeadowBands("Near", NearBand, FirstRow, EndRow);
            Wide = new MeadowBands("Wide", WideBand, FirstRow, EndRow);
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

        /// <summary>How far aside from its foot a clump may be drawn, in units: half its width and as far as it leans.</summary>
        public float Aside { get; }

        public MeadowEdge Edge { get; }

        /// <summary>Its lowest row of clumps, a row being <see cref="PlaceClumps.RowHeight"/> times its number above the map's origin; past the highest.</summary>
        public int FirstRow { get; }

        /// <inheritdoc cref="FirstRow"/>
        public int EndRow { get; }

        /// <summary>The kind it is of, the lower one of two.</summary>
        public MapTile Low { get; }

        /// <summary>The higher kind; null when there is one only.</summary>
        public MapTile? High { get; }

        /// <summary>What its strips are under; null until some are built.</summary>
        public Transform? Root { get; set; }

        /// <summary>Its strips for the near zooms and for the wide ones, at most those of one of the two shown.</summary>
        public MeadowBands Near { get; }

        /// <inheritdoc cref="Near"/>
        public MeadowBands Wide { get; }

        /// <summary>
        /// The rows whose clumps may reach into an area of the view root's space, by the meadow's rectangle alone: a rough answer that
        /// costs nothing. False when there is none.
        /// </summary>
        public bool TryFindRows(Rect area, out int first, out int end)
        {
            float rowHeight = View.height / (EndRow - FirstRow);
            first = math.max(FirstRow, FirstRow + (int)math.floor((area.yMin - View.yMin - Highest) / rowHeight));
            end = math.min(EndRow, FirstRow + (int)math.floor((area.yMax - View.yMin) / rowHeight) + 1);
            return area.xMin < View.xMax + Aside && area.xMax > View.xMin - Aside && end > first;
        }

        /// <summary>
        /// Leaves of some rows those that have clumps which may show in an area, by the cells they stand around; false when none is
        /// left. A meadow is seldom a diamond, so much of its rectangle (<see cref="View"/>) is empty.
        /// </summary>
        public bool TryNarrow(Rect area, ref int first, ref int end)
        {
            // Along the screen x - y counts, up it x + y.
            int left = First.x - End.y;
            float columnWidth = View.width / (End.x - First.y - left);
            // A foot stands within reach of the middle of one of its cells.
            float reach = Edge.Reach * math.SQRT2;
            float firstColumn = left + (area.xMin - View.xMin - Aside) / columnWidth - reach;
            float lastColumn = left + (area.xMax - View.xMin + Aside) / columnWidth + reach;
            int reachRows = (int)math.ceil(reach * RowsPerLine);
            int lowest = end;
            int highest = first - 1;
            for (int i = 0; i < Cells.Length; i++)
            {
                if (Cells[i].Kind != MeadowCellKind.Low && Cells[i].Kind != MeadowCellKind.High)
                {
                    continue;
                }

                var cell = Start + new int2(i % Size.x, i / Size.x);
                int column = cell.x - cell.y;
                int row = (cell.x + cell.y + 1) * RowsPerLine;
                if (column >= firstColumn && column <= lastColumn && row + reachRows >= first && row - reachRows < end)
                {
                    lowest = math.min(lowest, row - reachRows);
                    highest = math.max(highest, row + reachRows);
                }
            }

            first = math.max(first, lowest);
            end = math.min(end, highest + 1);
            return end > first;
        }

        /// <summary>What some of its bands cover in the view root's space, from a side of the meadow to the other.</summary>
        public Rect ViewOf(MeadowBands bands, int firstBand, int endBand)
        {
            float rowHeight = View.height / (EndRow - FirstRow);
            float low = View.yMin + (math.max(firstBand * bands.Rows, FirstRow) - FirstRow) * rowHeight;
            float high = View.yMin + (math.min(endBand * bands.Rows, EndRow) - FirstRow) * rowHeight;
            return Rect.MinMaxRect(View.xMin, low, View.xMax, high);
        }

        /// <summary>Its bands for a zoom.</summary>
        public MeadowBands BandsOf(bool isWide)
        {
            return isWide ? Wide : Near;
        }

        /// <summary>Shows the strips of a zoom and hides the others, as far as they are built.</summary>
        public void Show(bool isWide)
        {
            if (Near.Root != null)
            {
                Near.Root.SetActive(!isWide);
            }

            if (Wide.Root != null)
            {
                Wide.Root.SetActive(isWide);
            }
        }
    }
}
