using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Village;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The painted location maps and the palettes to paint them with: every shipped map draws on the scene's projection
    /// and sorting, the Placeholders palette holds the placeholder tiles and the Zones palette the zone tiles.
    /// </summary>
    public sealed class LocationMapsTests
    {
        private const string PalettePath = "Assets/_Pit/Art/Palettes/Placeholders.prefab";
        private const string ZonePalettePath = "Assets/_Pit/Art/Palettes/Zones.prefab";
        private const string VillagePalettePath = "Assets/_Pit/Art/Palettes/Village.prefab";
        private const string OutpostPalettePath = "Assets/_Pit/Art/Palettes/Outpost.prefab";
        private const string FieldsPalettePath = "Assets/_Pit/Art/Palettes/Fields.prefab";
        private const string ForestPalettePath = "Assets/_Pit/Art/Palettes/Forest.prefab";
        private const string CavePalettePath = "Assets/_Pit/Art/Palettes/Cave.prefab";
        private const string CaveManifestPath = "Assets/_Pit/Art/Cave/cave.manifest.json";
        private const int LeastWalkSpots = 40;
        private const int ZoneTileCount = 16;
        private const string GardenTile = "garden_row_tile";
        private const string WheatTile = "wheat_tile";
        private const string FlowerBedTile = "flower_bed_tile";
        private const string YoungPineTile = "young_pine_tile";
        private const string CampfireTile = "campfire_tile";
        private const int CampfireFrames = 8;
        private const string TilesFolder = PlaceholderTiles.Folder;
        private const string VillageTilesFolder = "Assets/_Pit/Art/Village/Tiles/";
        private const string ForestFolder = "Assets/_Pit/Art/Forest/";
        private const string ForestTilesFolder = ForestFolder + "Tiles/";
        private const string ArtFolder = "Assets/_Pit/Art";
        private const string SwayMask = "_SwayMask";
        private const string GrassMixPath = "Assets/_Pit/Art/Palettes/GrassMix.asset";
        private const string RendererPath = "Assets/Settings/Renderer2D.asset";
        private const string PresentationConfigPath = ShippedPresentation.ConfigPath;

        /// <summary>The order the scene's wall tilemap sorted its tiles in before the maps became prefabs.</summary>
        private const TilemapRenderer.SortOrder WallSortOrder = TilemapRenderer.SortOrder.BottomLeft;

        private readonly PlaceholderTiles _placeholders = new PlaceholderTiles();
        /// <summary>What does not grow in the old forest, by the start of its name: the wind leaves it.</summary>
        private readonly string[] _stillInTheForest = { "mossy_", "oak_stump_", "toadstools_", "cobweb_", "bones", "light_spot_" };
        /// <summary>
        /// The outpost's trees where a tall one would cover the road's end, which nobody walks on past the soldiers.
        /// </summary>
        private readonly int2[] _outpostTrees =
        {
            new int2(0, 9), new int2(1, 9), new int2(0, 10), new int2(1, 10), new int2(2, 10), new int2(6, 14), new int2(0, 19), new int2(1, 19),
            new int2(2, 19),
        };
        /// <summary>The outpost's tree where a tall one would cover whoever enters: a young pine, too low to reach that far up the screen.</summary>
        private readonly int2 _outpostEntryPine = new int2(51, 10);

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

            var placeholders = new List<TileBase>();
            foreach (var name in _placeholders.All().Select(tile => tile.Name).Concat(_placeholders.Water).Concat(_placeholders.Lilies).Concat(_placeholders.Bridge))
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

            // The floor's shades, the grass shades, the road, dirt and worn grass, the waters' for painting: each its own sprite on the floor's diamond. The color
            // is in the sprite, not a tile color: looks are content.
            foreach (var name in _placeholders.Ground.Concat(_placeholders.Water))
            {
                if (name == "floor_tile")
                {
                    continue;
                }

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

        /// <summary>
        /// A map tile blends in play with exactly 16 blend sprites (one per corner mask) or none; a blending tile is a
        /// ground tile with a ground <see cref="MapTile.Under"/> that does not blend itself, and each blend sprite has the
        /// floor's diamond, so it lines up on its corner.
        /// </summary>
        [Test]
        public void BlendTiles_SixteenOrNone_WithUnder()
        {
            var floor = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "floor_tile.asset");
            var tiles = AssetDatabase.FindAssets("t:MapTile", new[] { "Assets/_Pit" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid))).ToList();

            Assert.That(tiles, Is.Not.Empty);
            foreach (var tile in tiles)
            {
                Assert.That(tile.Blend, Is.Not.Null, tile.name);
                Assert.That(tile.Blend.Length, Is.EqualTo(0).Or.EqualTo(16), $"{tile.name}: 16 blend sprites or none");
                if (tile.Blend.Length == 0)
                {
                    if (tile.Water == WaterDepth.None)
                    {
                        Assert.That(tile.Under, Is.Null, $"{tile.name}: Under only with a blend or water");
                    }

                    continue;
                }

                Assert.That(tile.Layer, Is.EqualTo(MapLayer.Ground), $"{tile.name}: only ground blends");
                Assert.That(tile.Under, Is.Not.Null, $"{tile.name}: a blend needs its Under");
                Assert.That(tile.Under!.Layer, Is.EqualTo(MapLayer.Ground), $"{tile.name}: Under is ground");
                Assert.That(tile.Under.Blend, Is.Empty, $"{tile.name}: Under does not blend itself");
                var sprites = new List<Sprite>();
                for (int mask = 0; mask < 16; mask++)
                {
                    var sprite = tile.Blend[mask];
                    var where = $"{tile.name} blend {mask}";
                    Assert.That(sprite, Is.Not.Null, where);
                    Assert.That(sprites, Has.No.Member(sprite), $"{where}: its own sprite");
                    Assert.That(sprite.rect, Is.EqualTo(floor.sprite.rect), where);
                    Assert.That(sprite.pixelsPerUnit, Is.EqualTo(floor.sprite.pixelsPerUnit), where);
                    Assert.That(sprite.pivot, Is.EqualTo(floor.sprite.pivot), where);
                    sprites.Add(sprite);
                }
            }
        }

        /// <summary>
        /// Road and dirt blend into the grass, dark grass around the groves, dry grass in the meadows and worn grass too. In the old
        /// forest the dirt and the worn grass blend into its floor, over the moss.
        /// </summary>
        [Test]
        public void BlendingGroundTiles_HaveTheirBlends()
        {
            var blending = new[]
            {
                (TilesFolder, "road_tile", "road", "grass_a_tile", 30), (TilesFolder, "dirt_tile", "dirt", "grass_b_tile", 20),
                (TilesFolder, "grass_dark_tile", "grass_dark", "grass_a_tile", 10), (TilesFolder, "grass_dry_tile", "grass_dry", "grass_c_tile", 0),
                (TilesFolder, "worn_grass_tile", "worn_grass", "grass_a_tile", 5),
                (ForestTilesFolder, "moss_tile", "moss", "forest_floor_a_tile", 0), (ForestTilesFolder, "forest_path_tile", "dirt", "forest_floor_a_tile", 10),
                (ForestTilesFolder, "forest_clearing_tile", "worn_grass", "forest_floor_a_tile", 20),
            };
            foreach (var (folder, name, art, under, order) in blending)
            {
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(folder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.sprite.name, Is.EqualTo(art), $"{name}: the full tile is what painting shows");
                Assert.That(tile.Blend.Length, Is.EqualTo(16), name);
                for (int mask = 0; mask < 16; mask++)
                {
                    Assert.That(tile.Blend[mask].name, Is.EqualTo($"{art}_blend_{mask:00}"), $"{name} blend {mask}");
                }

                Assert.That(tile.Under, Is.SameAs(AssetDatabase.LoadAssetAtPath<MapTile>(folder + under + ".asset")), name);
                Assert.That(tile.BlendOrder, Is.EqualTo(order), name);
            }
        }

        [Test]
        public void PropTiles_StandOnTheirCellLikeTheWall()
        {
            var wall = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "wall_tile.asset");

            // A prop's foot (its pivot) is where the wall's is: the cell's center, the middle of the footprint diamond
            // at the sprite's bottom, so a tall prop rises above its own cell and sorts there. A prop may be wider than
            // its cell (a crown, a boulder), centered on the foot; blocking stays one cell (the bake never reads sprites).
            // The rule: a Walls prop is at least one cell wide; a Decor prop (a stone, mushrooms) may be narrower.
            foreach (var name in _placeholders.Walls.Concat(_placeholders.Decor))
            {
                if (name == "wall_tile")
                {
                    continue;
                }

                var tile = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.sprite, Is.Not.Null, name);
                Assert.That(tile.color, Is.EqualTo(Color.white), name);
                Assert.That(tile.colliderType, Is.EqualTo(Tile.ColliderType.None), $"{name}: blocking comes from the Walls tilemap, not a collider");
                Assert.That(tile.sprite.pixelsPerUnit, Is.EqualTo(wall.sprite.pixelsPerUnit), name);
                if (_placeholders.Walls.Contains(name))
                {
                    Assert.That(tile.sprite.rect.width, Is.GreaterThanOrEqualTo(wall.sprite.rect.width), $"{name}: a wall prop is at least one cell wide");
                }

                Assert.That(tile.sprite.rect.width % 2f, Is.EqualTo(0f), $"{name}: an even number of pixels, so the foot sits on a pixel edge");
                Assert.That(tile.sprite.pivot, Is.EqualTo(new Vector2(tile.sprite.rect.width / 2f, wall.sprite.pivot.y)), name);
            }
        }

        [Test]
        public void PlaceholderTiles_OnTheirLayers()
        {
            foreach (var (name, layer) in _placeholders.All())
            {
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(TilesFolder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.Layer, Is.EqualTo(layer), name);
            }
        }

        /// <summary>
        /// How far the wind moves each pixel of a plant is a mask that comes with its sprite, over the same canvas, since the shader
        /// reads both at one uv. The sprite is its whole texture: the shader takes the texture's edge for the sprite's.
        /// </summary>
        [Test]
        public void Plants_HaveASwayMaskOfTheirSize()
        {
            foreach (var tile in PlantTiles())
            {
                var masks = SecondaryTexturesOf(tile.sprite);
                Assert.That(masks.Select(mask => mask.name), Is.EqualTo(new[] { SwayMask }), tile.name);
                var texture = masks[0].texture;
                Assert.That(texture, Is.Not.Null, tile.name);
                Assert.That(texture.name, Is.EqualTo(tile.sprite.texture.name + "_sway"), $"{tile.name}: its own mask");
                Assert.That(new Vector2(texture.width, texture.height), Is.EqualTo(tile.sprite.rect.size), tile.name);
                Assert.That(tile.sprite.rect.size, Is.EqualTo(new Vector2(tile.sprite.texture.width, tile.sprite.texture.height)), $"{tile.name}: the sprite is its whole texture");
            }
        }

        /// <summary>
        /// A tile that blocks is low, so that shots fly over it, just when nothing of its sprite stands higher than an arrow flies: the
        /// top of the picture over the far corner of the cell. A new tile can't be forgotten, nor one redrawn taller. Tall by
        /// decision, whatever they measure: a boulder, mossy or not, which reaches a person's chest, and a hall's walls, the near ones cut low in the
        /// picture alone so that they hide nobody.
        /// </summary>
        [Test]
        public void WallTiles_LowJustWhenAnArrowFliesOver()
        {
            const float farCorner = 0.25f;
            float arrow = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath).ProjectileHeight;
            var low = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:MapTile", new[] { ArtFolder }))
            {
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid));
                if (tile.Layer != MapLayer.Walls || tile.sprite == null)
                {
                    Assert.That(tile.IsLow, Is.False, $"{tile.name} is no tile that is seen to block");
                    continue;
                }

                float height = TopOf(tile.sprite) - farCorner;
                bool isTallByDecision = tile.name.StartsWith("hall_wall_") || tile.name == "boulder_tile" || tile.name.StartsWith("mossy_boulder_");
                Assert.That(tile.IsLow, Is.EqualTo(height <= arrow && !isTallByDecision), $"{tile.name} stands {height:F3} high, an arrow flies at {arrow}");
                if (tile.IsLow)
                {
                    low.Add(tile.name);
                }
            }

            Assert.That(low, Is.SupersetOf(new[] { "fence_tile", "stump_tile", "log_tile" }).And.No.Member("boulder_tile"));
        }

        /// <summary>Whatever is no plant (a boulder, a fence, a building's strip and its lit copy, the ground and its blends) has no mask, so the wind leaves it.</summary>
        [Test]
        public void ThingsThatStandStill_HaveNoSwayMask()
        {
            var plants = PlantTiles();
            int checkedSprites = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:MapTile", new[] { ArtFolder }))
            {
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid));
                if (plants.Contains(tile))
                {
                    continue;
                }

                var frames = tile is AnimatedMapTile moving ? moving.Frames : Enumerable.Empty<Sprite>();
                foreach (var sprite in tile.Blend.Concat(frames).Append(tile.sprite).Append(tile.HoverSprite).Append(tile.Flat).Where(sprite => sprite != null))
                {
                    checkedSprites++;
                    Assert.That(SecondaryTexturesOf(sprite!), Is.Empty, $"{tile.name}: {sprite!.name}");
                }
            }

            Assert.That(checkedSprites, Is.GreaterThan(0), "precondition: there are tiles that stand still");
        }

        /// <summary>A mask holds numbers, not a picture: its bytes reach the shader as they were drawn. Every mask is a plant's.</summary>
        [Test]
        public void SwayMasks_AreImportedAsData()
        {
            var masks = Directory.GetFiles(ArtFolder, "*_sway.png", SearchOption.AllDirectories).Select(path => path.Replace('\\', '/')).ToList();
            Assert.That(masks.Select(Path.GetFileNameWithoutExtension), Is.EquivalentTo(PlantTiles().Select(tile => tile.sprite.texture.name + "_sway")));
            foreach (var path in masks)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Default), path);
                Assert.That(importer.sRGBTexture, Is.False, path);
                Assert.That(importer.alphaIsTransparency, Is.False, path);
                Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp), path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
            }
        }

        /// <summary>Yura paints mixed grass with one brush: the RandomBrush picks grass a, b or c for each cell.</summary>
        [Test]
        public void GrassMixBrush_UsesTheThreeGrassTiles()
        {
            var brush = AssetDatabase.LoadAssetAtPath<RandomBrush>(GrassMixPath);
            Assert.That(brush, Is.Not.Null, GrassMixPath);
            var grass = new[] { "grass_a_tile", "grass_b_tile", "grass_c_tile" }
                .Select(name => AssetDatabase.LoadAssetAtPath<TileBase>(TilesFolder + name + ".asset")).ToArray();

            Assert.That(brush.randomTileSetSize, Is.EqualTo(Vector3Int.one), "one cell per pick");
            Assert.That(brush.randomTileSets.Select(set => set.randomTiles.Single()), Is.EquivalentTo(grass));
            // What the brush paints with (filled from the sets when the brush loads).
            Assert.That(brush.randomTileChangeDataSets.Select(set => set.randomTileChangeData.Single().tile), Is.EquivalentTo(grass));
        }

        [Test]
        public void EveryShippedTile_IsAMapTileOnItsOwnLayer()
        {
            var paletteTiles = new List<TileBase>();
            foreach (var path in new[] { PalettePath, ZonePalettePath, VillagePalettePath, OutpostPalettePath, FieldsPalettePath, ForestPalettePath, CavePalettePath })
            {
                foreach (var tilemap in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Tilemap>())
                {
                    paletteTiles.AddRange(PaintedTiles(tilemap).Values);
                }
            }

            Assert.That(paletteTiles, Is.Not.Empty);
            foreach (var tile in paletteTiles)
            {
                Assert.That(tile, Is.InstanceOf<MapTile>(), $"palette tile {tile.name}");
            }

            foreach (var map in ShippedMaps())
            {
                foreach (var (tilemap, layer) in new[] { (map.Ground, MapLayer.Ground), (map.Walls, MapLayer.Walls), (map.Decor, MapLayer.Decor), (map.Zones, MapLayer.Zones) })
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
        public void EveryShippedMap_GroundUnderEveryPropWallAndZone()
        {
            foreach (var map in ShippedMaps())
            {
                foreach (var tilemap in new[] { map.Walls, map.Decor, map.Zones })
                {
                    foreach (var cell in PaintedTiles(tilemap).Keys)
                    {
                        Assert.That(map.Ground.HasTile(cell), Is.True, $"{map.name} {tilemap.name} {cell}: ground under it");
                    }
                }
            }
        }

        [Test]
        public void EveryShippedMap_HasZonesTilemapOnOverlay()
        {
            foreach (var map in ShippedMaps())
            {
                Assert.That(map.Zones, Is.Not.Null, map.name);
                Assert.That(map.Zones.transform.parent, Is.EqualTo(map.transform), map.name);
                Assert.That(map.Zones.transform.localPosition, Is.EqualTo(Vector3.zero), map.name);
                var zones = map.Zones.GetComponent<TilemapRenderer>();
                Assert.That(zones, Is.Not.Null, map.name);
                Assert.That(zones.sortingLayerName, Is.EqualTo("Overlay"), $"{map.name}: zones show above the units while painting");
                Assert.That(zones.enabled, Is.True, $"{map.name}: drawn in the prefab; MapView hides it in play");
            }
        }

        [Test]
        public void EveryShippedCombatLocation_EveryZonePainted()
        {
            foreach (var location in ShippedLocations())
            {
                var map = location.Map!;
                var painted = PaintedTiles(map.Zones);
                var named = new List<TileBase>();
                if (location.IsHub)
                {
                    Assert.That(location.SpawnZones, Is.Empty, "the hub has no zones");
                    foreach (var cell in painted)
                    {
                        Assert.That(cell.Value is MapTile { IsWalkSpot: true }, Is.True, $"the hub's map has no zone tiles but walk spots: {cell.Key} {cell.Value.name}");
                    }

                    continue;
                }

                Assert.That(location.SpawnZones, Is.Not.Empty, location.name);
                foreach (var zone in location.SpawnZones)
                {
                    Assert.That(zone.Tile, Is.Not.Null, location.name);
                    Assert.That(zone.Enemy, Is.Not.Null, location.name);
                    var tile = zone.Tile!;
                    Assert.That(named, Has.No.Member(tile), $"{location.name}: {tile.name} names one zone");
                    named.Add(tile);
                    int walkable = 0;
                    foreach (var cell in painted)
                    {
                        if (cell.Value == tile && IsWalkable(map, cell.Key))
                        {
                            walkable++;
                        }
                    }

                    Assert.That(walkable, Is.GreaterThanOrEqualTo(zone.Count), $"{location.name} {tile.name}: a walkable cell per enemy");
                }

                foreach (var cell in painted)
                {
                    Assert.That(named, Has.Member(cell.Value), $"{location.name} {cell.Key}: {cell.Value.name} is a zone of the location");
                }
            }
        }

        [Test]
        public void ZonePalette_HasTheZoneTiles()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(ZonePalettePath);
            Assert.That(palette, Is.Not.Null, ZonePalettePath);
            var settings = new List<Object>(AssetDatabase.LoadAllAssetsAtPath(ZonePalettePath)).Find(asset => asset is GridPalette);
            Assert.That(settings, Is.Not.Null, "the GridPalette sub-asset the Tile Palette window needs");
            var grid = palette.GetComponent<Grid>();
            Assert.That(grid, Is.Not.Null);
            Assert.That(grid.cellLayout, Is.EqualTo(GridLayout.CellLayout.Isometric));
            Assert.That(grid.cellSize, Is.EqualTo(new Vector3(1f, 0.5f, 1f)));
            var paletteTiles = new List<TileBase>();
            foreach (var tilemap in palette.GetComponentsInChildren<Tilemap>())
            {
                paletteTiles.AddRange(PaintedTiles(tilemap).Values);
            }

            // Each zone tile is its own sprite on the floor's diamond, so it covers the cell it marks.
            var floor = AssetDatabase.LoadAssetAtPath<Tile>(TilesFolder + "floor_tile.asset");
            var sprites = new List<Sprite>();
            for (int i = 1; i <= ZoneTileCount; i++)
            {
                var name = $"zone_{i:00}_tile";
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(TilesFolder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.Layer, Is.EqualTo(MapLayer.Zones), name);
                Assert.That(tile.color, Is.EqualTo(Color.white), $"{name}: the color is in the sprite");
                Assert.That(tile.colliderType, Is.EqualTo(Tile.ColliderType.None), name);
                Assert.That(tile.sprite, Is.Not.Null, name);
                Assert.That(sprites, Has.No.Member(tile.sprite), $"{name}: its own sprite");
                Assert.That(tile.sprite.rect, Is.EqualTo(floor.sprite.rect), name);
                Assert.That(tile.sprite.pixelsPerUnit, Is.EqualTo(floor.sprite.pixelsPerUnit), name);
                Assert.That(tile.sprite.pivot, Is.EqualTo(floor.sprite.pivot), name);
                Assert.That(paletteTiles, Has.Member(tile), $"{name} is on the Zones palette");
                sprites.Add(tile.sprite);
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

        /// <summary>
        /// The forest closes a map's rounded corners: a cell past the outline is blocked, but on a leaving road and beside it, where
        /// no tree may cover it, and in the village's garden, which the border leaves as it is.
        /// </summary>
        [Test]
        public void CutCorners_AreBlocked()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            int cutCells = 0;
            foreach (var location in ShippedLocations())
            {
                var map = location.Map!;
                var ground = PaintedTiles(map.Ground);
                var outline = location.Edges.OutlineOf(SizeOf(ground));
                var ways = RoadWays(location, config);
                foreach (var painted in ground.Keys)
                {
                    var cell = new int2(painted.x, painted.y);
                    if (outline.Distance(new float2(cell) + 0.5f) <= 0f)
                    {
                        continue;
                    }

                    cutCells++;
                    var decor = map.Decor.GetTile(painted);
                    bool isOpen = ways.Exists(place => Covers(cell, place, config)) || (decor != null && decor.name == GardenTile);
                    Assert.That(!IsWalkable(map, painted) || isOpen, Is.True, $"{location.name}: {cell} lies past the outline and is walkable");
                }
            }

            Assert.That(cutCells, Is.GreaterThan(0), "precondition: the shipped maps have rounded corners");
        }

        /// <summary>
        /// The road of the field and of the village leads from the entry to every cell it leaves the map by, and none of the
        /// forest's trees stands where it would cover the road's last cells or whoever enters. The outpost's leads from its gate, for
        /// its group enters in the camp, and only the trees named here stand nearer (<see cref="_outpostTrees"/>).
        /// </summary>
        [Test]
        public void RoadsThatLeave_ReachTheMapsEnd()
        {
            int checkedLocations = 0;
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            foreach (var location in ShippedLocations())
            {
                var edges = location.Edges;
                var trees = new[] { edges.TopLeft, edges.TopRight, edges.BottomRight, edges.BottomLeft }
                    .Where(edge => edge != null).SelectMany(edge => edge!.Props).Select(prop => (TileBase)prop.Tile!).ToList();
                if (trees.Count == 0)
                {
                    continue;
                }

                checkedLocations++;
                Assert.That(edges.Roads, Is.Not.Empty, $"{location.name}: a road leaves through the forest");
                var map = location.Map!;
                var ground = PaintedTiles(map.Ground);
                var size = SizeOf(ground);
                var road = new bool[size.x * size.y];
                foreach (var painted in ground)
                {
                    road[painted.Key.y * size.x + painted.Key.x] = _placeholders.IsRoad(painted.Value) && !map.Walls.HasTile(painted.Key);
                }

                var entry = (int2)math.floor(location.EntryPosition);
                bool isOutpost = location.name == "outpost";
                var start = isOutpost ? MiddleOfTheGate(map) : entry;
                Assert.That(IsWalkable(road, size, start), Is.True, $"{location.name}: the way in {start} is on the road");
                var reached = Reach(road, size, start);
                foreach (var leaving in edges.Roads)
                {
                    Assert.That(reached[leaving.Cell.y * size.x + leaving.Cell.x], Is.True, $"{location.name}: the road goes on from the entry to {leaving.Cell}");
                }

                var ways = RoadWays(location, config);
                ways.Add(entry);
                var covering = PaintedTiles(map.Walls).Where(wall => trees.Contains(wall.Value)).Select(wall => new int2(wall.Key.x, wall.Key.y))
                    .Where(cell => ways.Exists(place => Covers(cell, place, config))).ToList();
                Assert.That(covering, Is.EquivalentTo(isOutpost ? _outpostTrees.Append(_outpostEntryPine) : new int2[0]), $"{location.name}: the trees that cover the road or the entry");
                if (isOutpost)
                {
                    Assert.That(map.Walls.GetTile(new Vector3Int(_outpostEntryPine.x, _outpostEntryPine.y, 0)).name, Is.EqualTo(YoungPineTile), "the tree at the entry");
                }
            }

            Assert.That(checkedLocations, Is.GreaterThan(0), "precondition: a shipped location has a forest and its road");
        }

        [Test]
        public void Hub_OneWalkableRegion_NoZones_EntryWalkable()
        {
            var hub = HubAsset();
            var cells = new MapReader().Read(hub.Map!, hub.name, new MapTile[0], isHub: true);
            var walkable = Walkable(cells);

            Assert.That(cells.Size, Is.EqualTo(new int2(64, 64)), "the village is 64×64 cells");
            Assert.That(cells.ZoneCells, Is.Empty);
            var entry = (int2)math.floor(hub.EntryPosition);
            Assert.That(IsWalkable(walkable, cells.Size, entry), Is.True, $"the entry {hub.EntryPosition} is walkable");
            var reached = Reach(walkable, cells.Size, entry);
            for (int y = 0; y < cells.Size.y; y++)
            {
                for (int x = 0; x < cells.Size.x; x++)
                {
                    Assert.That(reached[y * cells.Size.x + x], Is.EqualTo(walkable[y * cells.Size.x + x]), $"cell ({x}, {y}) is cut off from the entry");
                }
            }
        }

        [Test]
        public void Hub_EachBuildingKindExactlyOnce_StripsHaveHoverSprites()
        {
            var walls = HubAsset().Map!.Walls;
            foreach (BuildingKind kind in System.Enum.GetValues(typeof(BuildingKind)))
            {
                if (kind == BuildingKind.None)
                {
                    continue;
                }

                var strips = new List<MapTile>();
                foreach (var painted in PaintedTiles(walls))
                {
                    var tile = (MapTile)painted.Value;
                    if (tile.Building == kind && tile.sprite != null)
                    {
                        strips.Add(tile);
                        Assert.That(tile.HoverSprite, Is.Not.Null, $"{kind} strip {tile.name} at {painted.Key} has its lit copy");
                    }
                }

                Assert.That(strips, Is.Not.Empty, $"the hub has the {kind}");
                Assert.That(strips, Is.Unique, $"the hub has one {kind}: each of its strips painted once");
            }

            foreach (var painted in PaintedTiles(walls))
            {
                var tile = (MapTile)painted.Value;
                if (tile.Building == BuildingKind.None)
                {
                    Assert.That(tile.HoverSprite, Is.Null, $"{tile.name} at {painted.Key}: a lit copy only on a building with a window");
                }
            }
        }

        [Test]
        public void Hub_AtLeast40WalkSpots_AllWalkable_LinkedIntoOneGraph()
        {
            var hub = HubAsset();
            var cells = new MapReader().Read(hub.Map!, hub.name, new MapTile[0], isHub: true);
            var walkable = Walkable(cells);
            var village = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath).Village;
            Assert.That(village, Is.Not.Null, "the shipped presentation config has its village config");
            // The most cells apart two walk spots are linked at (Plan 05 Task 17).
            float linkCells = village.LinkCells;
            var spots = new List<int2>();
            foreach (var painted in PaintedTiles(hub.Map!.Zones))
            {
                spots.Add(new int2(painted.Key.x, painted.Key.y));
            }

            Assert.That(spots.Count, Is.GreaterThanOrEqualTo(LeastWalkSpots));
            foreach (var spot in spots)
            {
                Assert.That(IsWalkable(walkable, cells.Size, spot), Is.True, $"spot {spot} is walkable");
            }

            // The links as the walkers read them (WalkSpots: within LinkCells, the straight line over walkable cells only).
            var links = new WalkSpots();
            links.Build(hub.Map!.Zones, walkable, cells.Size, linkCells);
            Assert.That(links.Count, Is.EqualTo(spots.Count), "every painted spot is read");
            var seen = new HashSet<int> { 0 };
            var open = new Stack<int>();
            open.Push(0);
            while (open.Count > 0)
            {
                int spot = open.Pop();
                for (int link = 0; link < links.LinkCount(spot); link++)
                {
                    if (seen.Add(links.LinkOf(spot, link)))
                    {
                        open.Push(links.LinkOf(spot, link));
                    }
                }
            }

            for (int i = 0; i < links.Count; i++)
            {
                Assert.That(links.LinkCount(i), Is.GreaterThan(0), $"spot {links.CellOf(i)} has a link");
                Assert.That(seen, Has.Member(i), $"spot {links.CellOf(i)} is linked to the others");
            }
        }

        /// <summary>The short tufts that sway stand on the village's plain grass too, and not where a walker stands or the camera starts.</summary>
        [Test]
        public void Hub_TuftsOnTheFlatGrass()
        {
            var hub = HubAsset();
            var (tufts, misplaced, plainCells) = _placeholders.TuftsOn(hub.Map!);
            var entry = (int2)math.floor(hub.EntryPosition);

            Assert.That((float)tufts.Count / plainCells, Is.InRange(PlaceholderTiles.LeastTuftShare, PlaceholderTiles.MostTuftShare), "tufts per cell of walkable plain grass");
            Assert.That(misplaced, Is.Empty, "tufts on other ground, beside bare ground or under a wall");
            Assert.That(tufts.Where(cell => hub.Map!.Zones.HasTile(cell)), Is.Empty, "tufts on a walk spot");
            Assert.That(tufts, Has.No.Member(new Vector3Int(entry.x, entry.y, 0)), "a tuft on the entry");
        }

        /// <summary>
        /// The village's wheat (Yura, 2026-12-23) is a full block without other decor, with a fence, whole or broken, all around it
        /// but for one gap, which a walker comes in by.
        /// </summary>
        [Test]
        public void Village_WheatInItsFence()
        {
            var map = HubAsset().Map!;
            var wheat = PaintedTiles(map.Decor).Where(cell => cell.Value.name == WheatTile).Select(cell => cell.Key).ToList();
            Assert.That(wheat, Is.Not.Empty);
            var size = new Vector2Int(wheat.Max(cell => cell.x) - wheat.Min(cell => cell.x), wheat.Max(cell => cell.y) - wheat.Min(cell => cell.y)) + Vector2Int.one;
            Assert.That(wheat, Has.Count.EqualTo(size.x * size.y), "a full block");
            Assert.That(wheat.Where(map.Walls.HasTile), Is.Empty, "nothing blocks in the wheat");

            var around = wheat.SelectMany(cell => new[] { cell + Vector3Int.right, cell + Vector3Int.left, cell + Vector3Int.up, cell + Vector3Int.down }).Except(wheat).ToList();
            var gaps = around.Where(cell => !map.Walls.HasTile(cell)).ToList();
            Assert.That(gaps, Has.Count.EqualTo(1), "one gap in the fence");
            Assert.That(around.Except(gaps).Select(cell => map.Walls.GetTile(cell).name), Has.All.StartsWith("fence_"));
        }

        /// <summary>
        /// The village's meadow stands on grass as the field's do, and the walkers come through it and through the wheat: both
        /// have a walk spot (<see cref="Hub_AtLeast40WalkSpots_AllWalkable_LinkedIntoOneGraph"/> checks the links).
        /// </summary>
        [Test]
        public void Hub_MeadowOnGrass_WalkSpotsInItAndInTheWheat()
        {
            var map = HubAsset().Map!;
            var (cells, misplaced) = _placeholders.MeadowsOn(map);
            var underSpots = PaintedTiles(map.Zones).Keys.Select(map.Decor.GetTile).Where(tile => tile != null).Select(tile => tile.name).ToList();

            Assert.That(cells, Is.Not.Empty);
            Assert.That(misplaced, Is.Empty, "meadow on other ground, beside a road, dirt or cobbles or under a wall");
            Assert.That(underSpots, Has.Member(PlaceholderTiles.HighMeadow), "a walk spot in the waist-high grass");
            Assert.That(underSpots, Has.Member(WheatTile), "a walk spot in the wheat");
        }

        /// <summary>What the two maps' meadow tests go by: a meadow beside a path, on dry grass or under a wall is found.</summary>
        [Test]
        public void MeadowBesideAPathOrOnOtherGround_IsMisplaced()
        {
            using var maps = new TestMaps();
            var map = maps.CreateEmpty();
            var grass = maps.CreateTile("grass_a_tile", MapLayer.Ground);
            for (int i = 0; i < 49; i++)
            {
                maps.Paint(map.Ground, new int2(i % 7, i / 7), grass);
            }

            var meadow = maps.CreateTile("meadow_grass_tile", MapLayer.Decor);
            foreach (var cell in new[] { new int2(1, 1), new int2(1, 5), new int2(5, 1), new int2(5, 5) })
            {
                maps.Paint(map.Decor, cell, meadow);
            }

            Assert.That(_placeholders.MeadowsOn(map).Misplaced, Is.Empty, "precondition: on plain grass");

            maps.Paint(map.Ground, new int2(2, 2), maps.CreateTile("dirt_tile", MapLayer.Ground));
            maps.Paint(map.Ground, new int2(1, 5), maps.CreateTile("grass_dry_tile", MapLayer.Ground));
            maps.PaintWall(map, new int2(5, 1));

            var (cells, misplaced) = _placeholders.MeadowsOn(map);
            Assert.That(cells, Has.Count.EqualTo(4));
            Assert.That(misplaced, Is.EquivalentTo(new[] { new Vector3Int(1, 1, 0), new Vector3Int(1, 5, 0), new Vector3Int(5, 1, 0) }));
        }

        /// <summary>What the two maps' tuft tests go by: a tuft put beside a road, at a side or only at a corner, is found.</summary>
        [Test]
        public void TuftBesideARoad_IsMisplaced([Values("road_tile", "dirt_tile", "worn_grass_tile", "cobble_tile")] string bare, [Values(0, 1)] int up)
        {
            using var maps = new TestMaps();
            var map = maps.CreateEmpty();
            var grass = maps.CreateTile("grass_a_tile", MapLayer.Ground);
            for (int i = 0; i < 25; i++)
            {
                maps.Paint(map.Ground, new int2(i % 5, i / 5), grass);
            }

            var tuft = maps.CreateTile("grass_tuft_a_tile", MapLayer.Decor);
            maps.Paint(map.Decor, new int2(1, 1), tuft);
            maps.Paint(map.Decor, new int2(4, 4), tuft);
            Assert.That(_placeholders.TuftsOn(map).Misplaced, Is.Empty, "precondition: on plain grass");

            maps.Paint(map.Ground, new int2(2, 1 + up), maps.CreateTile(bare, MapLayer.Ground));

            Assert.That(_placeholders.TuftsOn(map).Misplaced, Is.EqualTo(new[] { new Vector3Int(1, 1, 0) }));
        }

        /// <summary>Play draws the flagged tiles together (TuftMesh), which works only for a sprite that is a whole, unturned texture with a full rectangle's mesh.</summary>
        [Test]
        public void TuftTiles_Flagged_AndDrawableTogether()
        {
            var flagged = AssetDatabase.FindAssets("t:MapTile", new[] { ArtFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(tile => tile.IsTuft).ToList();

            Assert.That(flagged.Select(tile => tile.name), Is.EquivalentTo(_placeholders.Tufts));
            foreach (var tile in flagged)
            {
                Assert.That(tile.Layer, Is.EqualTo(MapLayer.Decor), tile.name);
                Assert.That(tile.transform, Is.EqualTo(Matrix4x4.identity), tile.name);
                Assert.That(tile.sprite.packed, Is.False, $"{tile.name}: in no atlas");
                Assert.That(tile.sprite.vertices, Has.Length.EqualTo(4), $"{tile.name}: a full rectangle");
                Assert.That((Vector2)tile.sprite.bounds.size, Is.EqualTo(tile.sprite.rect.size / tile.sprite.pixelsPerUnit), tile.name);
            }
        }

        /// <summary>
        /// The tall grass and the wheat: decor drawn in play from clumps, all of them cut from one texture that is in no atlas, since
        /// a strip has one material, their feet in the middle of their lowest row. Only what is sown has a soil, a ground tile that
        /// blends; under the tall grass the ground stays as painted. Each is on its palette.
        /// </summary>
        [Test]
        public void MeadowTiles_ClumpsFromOneTexture_OnlyTheSownOnASoil()
        {
            var expected = new[]
            {
                (TilesFolder + "meadow_grass_tile", PalettePath, "", 22, false),
                (TilesFolder + "meadow_grass_high_tile", PalettePath, "", 38, false),
                (VillageTilesFolder + WheatTile, VillagePalettePath, VillageTilesFolder + "wheat_soil_tile", 31, true),
            };
            var tiles = new List<MapTile>();
            foreach (var (path, palette, soil, height, isSown) in expected)
            {
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(path + ".asset");
                Assert.That(tile, Is.Not.Null, path);
                tiles.Add(tile);
                Assert.That(tile.Layer, Is.EqualTo(MapLayer.Decor), path);
                Assert.That(tile.colliderType, Is.EqualTo(Tile.ColliderType.None), path);
                Assert.That(tile.sprite, Is.Not.Null, $"{path}: what painting shows");
                Assert.That(tile.IsSown, Is.EqualTo(isSown), path);
                Assert.That(tile.Soil != null, Is.EqualTo(isSown), $"{path}: only what is sown has a soil");
                if (isSown)
                {
                    Assert.That(tile.Soil, Is.SameAs(AssetDatabase.LoadAssetAtPath<MapTile>(soil + ".asset")), path);
                    Assert.That(tile.Soil!.Blend, Has.Length.EqualTo(16), path);
                }

                Assert.That(tile.Clumps, Has.Length.EqualTo(8).And.Unique, path);
                Assert.That(tile.Clumps.Select(clump => clump.rect.size), Has.All.EqualTo(new Vector2(24f, height)), path);
                var painted = AssetDatabase.LoadAssetAtPath<GameObject>(palette).GetComponentsInChildren<Tilemap>().SelectMany(tilemap => PaintedTiles(tilemap).Values);
                Assert.That(painted, Has.Member(tile), $"{path} is on its palette");
            }

            var clumps = tiles.SelectMany(tile => tile.Clumps).ToList();
            Assert.That(clumps, Is.Unique);
            float besideHigh = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath).GrassBesideHigh;
            var sheet = clumps.Select(clump => clump.texture).Distinct().Single();
            foreach (var clump in clumps)
            {
                Assert.That(clump.packed, Is.False, clump.name);
                Assert.That(clump.rect.height * besideHigh, Is.LessThan(128f), $"{clump.name}: Plant.shader packs heights in seven bits (GrassVertex)");
                Assert.That(clump.pivot, Is.EqualTo(new Vector2(12f, 0f)), clump.name);
                Assert.That(clump.pixelsPerUnit, Is.EqualTo(64f), clump.name);
                Assert.That(clumps.Count(other => other.rect.Overlaps(clump.rect)), Is.EqualTo(1), $"{clump.name}: a place of its own");
            }

            Assert.That(tiles.Where(tile => !tile.IsSown).Select(tile => tile.name), Is.EquivalentTo(_placeholders.Meadow));
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sheet));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            Assert.That(importer.mipmapEnabled, Is.False);
            var others = AssetDatabase.FindAssets("t:MapTile", new[] { ArtFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(tile => tile.Clumps.Length > 0 || tile.Soil != null || tile.IsSown);
            Assert.That(others, Is.EquivalentTo(tiles), "no other tile is a meadow");
        }

        /// <summary>
        /// Every tile of water says how it looks and what lies under it, and the tiles of one look have each depth once: a water is
        /// drawn whole only when its deep, its fords and what bridges cover share a look.
        /// </summary>
        [Test]
        public void WaterTiles_ALookWithEveryDepth_OnGroundThatDoesNotBlend()
        {
            var waters = AssetDatabase.FindAssets("t:MapTile", new[] { "Assets/_Pit" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(tile => tile.Water != WaterDepth.None || tile.WaterLook != null)
                .ToList();

            Assert.That(waters.Select(tile => tile.name), Is.EquivalentTo(_placeholders.Water));
            foreach (var tile in waters)
            {
                Assert.That(tile.Layer, Is.EqualTo(MapLayer.Ground), tile.name);
                Assert.That(tile.WaterLook != null, Is.True, $"{tile.name}: a look");
                Assert.That(tile.Blend, Is.Empty, $"{tile.name}: a water never blends");
                Assert.That(tile.Under != null, Is.True, $"{tile.name}: what lies under it");
                Assert.That(tile.Under!.Layer, Is.EqualTo(MapLayer.Ground), tile.name);
                Assert.That(tile.Under.Blend, Is.Empty, $"{tile.name}: Under does not blend");
                Assert.That(tile.Under.Water, Is.EqualTo(WaterDepth.None), $"{tile.name}: Under is dry");
            }

            foreach (var look in waters.GroupBy(tile => tile.WaterLook))
            {
                Assert.That(look.Select(tile => tile.Water), Is.EquivalentTo(new[] { WaterDepth.Deep, WaterDepth.Shallow, WaterDepth.Covered }), look.Key!.name);
                var tones = look.Key.Tones;
                Assert.That(tones, Has.Length.EqualTo(WaterLook.ToneCount), look.Key.name);
                Assert.That(tones.Select(tone => tone.grayscale), Is.Ordered, $"{look.Key.name}: the darkest first");
            }
        }

        /// <summary>
        /// What lies flat in play is decor whose Flat is what painting shows too, but for the cells beside the bridge, whose sprite is
        /// the rail that stands there. Each piece is a cell's own; the floor of the outpost's ruins is one picture over many, and the cave's
        /// rock lies flat as what lies on its floor does, so that it covers nobody.
        /// </summary>
        [Test]
        public void FlatTiles_ShownAsPainted_ButTheRails()
        {
            var flats = AssetDatabase.FindAssets("t:MapTile", new[] { ArtFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(tile => tile.Flat != null)
                .ToList();

            Assert.That(flats.Select(tile => tile.name), Is.EquivalentTo(_placeholders.Lilies.Concat(_placeholders.Bridge).Concat(_placeholders.Jetty)
                .Concat(FlatInTheCave())
                .Concat(new[] { "ruins_floor_tile", "rat_bones_tile", "bones_tile", "cobweb_a_tile", "cobweb_b_tile", "light_spot_a_tile", "light_spot_b_tile", "light_spot_c_tile", "light_spot_d_tile" })));
            Assert.That(flats.Select(tile => tile.Flat), Is.Unique);
            foreach (var tile in flats)
            {
                Assert.That(tile.Layer, Is.EqualTo(MapLayer.Decor), tile.name);
                Assert.That(tile.colliderType, Is.EqualTo(Tile.ColliderType.None), tile.name);
                Assert.That(tile.transform, Is.EqualTo(Matrix4x4.identity), tile.name);
                Assert.That(tile.Flat!.pixelsPerUnit, Is.EqualTo(64f), tile.name);
                Assert.That(tile.Flat.texture.filterMode, Is.EqualTo(FilterMode.Point), tile.name);
                Assert.That(tile.sprite, Is.Not.Null, $"{tile.name}: what painting shows");
            }

            var rails = flats.Where(tile => tile.sprite != tile.Flat).ToList();
            Assert.That(rails.Select(tile => tile.sprite.name), Has.All.StartsWith("bridge_rail_"));
            Assert.That(rails, Has.Count.EqualTo(8), "four on each side of the bridge");
            var village = AssetDatabase.LoadAssetAtPath<GameObject>(VillagePalettePath).GetComponentsInChildren<Tilemap>().SelectMany(tilemap => PaintedTiles(tilemap).Values);
            Assert.That(village.Select(tile => tile.name), Is.SupersetOf(_placeholders.Jetty), "the jetty is on the village's palette");
        }

        /// <summary>
        /// A tile that moves plays its frames where it is painted: the first is the one painting shows, and all have one size and one pivot,
        /// so that the thing keeps its place. The campfire alone does.
        /// </summary>
        [Test]
        public void TilesWithFrames_TheirOwnSpriteFirst_OneSizeAndPivot()
        {
            var moving = AssetDatabase.FindAssets("t:AnimatedMapTile", new[] { ArtFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<AnimatedMapTile>(AssetDatabase.GUIDToAssetPath(guid))).ToList();

            Assert.That(moving.Select(tile => tile.name), Is.EquivalentTo(new[] { CampfireTile }));
            foreach (var tile in moving)
            {
                Assert.That(tile.FrameRate, Is.Positive, tile.name);
                Assert.That(tile.Frames, Has.Length.GreaterThan(1).And.Unique.And.No.Null, tile.name);
                Assert.That(tile.Frames[0], Is.SameAs(tile.sprite), tile.name);
                Assert.That(tile.Frames.Select(frame => (frame.rect.size, frame.pivot, frame.pixelsPerUnit)).Distinct().Count(), Is.EqualTo(1), $"{tile.name}: one size and pivot");
            }
        }

        /// <summary>An override of the animation callback is called for every tile of its type when a map is made.</summary>
        [Test]
        public void OnlyTilesThatMove_AskedForTheirAnimation()
        {
            var asked = AssetDatabase.FindAssets("t:MapTile", new[] { ArtFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(tile => tile.GetType().GetMethod(nameof(TileBase.GetTileAnimationData))!.DeclaringType != typeof(TileBase)).ToList();

            Assert.That(asked.Select(tile => tile.name), Is.EquivalentTo(new[] { CampfireTile }));
        }

        /// <summary>
        /// A map's prefab keeps what its moving tiles play as they were when it was last refreshed, so after a change of a tile's
        /// frames or rate every map painted with it is refreshed and saved. The fires burn in the duke's camp and in the looters'.
        /// </summary>
        [Test]
        public void MovingTiles_StoredAsTheyPlayNow()
        {
            var moving = new List<string>();
            foreach (var location in ShippedLocations())
            {
                foreach (var tilemap in location.Map!.GetComponentsInChildren<Tilemap>(true))
                {
                    string where = $"{location.name}, {tilemap.name}";
                    var stored = StoredAnimations(tilemap);
                    var now = new Dictionary<Vector3Int, TileAnimationData>();
                    foreach (var (cell, tile) in PaintedTiles(tilemap))
                    {
                        var data = default(TileAnimationData);
                        if (tile is MapTile && tile.GetTileAnimationData(cell, null!, ref data))
                        {
                            now.Add(cell, data);
                            moving.Add($"{location.name} {tile.name}");
                        }
                    }

                    Assert.That(stored.Keys, Is.EquivalentTo(now.Keys), where);
                    foreach (var (cell, data) in now)
                    {
                        Assert.That(stored[cell].animatedSprites, Is.EqualTo(data.animatedSprites), $"{where} {cell}");
                        Assert.That(stored[cell].animationSpeed, Is.EqualTo(data.animationSpeed), $"{where} {cell}");
                        Assert.That(stored[cell].animationStartTime, Is.EqualTo(data.animationStartTime).Within(1e-5f), $"{where} {cell}");
                        Assert.That(stored[cell].flags, Is.EqualTo(data.flags), $"{where} {cell}");
                    }
                }
            }

            Assert.That(moving.Distinct(), Is.SupersetOf(new[] { $"outpost {CampfireTile}", $"old_forest {CampfireTile}" }));
        }

        /// <summary>A prop that covers a unit fades by its color (PropFade): a fire burns on behind it.</summary>
        [Test]
        public void Campfire_Faded_BurnsOn()
        {
            var faded = new Color(1f, 1f, 1f, 0.4f);
            var drawn = Object.Instantiate(ShippedLocations().Find(location => location.name == "outpost").Map!);
            try
            {
                var fire = PaintedTiles(drawn.Walls).First(wall => wall.Value.name == CampfireTile).Key;
                Assert.That(drawn.Walls.GetAnimationFrameCount(fire), Is.EqualTo(CampfireFrames), "precondition");

                drawn.Walls.RemoveTileFlags(fire, TileFlags.LockColor);
                drawn.Walls.SetColor(fire, faded);

                Assert.That(drawn.Walls.GetColor(fire), Is.EqualTo(faded));
                Assert.That(drawn.Walls.GetAnimationFrameCount(fire), Is.EqualTo(CampfireFrames));
            }
            finally
            {
                Object.DestroyImmediate(drawn.gameObject);
            }
        }

        /// <summary>A meadow frays onto every grass and onto nothing bare, so every ground says which it is.</summary>
        [Test]
        public void GroundTiles_BareButTheGrasses()
        {
            const string advice = "a new ground: set IsBare if nothing grows on it, then list it here";
            var bare = new[] { "floor_tile", "floor_dark_tile", "floor_light_tile", "road_tile", "dirt_tile", "cobble_tile", "wheat_soil_tile", "forest_path_tile" }.Concat(_placeholders.Water)
                .Concat(NamesIn(JObject.Parse(File.ReadAllText(CaveManifestPath))["ground"]!));
            var grasses = new[]
            {
                "grass_a_tile", "grass_b_tile", "grass_c_tile", "grass_leaves_tile", "grass_twigs_tile", "grass_clover_tile", "worn_grass_tile", "grass_dark_tile", "grass_dry_tile",
                "forest_floor_a_tile", "forest_floor_b_tile", "forest_floor_c_tile", "forest_floor_d_tile", "forest_floor_e_tile", "moss_tile", "forest_clearing_tile",
            };
            var grounds = AssetDatabase.FindAssets("t:MapTile", new[] { ArtFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapTile>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(tile => tile.Layer == MapLayer.Ground)
                .ToList();

            Assert.That(grounds.Where(tile => tile.IsBare).Select(tile => tile.name), Is.EquivalentTo(bare), advice);
            Assert.That(grounds.Where(tile => !tile.IsBare).Select(tile => tile.name), Is.EquivalentTo(grasses), advice);
        }

        /// <summary>
        /// Each building of the Village palette, laid out whole (a group of touching Walls cells): a strip on every cell of
        /// its two front edges (from its lowest cell along x and along y), a sprite-less block on every other cell of its
        /// footprint, the strips cut from one sheet; a building with a window has its kind on every strip and block and each
        /// strip a lit copy from the same sheet with the same size and pivot; a plain one has neither.
        /// </summary>
        [Test]
        public void Building_StripsOnFrontEdges_BlocksFillFootprint_OneTexture_HoverSpritesSameRectAndPivot()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(VillagePalettePath);
            Assert.That(palette, Is.Not.Null, VillagePalettePath);
            Assert.That(new List<Object>(AssetDatabase.LoadAllAssetsAtPath(VillagePalettePath)).Find(asset => asset is GridPalette), Is.Not.Null, "the GridPalette sub-asset");
            var grid = palette.GetComponent<Grid>();
            Assert.That(grid.cellLayout, Is.EqualTo(GridLayout.CellLayout.Isometric));
            Assert.That(grid.cellSize, Is.EqualTo(new Vector3(1f, 0.5f, 1f)));
            var painted = new Dictionary<Vector3Int, MapTile>();
            foreach (var tilemap in palette.GetComponentsInChildren<Tilemap>())
            {
                foreach (var cell in PaintedTiles(tilemap))
                {
                    if (cell.Value is MapTile { Layer: MapLayer.Walls } tile)
                    {
                        painted[cell.Key] = tile;
                    }
                }
            }

            int buildings = 0;
            var placed = new HashSet<Vector3Int>();
            foreach (var start in painted.Keys)
            {
                if (placed.Contains(start))
                {
                    continue;
                }

                var group = Touching(painted, start);
                placed.UnionWith(group);
                if (group.Count < 2)
                {
                    // An object, one cell.
                    continue;
                }

                buildings++;
                AssertBuilding(painted, group);
            }

            Assert.That(buildings, Is.EqualTo(13), "the five with a window, four houses, the barn, two sheds and the mill");
        }

        /// <summary>Ground that neither a wall nor deep water blocks.</summary>
        private bool IsWalkable(LocationMap map, Vector3Int cell)
        {
            return map.Ground.GetTile(cell) is MapTile { Water: not WaterDepth.Deep } && !map.Walls.HasTile(cell);
        }

        private void AssertBuilding(Dictionary<Vector3Int, MapTile> painted, List<Vector3Int> group)
        {
            var min = group[0];
            var max = group[0];
            foreach (var cell in group)
            {
                min = Vector3Int.Min(min, cell);
                max = Vector3Int.Max(max, cell);
            }

            var size = max - min + Vector3Int.one;
            var name = painted[min].name;
            Assert.That(group.Count, Is.EqualTo(size.x * size.y), $"{name}: its footprint is filled");
            var kind = painted[min].Building;
            Texture2D? sheet = null;
            int strips = 0;
            foreach (var cell in group)
            {
                var tile = painted[cell];
                var where = $"{name} footprint cell {cell - min}: {tile.name}";
                bool isFrontEdge = cell.x == min.x || cell.y == min.y;
                Assert.That(tile.Building, Is.EqualTo(kind), $"{where}: one kind on every strip and block");
                if (!isFrontEdge)
                {
                    Assert.That(tile.sprite, Is.Null, $"{where}: a block, no sprite");
                    continue;
                }

                strips++;
                Assert.That(tile.sprite, Is.Not.Null, $"{where}: a strip");
                Assert.That(tile.sprite.pixelsPerUnit, Is.EqualTo(64f), where);
                if (sheet == null)
                {
                    sheet = tile.sprite.texture;
                }

                Assert.That(tile.sprite.texture, Is.SameAs(sheet), $"{where}: one sheet per building");
                if (kind == BuildingKind.None)
                {
                    Assert.That(tile.HoverSprite, Is.Null, where);
                    continue;
                }

                var lit = tile.HoverSprite;
                Assert.That(lit, Is.Not.Null, $"{where}: a lit copy");
                Assert.That(lit!.texture, Is.SameAs(sheet), $"{where}: the lit copy on the same sheet");
                Assert.That(lit, Is.Not.SameAs(tile.sprite), where);
                Assert.That(lit.rect.size, Is.EqualTo(tile.sprite.rect.size), $"{where}: the lit copy's size");
                Assert.That(lit.pivot, Is.EqualTo(tile.sprite.pivot), $"{where}: the lit copy's pivot");
                Assert.That(lit.pixelsPerUnit, Is.EqualTo(tile.sprite.pixelsPerUnit), where);
            }

            Assert.That(strips, Is.EqualTo(size.x + size.y - 1), $"{name}: W + H - 1 strips");
        }

        /// <summary>The Walls cells touching <paramref name="start"/> through their sides, it included.</summary>
        private List<Vector3Int> Touching(Dictionary<Vector3Int, MapTile> painted, Vector3Int start)
        {
            var group = new List<Vector3Int> { start };
            var seen = new HashSet<Vector3Int> { start };
            for (int i = 0; i < group.Count; i++)
            {
                foreach (var step in new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down })
                {
                    var next = group[i] + step;
                    if (painted.ContainsKey(next) && seen.Add(next))
                    {
                        group.Add(next);
                    }
                }
            }

            return group;
        }

        /// <summary>
        /// The cells of the location's leaving roads: the last ones on the map, as many as the config keeps clear, and the first past
        /// it, as many as can cover a cell of the map.
        /// </summary>
        private List<int2> RoadWays(LocationAsset location, PresentationConfig config)
        {
            var ways = new List<int2>();
            foreach (var road in location.Edges.Roads)
            {
                for (int along = 1 - config.RoadGapOnMap; along <= 1; along++)
                {
                    ways.Add(road.Cell + along * road.Step);
                }
            }

            return ways;
        }

        /// <summary>The cell between the outpost's two gate pieces.</summary>
        private int2 MiddleOfTheGate(LocationMap map)
        {
            var pieces = PaintedTiles(map.Walls).Where(wall => wall.Value.name is "gate_tile" or "gate_post_tile").Select(wall => new int2(wall.Key.x, wall.Key.y)).ToList();
            Assert.That(pieces, Has.Count.EqualTo(2), "precondition: one gate");
            return (pieces[0] + pieces[1]) / 2;
        }

        /// <summary>Whether a tall prop on <paramref name="prop"/> would cover <paramref name="place"/>: straight down the screen from it.</summary>
        private bool Covers(int2 prop, int2 place, PresentationConfig config)
        {
            var offset = prop - place;
            int up = offset.x + offset.y;
            return math.abs(offset.x - offset.y) <= config.RoadGapAside && up <= 1 && up >= -2 * config.RoadGapDepth;
        }

        /// <summary>One past the last painted cell along each axis, as the bake reads a map's size.</summary>
        private int2 SizeOf(Dictionary<Vector3Int, TileBase> ground)
        {
            return new int2(ground.Keys.Max(cell => cell.x), ground.Keys.Max(cell => cell.y)) + 1;
        }

        /// <summary>The tiles of everything that grows: the field's plants, the village's two beds and the old forest's trees and undergrowth.</summary>
        private List<MapTile> PlantTiles()
        {
            var paths = _placeholders.Plants.Select(name => TilesFolder + name)
                .Concat(new[] { VillageTilesFolder + FlowerBedTile, VillageTilesFolder + GardenTile })
                .Concat(ForestPlants().Select(name => $"{ForestTilesFolder}{name}_tile"));
            var tiles = new List<MapTile>();
            foreach (var path in paths)
            {
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(path + ".asset");
                Assert.That(tile, Is.Not.Null, path);
                tiles.Add(tile);
            }

            return tiles;
        }

        /// <summary>The cave's tiles that lie flat: its rock, a piece a cell, and the objects its manifest says so of.</summary>
        private IEnumerable<string> FlatInTheCave()
        {
            var manifest = JObject.Parse(File.ReadAllText(CaveManifestPath));
            var flat = ((JObject)manifest["objects"]!).Properties().Where(entry => (string?)entry.Value["layer"] == "Flat").Select(entry => entry.Name + "_tile");
            return manifest["walls"]!["pieces"]!.Select(piece => (string)piece["name"]! + "_tile").Concat(flat);
        }

        private IEnumerable<string> NamesIn(JToken group) => ((JObject)group).Properties().Select(entry => entry.Name + "_tile");

        /// <summary>The names of the forest's objects that grow.</summary>
        private IEnumerable<string> ForestPlants()
        {
            var objects = (JObject)JObject.Parse(File.ReadAllText(ForestFolder + "forest.manifest.json"))["objects"]!;
            return objects.Properties().Select(entry => entry.Name).Where(name => !_stillInTheForest.Any(name.StartsWith));
        }

        /// <summary>
        /// How far the topmost pixel of the sprite's picture is above its pivot, the middle of its cell, in units: for a building's strip that
        /// of the whole building. Read from the PNG: the imported textures are not readable.
        /// </summary>
        private float TopOf(Sprite sprite)
        {
            var picture = new Texture2D(2, 2);
            try
            {
                Assert.That(picture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), Is.True, sprite.name);
                // The sprite's own part: a sheet may have others above it.
                var rect = sprite.rect;
                var pixels = picture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                int top = System.Array.FindLastIndex(pixels, pixel => pixel.a > 0f) / (int)rect.width + 1;
                return (top - sprite.pivot.y) / sprite.pixelsPerUnit;
            }
            finally
            {
                Object.DestroyImmediate(picture);
            }
        }

        private SecondarySpriteTexture[] SecondaryTexturesOf(Sprite sprite)
        {
            var textures = new SecondarySpriteTexture[sprite.GetSecondaryTextureCount()];
            sprite.GetSecondaryTextures(textures);
            return textures;
        }

        private LocationAsset HubAsset()
        {
            var hub = ShippedLocations().Find(location => location.IsHub);
            Assert.That(hub, Is.Not.Null, "the shipped hub");
            return hub!;
        }

        /// <summary>Each cell of the read map, row by row: walkable or not.</summary>
        private bool[] Walkable(MapCells cells)
        {
            var walkable = new bool[cells.Size.x * cells.Size.y];
            System.Array.Fill(walkable, true);
            foreach (var cell in cells.BlockedCells)
            {
                walkable[cell.y * cells.Size.x + cell.x] = false;
            }

            return walkable;
        }

        private bool IsWalkable(bool[] walkable, int2 size, int2 cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < size.x && cell.y < size.y && walkable[cell.y * size.x + cell.x];
        }

        /// <summary>The walkable cells reached from <paramref name="start"/> through their sides.</summary>
        private bool[] Reach(bool[] walkable, int2 size, int2 start)
        {
            var reached = new bool[walkable.Length];
            var open = new Stack<int2>();
            open.Push(start);
            reached[start.y * size.x + start.x] = true;
            while (open.Count > 0)
            {
                var cell = open.Pop();
                foreach (var step in new[] { new int2(1, 0), new int2(-1, 0), new int2(0, 1), new int2(0, -1) })
                {
                    var next = cell + step;
                    if (IsWalkable(walkable, size, next) && !reached[next.y * size.x + next.x])
                    {
                        reached[next.y * size.x + next.x] = true;
                        open.Push(next);
                    }
                }
            }

            return reached;
        }

        /// <summary>What a tilemap of a prefab keeps of its moving tiles, by cell.</summary>
        private Dictionary<Vector3Int, TileAnimationData> StoredAnimations(Tilemap tilemap)
        {
            using var serialized = new SerializedObject(tilemap);
            var tiles = serialized.FindProperty("m_AnimatedTiles");
            Assert.That(tiles, Is.Not.Null, "the tilemap keeps its moving tiles under this name");
            var stored = new Dictionary<Vector3Int, TileAnimationData>();
            for (int i = 0; i < tiles.arraySize; i++)
            {
                var entry = tiles.GetArrayElementAtIndex(i);
                var cell = entry.FindPropertyRelative("first");
                var tile = entry.FindPropertyRelative("second");
                var sprites = tile.FindPropertyRelative("m_AnimatedSprites");
                var data = new TileAnimationData
                {
                    animatedSprites = Enumerable.Range(0, sprites.arraySize).Select(frame => (Sprite)sprites.GetArrayElementAtIndex(frame).objectReferenceValue).ToArray(),
                    animationSpeed = tile.FindPropertyRelative("m_AnimationSpeed").floatValue,
                    animationStartTime = tile.FindPropertyRelative("m_AnimationTimeOffset").floatValue,
                    flags = (TileAnimationFlags)tile.FindPropertyRelative("m_Flags").intValue,
                };
                stored.Add(new Vector3Int(cell.FindPropertyRelative("x").intValue, cell.FindPropertyRelative("y").intValue, cell.FindPropertyRelative("z").intValue), data);
            }

            return stored;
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
            return ShippedLocations().ConvertAll(location => location.Map!);
        }

        /// <summary>Every location in the shipped catalog, each with its map prefab set.</summary>
        private List<LocationAsset> ShippedLocations()
        {
            var locations = new List<LocationAsset>();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is LocationAsset location)
                {
                    Assert.That(location.Map, Is.Not.Null, location.name);
                    locations.Add(location);
                }
            }

            Assert.That(locations, Is.Not.Empty);
            return locations;
        }
    }
}
