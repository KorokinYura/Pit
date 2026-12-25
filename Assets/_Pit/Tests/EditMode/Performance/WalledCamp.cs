using NUnit.Framework;
using Pit.Sim.Content;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The shipped field's bandit camp with a wall in place of its fence. Shots fly over the shipped fence, so nobody with a bow has a long
    /// way round it; a map may have such a wall all the same, and it is the hardest case for the searches, so the cases that measure long
    /// ways keep it.
    /// </summary>
    public sealed class WalledCamp
    {
        private readonly int2 _low = new int2(158, 158);
        private readonly int2 _high = new int2(190, 190);

        public void WallUp(LocationDefinition field)
        {
            int fence = field.LowCells.RemoveAll(IsOnTheFence);
            Assert.That(fence, Is.GreaterThan(80), "precondition: the camp's fence stands there");
        }

        private bool IsOnTheFence(int2 cell)
        {
            bool isWithin = math.all(cell >= _low) && math.all(cell <= _high);
            return isWithin && (math.any(cell == _low) || math.any(cell == _high));
        }
    }
}
