using Pit.Sim.Content;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws the watched location's map from its content blob: a floor tile on every walkable cell, a wall tile on every
    /// blocked one. Redrawn only when the watched location changes; the hub view draws nothing. Without the content
    /// singleton the map stays as drawn (the watched location freezes) and is redrawn when it is back.
    /// </summary>
    public sealed class MapView
    {
        private readonly WatchedLocation _watched;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _contentQuery;

        public MapView(World world, WatchedLocation watched, PresentationScene scene, PresentationConfig config)
        {
            _watched = watched;
            _scene = scene;
            _config = config;
            // Owned by the world and disposed with it.
            _contentQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        public void Sync()
        {
            if (!_watched.Changed)
            {
                return;
            }

            _scene.FloorTilemap.ClearAllTiles();
            _scene.WallTilemap.ClearAllTiles();
            if (!_watched.IsLocation || !_contentQuery.TryGetSingleton<ContentDatabase>(out var content))
            {
                return;
            }

            Draw(ref content.Blob.Value.Locations[_watched.ContentIndex]);
        }

        private void Draw(ref LocationBlob location)
        {
            int cellCount = location.Size.x * location.Size.y;
            var floorTiles = new TileBase?[cellCount];
            var wallTiles = new TileBase?[cellCount];
            for (int cell = 0; cell < cellCount; cell++)
            {
                if (location.Walkable[cell])
                {
                    floorTiles[cell] = _config.FloorTile;
                }
                else
                {
                    wallTiles[cell] = _config.WallTile;
                }
            }

            // A block is filled x first, then y: the same order as the blob's cell index (y * Size.x + x).
            var bounds = new BoundsInt(0, 0, 0, location.Size.x, location.Size.y, 1);
            _scene.FloorTilemap.SetTilesBlock(bounds, floorTiles);
            _scene.WallTilemap.SetTilesBlock(bounds, wallTiles);
        }
    }
}
