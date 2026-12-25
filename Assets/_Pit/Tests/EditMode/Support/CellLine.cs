using System;
using Pit.Sim.Navigation;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>Tells the tests which places have a cell of some kind between them, as water or a fence.</summary>
    public sealed class CellLine
    {
        /// <summary>
        /// Whether the straight line between two places on the map crosses a cell of the kind looked for, their own cells
        /// included. It walks the cells of the line and stops at the first one: no ray, about a read a cell.
        /// </summary>
        public bool IsBetween(in NavGridView map, Func<int2, bool> isOfKind, float2 from, float2 to)
        {
            var start = from - (map.ToWorld(int2.zero) - 0.5f);
            var way = to - from;
            var cell = map.ToCell(from);
            var end = map.ToCell(to);
            var step = (int2)math.sign(way);
            var cellLength = 1f / math.abs(way);
            // The share of the line at which it enters the next column, and the next row.
            var next = math.select(start - cell, cell + 1 - start, way > 0f) * cellLength;
            while (!isOfKind(cell))
            {
                if (math.all(cell == end))
                {
                    return false;
                }

                // An axis that has arrived never steps on, so rounding can't lead past the end.
                bool isColumnNext = cell.x != end.x && (cell.y == end.y || next.x < next.y);
                if (isColumnNext)
                {
                    cell.x += step.x;
                    next.x += cellLength.x;
                }
                else
                {
                    cell.y += step.y;
                    next.y += cellLength.y;
                }
            }

            return true;
        }
    }
}
