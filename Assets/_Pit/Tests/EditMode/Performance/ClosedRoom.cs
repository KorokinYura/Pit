using System.Linq;
using Pit.Sim.Content;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// One free cell with the eight round it blocked, put into a location's content before the world is made: nobody gets in, and nothing
    /// is shot in or out.
    /// </summary>
    public sealed class ClosedRoom
    {
        /// <summary>So many cells round the middle are free before: the walls stand in the open and close no other way.</summary>
        private const int Margin = 2;

        /// <param name="near">The room is built at the open place nearest to this cell.</param>
        public ClosedRoom(LocationDefinition location, int2 near)
        {
            const int side = 2 * Margin + 1;
            var blocked = location.BlockedCells.ToHashSet();
            var steps = Enumerable.Range(0, side * side).Select(i => new int2(i % side, i / side) - Margin).ToArray();
            Middle = Enumerable.Range(0, location.Size.x * location.Size.y).Select(i => new int2(i % location.Size.x, i / location.Size.x))
                .Where(cell => math.all(cell >= Margin) && math.all(cell < location.Size - Margin) && !steps.Any(step => blocked.Contains(cell + step)))
                .OrderBy(cell => math.distancesq(cell, near))
                .First();
            location.BlockedCells.AddRange(steps.Where(step => math.cmax(math.abs(step)) == 1).Select(step => Middle + step));
        }

        public int2 Middle { get; }
    }
}
