using NUnit.Framework;
using Pit.Core.Grid;

namespace Pit.Core.Tests.Grid
{
    public class GridMapTests
    {
        [Test] public void DistanceTo_IsChebyshev() => Assert.That(new GridPos(0, 0).DistanceTo(new GridPos(3, 5)), Is.EqualTo(5));
        [Test] public void ToString_IsXY() => Assert.That(new GridPos(2, 7).ToString(), Is.EqualTo("(2,7)"));
        [Test] public void Equality_ByValue()
        {
            Assert.That(new GridPos(1, 2) == new GridPos(1, 2), Is.True);
            Assert.That(new GridPos(1, 2) != new GridPos(2, 1), Is.True);
            Assert.That(new GridPos(1, 2).GetHashCode(), Is.EqualTo(new GridPos(1, 2).GetHashCode()));
        }
        [Test] public void OutOfBounds_NotWalkable() => Assert.That(new GridMap(5, 5).IsWalkable(new GridPos(5, 0)), Is.False);
        [Test] public void NegativeOutOfBounds_NotWalkable() => Assert.That(new GridMap(5, 5).IsWalkable(new GridPos(-1, 0)), Is.False);
        [Test] public void SetBlocked_TogglesWalkable()
        {
            var m = new GridMap(5, 5);
            var p = new GridPos(2, 2);
            Assert.That(m.IsWalkable(p), Is.True);
            m.SetBlocked(p, true);
            Assert.That(m.IsWalkable(p), Is.False);
            m.SetBlocked(p, false);
            Assert.That(m.IsWalkable(p), Is.True);
        }
    }
}
