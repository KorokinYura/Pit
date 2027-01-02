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
    /// <see cref="LocationMap"/> and its Ground, Walls, Decor and Zones tilemaps, painted with a <see cref="MapTile"/> of
    /// each tilemap's layer. Everything it created is destroyed on Dispose.
    /// </summary>
    public sealed class TestMaps : IDisposable
    {
        private readonly List<Object> _created = new List<Object>();
        private Texture2D? _clumpSheet;

        public TestMaps()
        {
            GroundTile = CreateTile("floor_tile", MapLayer.Ground);
            WallTile = CreateTile("wall_tile", MapLayer.Walls);
            DecorTile = CreateTile("bush_tile", MapLayer.Decor);
        }

        public MapTile GroundTile { get; }

        public MapTile WallTile { get; }

        public MapTile DecorTile { get; }

        public MapTile CreateTile(string name, MapLayer layer) => Create<MapTile>(name, layer);

        /// <summary>A tile of a wall that plays this many sprites of its own, as wide as a cell.</summary>
        public AnimatedMapTile CreateAnimatedTile(string name, int frameCount, float frameRate)
        {
            var tile = Create<AnimatedMapTile>(name, MapLayer.Walls);
            tile.Frames = new Sprite[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                tile.Frames[i] = CreateTile($"{name}_{i}", MapLayer.Walls, 64).sprite;
            }

            tile.sprite = tile.Frames[0];
            tile.FrameRate = frameRate;
            return tile;
        }

        /// <summary>A tile whose sprite is <paramref name="spriteWidth"/> pixels wide, 64 pixels per unit, pivoted at its foot.</summary>
        public MapTile CreateTile(string name, MapLayer layer, int spriteWidth)
        {
            var tile = CreateTile(name, layer);
            var texture = new Texture2D(spriteWidth, 64);
            _created.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, spriteWidth, 64f), new Vector2(0.5f, 0.25f), 64f);
            _created.Add(sprite);
            tile.sprite = sprite;
            return tile;
        }

        /// <summary>
        /// A ground tile that blends in play: 16 blend sprites named <c>{name}_blend_00</c> … <c>_15</c> (64×32, 64 pixels
        /// per unit, pivoted at their center, like the shipped ones), drawn over <paramref name="under"/>.
        /// </summary>
        public MapTile CreateBlendTile(string name, MapTile under, int blendOrder)
        {
            var tile = CreateTile(name, MapLayer.Ground);
            var texture = new Texture2D(64, 32);
            _created.Add(texture);
            tile.Blend = new Sprite[16];
            for (int mask = 0; mask < 16; mask++)
            {
                var sprite = Sprite.Create(texture, new Rect(0f, 0f, 64f, 32f), new Vector2(0.5f, 0.5f), 64f);
                sprite.name = $"{name}_blend_{mask:00}";
                _created.Add(sprite);
                tile.Blend[mask] = sprite;
            }

            tile.Under = under;
            tile.BlendOrder = blendOrder;
            return tile;
        }

        /// <summary>
        /// A decor tile drawn in play as clumps like the shipped ones: four, 24 pixels wide and 26 apart on the one sheet, from
        /// <paramref name="row"/> of it up, 64 pixels per unit, pivoted in the middle of their lowest row. Only what is sown has a soil.
        /// </summary>
        public MapTile CreateMeadowTile(string name, int row, int height, MapTile? soil = null)
        {
            if (_clumpSheet == null)
            {
                _clumpSheet = new Texture2D(104, 100);
                _created.Add(_clumpSheet);
            }

            var tile = CreateTile(name, MapLayer.Decor);
            tile.Clumps = new Sprite[4];
            for (int i = 0; i < tile.Clumps.Length; i++)
            {
                tile.Clumps[i] = Sprite.Create(_clumpSheet, new Rect(26f * i, row, 24f, height), new Vector2(0.5f, 0f), 64f);
                _created.Add(tile.Clumps[i]);
            }

            tile.sprite = tile.Clumps[0];
            tile.Soil = soil;
            return tile;
        }

        /// <summary>A tile that is not a <see cref="MapTile"/>, as the Tile Palette makes from a dragged sprite.</summary>
        public Tile CreatePlainTile(string name)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = name;
            _created.Add(tile);
            return tile;
        }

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
            map.Zones = CreateTilemap("Zones", root.transform);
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

        public void PaintGround(LocationMap map, int2 cell) => Paint(map.Ground, cell, GroundTile);

        public void PaintWall(LocationMap map, int2 cell) => Paint(map.Walls, cell, WallTile);

        public void PaintDecor(LocationMap map, int2 cell) => Paint(map.Decor, cell, DecorTile);

        /// <summary>A ground tile of water, as deep as said; play draws it only with a look and what lies under it.</summary>
        public MapTile CreateWaterTile(string name, WaterDepth depth, WaterLook? look = null, MapTile? under = null)
        {
            var tile = CreateTile(name, MapLayer.Ground);
            tile.Water = depth;
            tile.WaterLook = look;
            tile.Under = under;
            tile.IsBare = true;
            return tile;
        }

        /// <summary>A look of clear blue tones from dark to light, unlike any ground's, with a white glint and a red foam.</summary>
        public WaterLook CreateWaterLook(string name)
        {
            var look = ScriptableObject.CreateInstance<WaterLook>();
            look.name = name;
            for (int i = 0; i < look.Tones.Length; i++)
            {
                look.Tones[i] = new Color(0f, 0.1f * i, 0.3f + 0.1f * i);
            }

            look.Glint = Color.white;
            look.Foam = Color.red;
            look.Clearness = 0.4f;
            _created.Add(look);
            return look;
        }

        /// <summary>A zone tile, as zone_01_tile … zone_16_tile of the Zones palette.</summary>
        public MapTile CreateZoneTile(string name) => CreateTile(name, MapLayer.Zones);

        public void PaintZone(LocationMap map, MapTile zoneTile, params int2[] cells)
        {
            foreach (var cell in cells)
            {
                Paint(map.Zones, cell, zoneTile);
            }
        }

        public void Paint(Tilemap tilemap, int2 cell, TileBase tile) => tilemap.SetTile(new Vector3Int(cell.x, cell.y, 0), tile);

        public void Dispose()
        {
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        private TTile Create<TTile>(string name, MapLayer layer)
            where TTile : MapTile
        {
            var tile = ScriptableObject.CreateInstance<TTile>();
            tile.name = name;
            tile.Layer = layer;
            _created.Add(tile);
            return tile;
        }

        private Tilemap CreateTilemap(string name, Transform parent)
        {
            var tilemapObject = new GameObject(name);
            tilemapObject.transform.SetParent(parent, false);
            return tilemapObject.AddComponent<Tilemap>();
        }
    }
}
