using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The shipped field's bandit camp with a wall in place of its fence, and of its gates only the two its roads lead through. Shots fly over
    /// the shipped fence and it has more gates, so nobody has a long way round it; a map may have such a wall all the same, and it is the
    /// hardest case for the searches, so the cases that measure long ways keep it.
    /// </summary>
    public sealed class WalledCamp
    {
        private const int GateWidth = 4;
        private const int RoadGates = 2;
        private readonly int2 _low = new int2(158, 158);
        private readonly int2 _high = new int2(190, 190);
        /// <summary>The first cells of the gates no road leads through, and the way each runs.</summary>
        private readonly (int2 First, int2 Step)[] _otherGates =
        {
            (new int2(190, 173), new int2(0, 1)), (new int2(178, 190), new int2(1, 0)), (new int2(178, 158), new int2(1, 0)),
        };

        public void WallUp(LocationDefinition field)
        {
            var gates = _otherGates.SelectMany(gate => Enumerable.Range(0, GateWidth).Select(i => gate.First + i * gate.Step)).ToList();
            Assert.That(field.BlockedCells.Intersect(gates), Is.Empty, "precondition: the fence has its gates there");
            field.BlockedCells.AddRange(gates);
            field.LowCells.RemoveAll(IsOnTheFence);
            int sides = 4 * (_high.x - _low.x);
            Assert.That(field.BlockedCells.Distinct().Count(IsOnTheFence), Is.EqualTo(sides - RoadGates * GateWidth), "precondition: a wall all round but for the gates the roads lead through");
        }

        private bool IsOnTheFence(int2 cell)
        {
            bool isWithin = math.all(cell >= _low) && math.all(cell <= _high);
            return isWithin && (math.any(cell == _low) || math.any(cell == _high));
        }
    }
}
