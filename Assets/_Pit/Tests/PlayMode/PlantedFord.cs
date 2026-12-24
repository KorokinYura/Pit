using System;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Water over all of the screen around a cell, on the map the game draws, made by the game's own <see cref="WaterSurface"/> from the
    /// tiles of the painted map: shallow, or covered as under a bridge, which looks alike and is walked on. Only its drawing
    /// knows of it, no unit's way. <see cref="Dispose"/> draws the map's own waters again.
    /// </summary>
    public sealed class PlantedFord : IDisposable
    {
        // More than MaxZoom shows on a 16:9 screen to any side.
        private const int Half = 40;
        // The object WaterSurface puts its waters under.
        private const string Waters = "Waters";

        private readonly LocationMap _map;
        private readonly LocationMap _painted;
        private readonly int2 _middle;
        private readonly WaterSurface _surface;
        private readonly GroundTiles _ground = new GroundTiles();

        /// <param name="surface">The game's, which has drawn the waters of <paramref name="map"/>.</param>
        /// <param name="painted">The map as it is painted; only read.</param>
        public PlantedFord(LocationMap map, LocationMap painted, int2 middle, WaterSurface surface)
        {
            _map = map;
            _painted = painted;
            _middle = middle;
            _surface = surface;
        }

        /// <summary>How many cells were filled last.</summary>
        public int CellCount { get; private set; }

        /// <summary>Fills the screen with water of this depth, in this call.</summary>
        public void Fill(WaterDepth depth)
        {
            _ground.Read(_painted.Ground);
            var tile = _ground.Used.ToArray().OfType<MapTile>().FirstOrDefault(used => used.Water == depth);
            Assert.That(tile, Is.Not.Null, $"the painted map has {depth} water");
            CellCount = 0;
            for (int i = 0; i < _ground.Tiles.Length; i++)
            {
                if (_ground.Tiles[i] != null && math.all(math.abs(_ground.CellAt(i) - _middle) <= Half))
                {
                    _ground.Replace(i, tile!);
                    CellCount++;
                }
            }

            Draw();
        }

        public void Dispose()
        {
            // The game may have gone on to another map, which took this one's waters away.
            if (_map != null)
            {
                _ground.Read(_painted.Ground);
                Draw();
            }
        }

        /// <summary>What was read is never written to the painted map: the next read lets go of it.</summary>
        private void Draw()
        {
            var old = _map.transform.Find(Waters);
            if (old != null)
            {
                // It is there until the frame ends.
                old.gameObject.SetActive(false);
                old.SetParent(null);
                Object.Destroy(old.gameObject);
            }

            _surface.Draw(_map, _ground);
            _surface.Finish();
        }
    }
}
