using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Navigation
{
    public sealed class CellLineTests
    {
        /// <summary>Water on (4, 4) and (5, 4), a wall on (4, 7); the lines are local to the arena.</summary>
        [TestCase(1.5f, 4.5f, 8.5f, 4.5f, true, Description = "straight across")]
        [TestCase(8.5f, 4.5f, 1.5f, 4.5f, true, Description = "and back")]
        [TestCase(4.2f, 1.1f, 4.2f, 9.9f, true, Description = "along the other axis")]
        [TestCase(2.5f, 2.5f, 7.5f, 6.5f, true, Description = "aslant")]
        [TestCase(1.5f, 7.9f, 5.2f, 4.9f, true, Description = "ends in it")]
        [TestCase(4.3f, 4.3f, 4.3f, 4.3f, true, Description = "a point in it")]
        [TestCase(1.5f, 3.9f, 8.5f, 3.9f, false, Description = "beside it")]
        [TestCase(1.5f, 5.5f, 4.5f, 5.1f, false, Description = "along its shore")]
        [TestCase(1.5f, 4.5f, 3.9f, 4.5f, false, Description = "ends before it")]
        [TestCase(1.5f, 7.5f, 8.5f, 7.5f, false, Description = "a wall is no water")]
        [TestCase(2.5f, 2.5f, 2.5f, 2.5f, false, Description = "a point on land")]
        public void IsBetween_CellsOnTheLine(float fromX, float fromY, float toX, float toY, bool isBetween)
        {
            var definitions = new TestContent().Create();
            var arena = definitions.Locations.Find(location => location.Key == "arena");
            arena.BlockedCells.Add(new int2(4, 7));
            new TestContent().AddLow(arena, new int2(4, 4), new int2(5, 4));
            var origin = new float2(2000f, 0f);
            using var content = new ContentBlobBuilder().Build(definitions);
            var map = new NavGridView(content, content.Value.FindLocation(new ContentId("arena")), origin);

            Assert.That(new CellLine().IsBetween(map, map.IsLow, origin + new float2(fromX, fromY), origin + new float2(toX, toY)), Is.EqualTo(isBetween));
        }
    }
}
