using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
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
                foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                {
                    var tile = tilemap.GetTile(cell);
                    if (tile != null)
                    {
                        tiles.Add(tile);
                    }
                }
            }

            var expected = new[] { "floor_tile", "floor_dark_tile", "floor_light_tile", "wall_tile", "bush_tile", "tree_tile", "fence_tile" };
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
        public void FloorShades_TintedCopiesOfTheFloor()
        {
            var floor = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "floor_tile.asset");
            var dark = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "floor_dark_tile.asset");
            var light = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "floor_light_tile.asset");

            // The shade is in the sprite, not a tile color: looks are content.
            foreach (var shade in new[] { dark, light })
            {
                Assert.That(shade.color, Is.EqualTo(Color.white), shade.name);
                Assert.That(shade.sprite, Is.Not.EqualTo(floor.sprite), shade.name);
                Assert.That(shade.sprite.rect, Is.EqualTo(floor.sprite.rect), shade.name);
                Assert.That(shade.sprite.pixelsPerUnit, Is.EqualTo(floor.sprite.pixelsPerUnit), shade.name);
                Assert.That(shade.sprite.pivot, Is.EqualTo(floor.sprite.pivot), shade.name);
            }
        }

        [Test]
        public void PropTiles_StandOnTheirCellLikeTheWall()
        {
            var wall = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "wall_tile.asset");

            // A prop's foot (its pivot) is where the wall's is: the cell's center, the middle of the footprint diamond
            // at the sprite's bottom, so a tall prop rises above its own cell and sorts there.
            foreach (var name in new[] { "bush_tile", "tree_tile", "fence_tile" })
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
