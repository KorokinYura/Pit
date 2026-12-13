using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation;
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
        // The most cells apart two walk spots are linked at (VillageConfig.LinkCells, Task 17; the layout's link_cells).
        private const float WalkSpotLinkCells = 8f;
        private const int LeastWalkSpots = 40;
        // A link's line between two spots' centers is checked at every quarter cell.
        private const float LinkSampleCells = 0.25f;
        private const int ZoneTileCount = 16;
        private const string TilesFolder = PlaceholderTiles.Folder;
        private const string GrassMixPath = "Assets/_Pit/Art/Palettes/GrassMix.asset";
        private const string RendererPath = "Assets/Settings/Renderer2D.asset";
        private const string PresentationConfigPath = ShippedPresentation.ConfigPath;

        /// <summary>The order the scene's wall tilemap sorted its tiles in before the maps became prefabs.</summary>
        private const TilemapRenderer.SortOrder WallSortOrder = TilemapRenderer.SortOrder.BottomLeft;

        private readonly PlaceholderTiles _placeholders = new PlaceholderTiles();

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
            foreach (var (name, _) in _placeholders.All())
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

            // The floor's shades, the grass shades, the road, dirt and worn grass: each its own sprite on the floor's diamond. The color
            // is in the sprite, not a tile color: looks are content.
            foreach (var name in _placeholders.Ground)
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
                    Assert.That(tile.Under, Is.Null, $"{tile.name}: Under only with a blend");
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

        /// <summary>Road and dirt blend into the grass, dark grass around the groves and dry grass in the meadows too.</summary>
        [Test]
        public void BlendingGroundTiles_HaveTheirBlends()
        {
            var blending = new[]
            {
                ("road_tile", "road", "grass_a_tile", 30), ("dirt_tile", "dirt", "grass_b_tile", 20),
                ("grass_dark_tile", "grass_dark", "grass_a_tile", 10), ("grass_dry_tile", "grass_dry", "grass_c_tile", 0),
            };
            foreach (var (name, art, under, order) in blending)
            {
                var tile = AssetDatabase.LoadAssetAtPath<MapTile>(TilesFolder + name + ".asset");
                Assert.That(tile, Is.Not.Null, name);
                Assert.That(tile.sprite.name, Is.EqualTo(art), $"{name}: the full tile is what painting shows");
                Assert.That(tile.Blend.Length, Is.EqualTo(16), name);
                for (int mask = 0; mask < 16; mask++)
                {
                    Assert.That(tile.Blend[mask].name, Is.EqualTo($"{art}_blend_{mask:00}"), $"{name} blend {mask}");
                }

                Assert.That(tile.Under, Is.SameAs(AssetDatabase.LoadAssetAtPath<MapTile>(TilesFolder + under + ".asset")), name);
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
            foreach (var path in new[] { PalettePath, ZonePalettePath, VillagePalettePath })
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
                        if (cell.Value == tile && map.Ground.HasTile(cell.Key) && !map.Walls.HasTile(cell.Key))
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

            var linked = new List<int>[spots.Count];
            for (int i = 0; i < spots.Count; i++)
            {
                linked[i] = new List<int>();
            }

            for (int i = 0; i < spots.Count; i++)
            {
                for (int j = i + 1; j < spots.Count; j++)
                {
                    if (math.distance(spots[i], spots[j]) <= WalkSpotLinkCells && IsClear(walkable, cells.Size, spots[i], spots[j]))
                    {
                        linked[i].Add(j);
                        linked[j].Add(i);
                    }
                }
            }

            var seen = new HashSet<int> { 0 };
            var open = new Stack<int>();
            open.Push(0);
            while (open.Count > 0)
            {
                foreach (int next in linked[open.Pop()])
                {
                    if (seen.Add(next))
                    {
                        open.Push(next);
                    }
                }
            }

            for (int i = 0; i < spots.Count; i++)
            {
                Assert.That(linked[i], Is.Not.Empty, $"spot {spots[i]} has a link");
                Assert.That(seen, Has.Member(i), $"spot {spots[i]} is linked to the others");
            }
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
                sheet ??= tile.sprite.texture;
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

        /// <summary>The straight line between two cells' centers crosses only walkable cells, sampled every quarter cell.</summary>
        private bool IsClear(bool[] walkable, int2 size, int2 from, int2 to)
        {
            var a = new float2(from) + 0.5f;
            var b = new float2(to) + 0.5f;
            int steps = (int)math.ceil(math.distance(a, b) / LinkSampleCells);
            for (int step = 0; step <= steps; step++)
            {
                var point = math.lerp(a, b, steps == 0 ? 0f : (float)step / steps);
                if (!IsWalkable(walkable, size, (int2)math.floor(point)))
                {
                    return false;
                }
            }

            return true;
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
