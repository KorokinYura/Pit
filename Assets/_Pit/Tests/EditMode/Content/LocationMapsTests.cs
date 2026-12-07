using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The painted location maps and the palette to paint them with: every shipped map draws on the scene's projection
    /// and sorting, and the palette holds the placeholder tiles.
    /// </summary>
    public sealed class LocationMapsTests
    {
        private const string PalettePath = "Assets/_Pit/Art/Palettes/Placeholders.prefab";
        private const string TilesFolder = "Assets/_Pit/Art/Placeholders/Tiles/";
        private const string RendererPath = "Assets/Settings/Renderer2D.asset";
        private const string PresentationConfigPath = "Assets/_Pit/Presentation/PresentationConfig.asset";

        /// <summary>The order the scene's wall tilemap sorted its tiles in before the maps became prefabs.</summary>
        private const TilemapRenderer.SortOrder WallSortOrder = TilemapRenderer.SortOrder.BottomLeft;

        [Test]
        public void EveryShippedMap_MatchesSceneGridAndLayers()
        {
            var maps = ShippedMaps();

            Assert.That(maps, Is.Not.Empty);
            foreach (var map in maps)
            {
                var grid = map.GetComponent<Grid>();
                Assert.That(grid, Is.Not.Null, map.name);
                Assert.That(grid.cellLayout, Is.EqualTo(GridLayout.CellLayout.Isometric), map.name);
                Assert.That(grid.cellSize, Is.EqualTo(new Vector3(1f, 0.5f, 1f)), map.name);
                Assert.That(map.transform.localPosition, Is.EqualTo(Vector3.zero), map.name);
                Assert.That(map.Ground, Is.Not.Null, map.name);
                Assert.That(map.Walls, Is.Not.Null, map.name);
                Assert.That(map.Decor, Is.Not.Null, map.name);
                // Children of the grid at its origin: their cells are the grid's.
                foreach (var tilemap in new[] { map.Ground, map.Walls, map.Decor })
                {
                    Assert.That(tilemap.transform.parent, Is.EqualTo(map.transform), tilemap.name);
                    Assert.That(tilemap.transform.localPosition, Is.EqualTo(Vector3.zero), tilemap.name);
                }

                var ground = map.Ground.GetComponent<TilemapRenderer>();
                Assert.That(ground, Is.Not.Null, map.name);
                Assert.That(ground.sortingLayerName, Is.EqualTo("Ground"), map.name);
                Assert.That(ground.mode, Is.EqualTo(TilemapRenderer.Mode.Chunk), map.name);
                var walls = map.Walls.GetComponent<TilemapRenderer>();
                Assert.That(walls, Is.Not.Null, map.name);
                Assert.That(walls.sortingLayerName, Is.EqualTo("Units"), $"{map.name}: walls sort with the units standing among them");
                Assert.That(walls.mode, Is.EqualTo(TilemapRenderer.Mode.Individual), map.name);
                Assert.That(walls.sortOrder, Is.EqualTo(WallSortOrder), map.name);
                var decor = map.Decor.GetComponent<TilemapRenderer>();
                Assert.That(decor, Is.Not.Null, map.name);
                Assert.That(decor.sortingLayerName, Is.EqualTo("Units"), $"{map.name}: decor sorts with the units walking through it");
                Assert.That(decor.mode, Is.EqualTo(TilemapRenderer.Mode.Individual), map.name);
                Assert.That(decor.sortOrder, Is.EqualTo(WallSortOrder), map.name);
                Assert.That(decor.sortingOrder, Is.EqualTo(walls.sortingOrder), $"{map.name}: decor and walls sort as one layer");
            }
        }

        [Test]
        public void Palette_HasThePlaceholderTiles()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath);
            Assert.That(palette, Is.Not.Null, PalettePath);
            var settings = new List<Object>(AssetDatabase.LoadAllAssetsAtPath(PalettePath)).Find(asset => asset is GridPalette);
            Assert.That(settings, Is.Not.Null, "the GridPalette sub-asset the Tile Palette window needs");
            var grid = palette.GetComponent<Grid>();
            Assert.That(grid, Is.Not.Null);
            Assert.That(grid.cellLayout, Is.EqualTo(GridLayout.CellLayout.Isometric));
            Assert.That(grid.cellSize, Is.EqualTo(new Vector3(1f, 0.5f, 1f)));

            var tiles = new List<TileBase>();
            foreach (var tilemap in palette.GetComponentsInChildren<Tilemap>())
            {
                tiles.AddRange(PaintedTiles(tilemap).Values);
            }

            var expected = new[]
            {
                "floor_tile", "floor_dark_tile", "floor_light_tile", "wall_tile", "bush_tile", "tree_tile", "fence_tile",
                "fence_y_tile", "road_tile", "grass_a_tile", "grass_b_tile", "grass_c_tile",
            };
            var placeholders = new List<TileBase>();
            foreach (var name in expected)
            {
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.sprite, Is.Not.Null, name);
                placeholders.Add(tile);
            }

            // Every placeholder is there; a tile Yura adds to the palette is his to add.
            Assert.That(tiles, Is.SupersetOf(placeholders));
        }

        [Test]
        public void GroundTiles_SameShapeAsTheFloor()
        {
            var floor = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "floor_tile.asset");
            var sprites = new List<Sprite> { floor.sprite };

            // The floor's shades, the grass shades and the road: each its own sprite on the floor's diamond. The color
            // is in the sprite, not a tile color: looks are content.
            foreach (var name in new[] { "floor_dark_tile", "floor_light_tile", "grass_a_tile", "grass_b_tile", "grass_c_tile", "road_tile" })
            {
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.color, Is.EqualTo(Color.white), name);
                Assert.That(tile.sprite, Is.Not.Null, name);
                Assert.That(sprites, Has.No.Member(tile.sprite), $"{name}: its own sprite");
                Assert.That(tile.sprite.rect, Is.EqualTo(floor.sprite.rect), name);
                Assert.That(tile.sprite.pixelsPerUnit, Is.EqualTo(floor.sprite.pixelsPerUnit), name);
                Assert.That(tile.sprite.pivot, Is.EqualTo(floor.sprite.pivot), name);
                sprites.Add(tile.sprite);
            }
        }

        [Test]
        public void PropTiles_StandOnTheirCellLikeTheWall()
        {
            var wall = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "wall_tile.asset");

            // A prop's foot (its pivot) is where the wall's is: the cell's center, the middle of the footprint diamond
            // at the sprite's bottom, so a tall prop rises above its own cell and sorts there.
            foreach (var name in new[] { "bush_tile", "tree_tile", "fence_tile", "fence_y_tile" })
            {
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.sprite, Is.Not.Null, name);
                Assert.That(tile.color, Is.EqualTo(Color.white), name);
                Assert.That(tile.colliderType, Is.EqualTo(Tile.ColliderType.None), $"{name}: blocking comes from the Walls tilemap, not a collider");
                Assert.That(tile.sprite.pixelsPerUnit, Is.EqualTo(wall.sprite.pixelsPerUnit), name);
                Assert.That(tile.sprite.rect.width, Is.EqualTo(wall.sprite.rect.width), $"{name}: one cell wide");
                Assert.That(tile.sprite.pivot, Is.EqualTo(new Vector2(tile.sprite.rect.width / 2f, wall.sprite.pivot.y)), name);
            }
        }

        [Test]
        public void EveryShippedTile_IsAMapTileOnItsOwnLayer()
        {
            var paletteTiles = new List<TileBase>();
            foreach (var tilemap in AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath).GetComponentsInChildren<Tilemap>())
            {
                paletteTiles.AddRange(PaintedTiles(tilemap).Values);
            }

            Assert.That(paletteTiles, Is.Not.Empty);
            foreach (var tile in paletteTiles)
            {
                Assert.That(tile, Is.InstanceOf<MapTile>(), $"palette tile {tile.name}");
            }

            foreach (var map in ShippedMaps())
            {
                foreach (var (tilemap, layer) in new[] { (map.Ground, MapLayer.Ground), (map.Walls, MapLayer.Walls), (map.Decor, MapLayer.Decor) })
                {
                    foreach (var painted in PaintedTiles(tilemap))
                    {
                        var where = $"{map.name} {layer} {painted.Key}: {painted.Value.name}";
                        Assert.That(painted.Value, Is.InstanceOf<MapTile>(), where);
                        Assert.That(((MapTile)painted.Value).Layer, Is.EqualTo(layer), where);
                    }
                }
            }
        }

        [Test]
        public void EveryShippedMap_GroundUnderEveryPropAndWall()
        {
            foreach (var map in ShippedMaps())
            {
                foreach (var tilemap in new[] { map.Walls, map.Decor })
                {
                    foreach (var cell in PaintedTiles(tilemap).Keys)
                    {
                        Assert.That(map.Ground.HasTile(cell), Is.True, $"{map.name} {tilemap.name} {cell}: ground under it");
                    }
                }
            }
        }

        /// <summary>
        /// Pins the settings that draw a nearer prop over a farther one (Yura, 2026-12-07): sprites of one sorting layer
        /// and order sort along the 2D renderer's custom axis (0, 1, 0), so the lower on screen (the nearer cell) is
        /// drawn later; unit bodies share the props' layer, so they sort among them. Walls and decor sorting one sprite
        /// each on that layer is checked in <see cref="EveryShippedMap_MatchesSceneGridAndLayers"/>.
        /// </summary>
        [Test]
        public void PropSorting_SettingsPinned()
        {
            var renderer = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(RendererPath));
            Assert.That(renderer.FindProperty("m_TransparencySortMode").intValue, Is.EqualTo((int)TransparencySortMode.CustomAxis));
            Assert.That(renderer.FindProperty("m_TransparencySortAxis").vector3Value, Is.EqualTo(new Vector3(0f, 1f, 0f)));
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            Assert.That(config.UnitLayer, Is.EqualTo("Units"), "unit bodies sort with the props");
        }

        private Dictionary<Vector3Int, TileBase> PaintedTiles(Tilemap tilemap)
        {
            var tiles = new Dictionary<Vector3Int, TileBase>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                var tile = tilemap.GetTile(cell);
                if (tile != null)
                {
                    tiles.Add(cell, tile);
                }
            }

            return tiles;
        }

        /// <summary>The map prefab of every location in the shipped catalog.</summary>
        private List<LocationMap> ShippedMaps()
        {
            var maps = new List<LocationMap>();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is LocationAsset location)
                {
                    Assert.That(location.Map, Is.Not.Null, location.name);
                    maps.Add(location.Map!);
                }
            }

            return maps;
        }
    }
}
