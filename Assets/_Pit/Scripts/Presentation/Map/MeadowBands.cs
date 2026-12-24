using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The bands of one height a meadow is cut into, and which of them are built. They start at multiples of the height over the
    /// whole map, so all meadows' bands are the same; a band's number is that multiple.
    /// </summary>
    internal sealed class MeadowBands
    {
        private readonly int _first;
        private readonly bool[] _isBuilt;

        /// <param name="height">In art pixels.</param>
        /// <param name="firstRow">The meadow's lowest row of clumps (<see cref="PlaceClumps.RowHeight"/>).</param>
        /// <param name="endRow">Past its highest one.</param>
        public MeadowBands(string name, int height, int firstRow, int endRow)
        {
            Name = name;
            Height = height;
            Rows = height / PlaceClumps.RowHeight;
            _first = BandOf(firstRow);
            _isBuilt = new bool[BandOf(endRow - 1) + 1 - _first];
        }

        public string Name { get; }

        /// <summary>In art pixels.</summary>
        public int Height { get; }

        /// <summary>How many rows of clumps a band has.</summary>
        public int Rows { get; }

        /// <summary>What the strips are under; null until there is one.</summary>
        public GameObject? Root { get; set; }

        /// <summary>The lowest missing bands with one of the meadow's rows from one up to another: as many as follow each other.</summary>
        public bool TryFindMissing(int firstRow, int endRow, out int first, out int end)
        {
            int past = BandOf(endRow - 1) + 1;
            first = BandOf(firstRow);
            while (first < past && IsBuilt(first))
            {
                first++;
            }

            end = first;
            while (end < past && !IsBuilt(end))
            {
                end++;
            }

            return end > first;
        }

        /// <summary>The same for the missing band nearest to a row and those that follow it away from there, a given number at most.</summary>
        public bool TryFindNearest(int firstRow, int endRow, int row, int most, out int first, out int end)
        {
            int low = BandOf(firstRow);
            int past = BandOf(endRow - 1) + 1;
            int middle = math.clamp(BandOf(row), low, past - 1);
            for (int away = 0; away < past - low; away++)
            {
                if (middle + away < past && !IsBuilt(middle + away))
                {
                    first = middle + away;
                    end = first + 1;
                    while (end < past && end - first < most && !IsBuilt(end))
                    {
                        end++;
                    }

                    return true;
                }

                if (middle - away >= low && !IsBuilt(middle - away))
                {
                    end = middle - away + 1;
                    first = end - 1;
                    while (first > low && end - first < most && !IsBuilt(first - 1))
                    {
                        first--;
                    }

                    return true;
                }
            }

            first = 0;
            end = 0;
            return false;
        }

        public void MarkBuilt(int first, int end)
        {
            for (int band = first; band < end; band++)
            {
                _isBuilt[band - _first] = true;
            }
        }

        private bool IsBuilt(int band)
        {
            return _isBuilt[band - _first];
        }

        private int BandOf(int row)
        {
            return (int)math.floor((float)row / Rows);
        }
    }
}
