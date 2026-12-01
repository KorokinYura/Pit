using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Navigation
{
    public sealed class NavGridViewTests
    {
        private BlobAssetReference<ContentBlob> _content;

        [TearDown]
        public void DisposeContent()
        {
            if (_content.IsCreated)
            {
                _content.Dispose();
            }
        }

        [Test]
        public void ToCell_RoundsDownFromOrigin()
        {
            Assert.That(Arena().ToCell(new float2(2003.7f, 4.2f)), Is.EqualTo(new int2(3, 4)));
        }

        [Test]
        public void ToWorld_IsCellCenter()
        {
            Assert.That(Arena().ToWorld(new int2(3, 4)), Is.EqualTo(new float2(2003.5f, 4.5f)));
        }

        [Test]
        public void OutOfBounds_NotWalkable()
        {
            Assert.That(Arena().IsWalkable(new int2(10, 0)), Is.False);
        }

        [Test]
        public void Wall_NotWalkable()
        {
            Assert.That(Arena(wall: new int2(2, 2)).IsWalkable(new int2(2, 2)), Is.False);
        }

        [Test]
        public void FindWalkableNear_SkipsWall()
        {
            Assert.That(Arena(wall: new int2(1, 1)).TryFindWalkableCellNear(new int2(1, 1), out var cell), Is.True);
            Assert.That(cell, Is.EqualTo(new int2(0, 0)));
        }

        /// <summary>The arena (registry index 2, so origin (2000, 0)) with an optional wall cell.</summary>
        private NavGridView Arena(int2? wall = null)
        {
            var definitions = new TestContent().Create();
            if (wall.HasValue)
            {
                definitions.Locations.Find(l => l.Key == "arena").BlockedCells.Add(wall.Value);
            }

            _content = new ContentBlobBuilder().Build(definitions);
            var contentIndex = _content.Value.FindLocation(new ContentId("arena"));
            return new NavGridView(_content, contentIndex, new float2(2000f, 0f));
        }
    }
}
