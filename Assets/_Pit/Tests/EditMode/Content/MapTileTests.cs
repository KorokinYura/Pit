using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>What a map tile gives its tilemap to play: the frames of one that moves, nothing for one that stands still.</summary>
    public sealed class MapTileTests
    {
        private const int FrameCount = 4;
        private const float FrameRate = 8f;

        private TestMaps _maps = null!;
        private LocationMap _map = null!;

        [SetUp]
        public void CreateMap()
        {
            _maps = new TestMaps();
            _map = _maps.CreateEmpty();
        }

        [TearDown]
        public void DisposeMap()
        {
            _maps.Dispose();
        }

        [Test]
        public void Frames_PlayedAtTheirRate()
        {
            var tile = CreateMoving();

            Assert.That(DataAt(tile, Vector3Int.zero, out var data), Is.True);

            Assert.That(data.animatedSprites, Is.EqualTo(tile.Frames));
            Assert.That(data.animationSpeed, Is.EqualTo(FrameRate));
        }

        /// <summary>As the wind: a fire burns on in a paused game and doesn't race in a fast one.</summary>
        [Test]
        public void Frames_PlayedByUnscaledTime()
        {
            DataAt(CreateMoving(), Vector3Int.zero, out var data);

            Assert.That(data.flags, Is.EqualTo(TileAnimationFlags.UnscaledTime));
        }

        /// <summary>Two fires don't flicker alike, and one starts the same on every visit.</summary>
        [Test]
        public void StartTime_ByTheCell_WithinOneLoop()
        {
            var tile = CreateMoving();
            DataAt(tile, new Vector3Int(3, 4), out var here);
            DataAt(tile, new Vector3Int(3, 4), out var again);
            DataAt(tile, new Vector3Int(4, 3), out var there);

            Assert.That(again.animationStartTime, Is.EqualTo(here.animationStartTime));
            Assert.That(there.animationStartTime, Is.Not.EqualTo(here.animationStartTime).Within(1e-3f));
            Assert.That(new[] { here.animationStartTime, there.animationStartTime }, Is.All.InRange(0f, FrameCount / FrameRate));
        }

        [Test]
        public void NoFrames_StandsStill()
        {
            Assert.That(DataAt(_maps.WallTile, Vector3Int.zero, out _), Is.False);
        }

        /// <summary>At no frames a second a loop has no end to begin within.</summary>
        [Test]
        public void FramesWithoutARate_StandsStill()
        {
            var tile = CreateMoving();
            tile.FrameRate = 0f;

            Assert.That(DataAt(tile, Vector3Int.zero, out _), Is.False);
        }

        [Test]
        public void OnATilemap_OnlyTheMovingTileIsAnimated()
        {
            _map.Walls.SetTile(new Vector3Int(1, 1), CreateMoving());
            _map.Walls.SetTile(new Vector3Int(2, 1), _maps.WallTile);

            Assert.That(_map.Walls.GetAnimationFrameCount(new Vector3Int(1, 1)), Is.EqualTo(FrameCount));
            Assert.That(_map.Walls.GetAnimationFrameCount(new Vector3Int(2, 1)), Is.Zero);
        }

        /// <summary>Unity calls an override for every tile of a map when it is made, which a big location's way in pays for.</summary>
        [Test]
        public void PlainTile_HasNoAnimationCallback()
        {
            Assert.That(typeof(MapTile).GetMethod(nameof(TileBase.GetTileAnimationData))!.DeclaringType, Is.Not.EqualTo(typeof(MapTile)));
        }

        private bool DataAt(MapTile tile, Vector3Int cell, out TileAnimationData data)
        {
            data = default;
            return tile.GetTileAnimationData(cell, null!, ref data);
        }

        private AnimatedMapTile CreateMoving() => _maps.CreateAnimatedTile("fire_tile", FrameCount, FrameRate);
    }
}
