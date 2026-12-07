using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Location maps built in code like the shipped prefabs: an isometric grid with cell size (1, 0.5, 1), a
    /// <see cref="LocationMap"/> and its Ground, Walls and Decor tilemaps. Everything it created is destroyed on Dispose.
    /// </summary>
    public sealed class TestMaps : IDisposable
    {
        private readonly List<Object> _created = new List<Object>();

        public TestMaps()
        {
            Tile = ScriptableObject.CreateInstance<Tile>();
            _created.Add(Tile);
        }

        /// <summary>The tile every painted cell gets; the reader only asks whether a cell has one.</summary>
        public Tile Tile { get; }

        public LocationMap CreateEmpty()
        {
            var root = new GameObject("map");
            _created.Add(root);
            var grid = root.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);
            var map = root.AddComponent<LocationMap>();
            map.Ground = CreateTilemap("Ground", root.transform);
            map.Walls = CreateTilemap("Walls", root.transform);
            map.Decor = CreateTilemap("Decor", root.transform);
            return map;
        }

        /// <summary>A map with ground on every cell of <paramref name="size"/> and a wall on each listed cell.</summary>
        public LocationMap Create(int2 size, params int2[] walls)
        {
            var map = CreateEmpty();
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    PaintGround(map, new int2(x, y));
                }
            }

            foreach (var wall in walls)
            {
                PaintWall(map, wall);
            }

            return map;
        }

        public void PaintGround(LocationMap map, int2 cell) => map.Ground.SetTile(new Vector3Int(cell.x, cell.y, 0), Tile);

        public void PaintWall(LocationMap map, int2 cell) => map.Walls.SetTile(new Vector3Int(cell.x, cell.y, 0), Tile);

        public void PaintDecor(LocationMap map, int2 cell) => map.Decor.SetTile(new Vector3Int(cell.x, cell.y, 0), Tile);

        public void Dispose()
        {
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        private Tilemap CreateTilemap(string name, Transform parent)
        {
            var tilemapObject = new GameObject(name);
            tilemapObject.transform.SetParent(parent, false);
            return tilemapObject.AddComponent<Tilemap>();
        }
    }
}
