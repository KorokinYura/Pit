using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Support
{
    /// <summary>The placeholder map tiles (`Art/Placeholders/Tiles/`, on the Placeholders palette), each with its layer.</summary>
    public sealed class PlaceholderTiles
    {
        public const string Folder = "Assets/_Pit/Art/Placeholders/Tiles/";
        /// <summary>The waist-high one of <see cref="Meadow"/>.</summary>
        public const string HighMeadow = "meadow_grass_high_tile";
        public const string Road = "road_tile";
        /// <summary>The old forest's road.</summary>
        public const string ForestPath = "forest_path_tile";
        // The short tufts of grass (Living world Task 4) cover this share of a map's walkable plain grass.
        public const float LeastTuftShare = 0.12f;
        public const float MostTuftShare = 0.2f;

        /// <summary>Floor tiles: each its own sprite on the floor's diamond.</summary>
        public IReadOnlyList<string> Ground { get; } = new[]
        {
            "floor_tile", "floor_dark_tile", "floor_light_tile", "grass_a_tile", "grass_b_tile", "grass_c_tile", "road_tile",
            "dirt_tile", "worn_grass_tile", "grass_dark_tile", "grass_dry_tile", "grass_leaves_tile", "grass_twigs_tile",
            "grass_clover_tile",
        };

        /// <summary>Blockers, standing on their cell like the wall (at least one cell wide, may be wider).</summary>
        public IReadOnlyList<string> Walls { get; } = new[]
        {
            "wall_tile", "tree_tile", "fence_tile", "fence_y_tile", "pine_tile", "birch_tile", "dead_tree_tile", "boulder_tile",
            "log_tile", "stump_tile", "fence_broken_tile", "fence_y_broken_tile", "fence_post_tile", "young_tree_tile",
            "young_birch_tile", "young_pine_tile",
        };

        /// <summary>Decor that never blocks, standing on its cell like the wall.</summary>
        public IReadOnlyList<string> Decor { get; } = new[]
        {
            "bush_tile", "stone_tile", "pebbles_tile", "flowers_red_tile", "flowers_yellow_tile", "tall_grass_tile", "mushrooms_tile",
            "fern_tile", "branch_tile", "grass_tuft_a_tile", "grass_tuft_b_tile", "grass_tuft_c_tile",
            "reeds_a_tile", "reeds_b_tile", "reeds_c_tile", "rat_bones_tile",
        };

        /// <summary>The plain grass: the only ground the short tufts stand on.</summary>
        public IReadOnlyList<string> PlainGrass { get; } = new[] { "grass_a_tile", "grass_b_tile", "grass_c_tile" };

        /// <summary>The ground a meadow grows on: plain grass, also with leaves, twigs or clover on it, and dark grass.</summary>
        public IReadOnlyList<string> MeadowGround { get; } = new[]
        {
            "grass_a_tile", "grass_b_tile", "grass_c_tile", "grass_leaves_tile", "grass_twigs_tile", "grass_clover_tile", "grass_dark_tile",
        };

        /// <summary>What no meadow grows beside: its uneven edge would end there in a line.</summary>
        public IReadOnlyList<string> Paths { get; } = new[] { "road_tile", "dirt_tile", "cobble_tile" };

        /// <summary>The waters, a look's deep, shallow and covered tiles each: grounds too, but not every one belongs on the field.</summary>
        public IReadOnlyList<string> Water { get; } = new[]
        {
            "water_marsh_deep_tile", "water_marsh_shallow_tile", "water_marsh_covered_tile",
            "water_lake_deep_tile", "water_lake_shallow_tile", "water_lake_covered_tile",
        };

        /// <summary>What grows along the shores of deep water, in it and on the land beside it.</summary>
        public IReadOnlyList<string> Reeds { get; } = new[] { "reeds_a_tile", "reeds_b_tile", "reeds_c_tile" };

        /// <summary>Lily pads, lying flat on a pond.</summary>
        public IReadOnlyList<string> Lilies { get; } = new[] { "lily_pads_a_tile", "lily_pads_b_tile", "lily_pads_c_tile", "lily_pads_d_tile" };

        /// <summary>The bridge's pieces, one a cell: the deck, and on the cells beside it a sliver of the deck with a rail.</summary>
        public IReadOnlyList<string> Bridge { get; } = Enumerable.Range(0, 22).Select(piece => $"bridge_{piece:00}_tile").ToArray();

        /// <summary>The jetty's pieces, one a cell; the village's alone.</summary>
        public IReadOnlyList<string> Jetty { get; } = Enumerable.Range(0, 4).Select(piece => $"jetty_{piece:00}_tile").ToArray();

        /// <summary>The bare ground: a short tuft stands neither on it nor on a cell beside it, where its blend may reach.</summary>
        public IReadOnlyList<string> BareGround { get; } = new[] { "road_tile", "dirt_tile", "worn_grass_tile", "cobble_tile" };

        /// <summary>The decor that keeps the plain grass from looking flat: short tufts that sway in the wind.</summary>
        public IReadOnlyList<string> Tufts { get; } = new[] { "grass_tuft_a_tile", "grass_tuft_b_tile", "grass_tuft_c_tile" };

        /// <summary>The meadows' grass, knee-high and waist-high: decor drawn in play as clumps all over its cell.</summary>
        public IReadOnlyList<string> Meadow { get; } = new[] { "meadow_grass_tile", HighMeadow };

        /// <summary>The walls and decor that grow, so the wind moves them: each one's sprite has a sway mask.</summary>
        public IReadOnlyList<string> Plants { get; } = new[]
        {
            "tree_tile", "pine_tile", "birch_tile", "dead_tree_tile", "young_tree_tile", "young_birch_tile", "young_pine_tile",
            "bush_tile", "fern_tile", "tall_grass_tile", "flowers_red_tile", "flowers_yellow_tile", "grass_tuft_a_tile",
            "grass_tuft_b_tile", "grass_tuft_c_tile", "reeds_a_tile", "reeds_b_tile", "reeds_c_tile",
        };

        /// <summary>The tiles of the indoors (the cellar): every other placeholder is of the outdoors (the field and the hub's village).</summary>
        public IReadOnlyList<string> Indoor { get; } = new[] { "floor_tile", "floor_dark_tile", "floor_light_tile", "wall_tile", "rat_bones_tile" };

        /// <summary>The tiles of the outdoors: every one is painted on the shipped field.</summary>
        public IEnumerable<string> Outdoor()
        {
            return All().Select(tile => tile.Name).Except(Indoor).Concat(Meadow);
        }

        /// <summary>Whether a painted tile is one of the short tufts; none is not.</summary>
        public bool IsTuft(TileBase? tile)
        {
            return tile != null && Tufts.Contains(tile.name);
        }

        /// <summary>Whether a painted tile is a meadow's grass; none is not.</summary>
        public bool IsMeadow(TileBase? tile)
        {
            return tile != null && Meadow.Contains(tile.name);
        }

        /// <summary>Whether a painted ground is a road, the water a bridge carries it over among it; none is not.</summary>
        public bool IsRoad(TileBase? ground)
        {
            return ground is MapTile { Water: WaterDepth.Covered } || (ground != null && ground.name is Road or ForestPath);
        }

        /// <summary>
        /// The cells of a map's meadows and those of them that stand on anything but walkable grass (<see cref="MeadowGround"/>) or
        /// beside a road, dirt or cobbles (at a side or a corner).
        /// </summary>
        public (List<Vector3Int> Cells, List<Vector3Int> Misplaced) MeadowsOn(LocationMap map)
        {
            var cells = new List<Vector3Int>();
            foreach (var cell in map.Decor.cellBounds.allPositionsWithin)
            {
                if (IsMeadow(map.Decor.GetTile(cell)))
                {
                    cells.Add(cell);
                }
            }

            return (cells, cells.Where(cell => !IsOnMeadowGround(cell) || IsBeside(Paths, map.Ground, cell)).ToList());

            bool IsOnMeadowGround(Vector3Int cell)
            {
                var ground = map.Ground.GetTile(cell);
                return ground != null && MeadowGround.Contains(ground.name) && !map.Walls.HasTile(cell);
            }
        }

        /// <summary>
        /// The cells of a map's tufts, those of them that stand on anything but walkable plain grass or beside bare ground or water (at a
        /// side or a corner), and how many cells of walkable plain grass the map has outside its meadows, those under other decor among them.
        /// </summary>
        public (List<Vector3Int> Tufts, List<Vector3Int> Misplaced, int PlainCells) TuftsOn(LocationMap map)
        {
            var plain = new HashSet<Vector3Int>();
            foreach (var cell in map.Ground.cellBounds.allPositionsWithin)
            {
                var ground = map.Ground.GetTile(cell);
                if (ground != null && PlainGrass.Contains(ground.name) && !map.Walls.HasTile(cell) && !IsMeadow(map.Decor.GetTile(cell)))
                {
                    plain.Add(cell);
                }
            }

            var tufts = new List<Vector3Int>();
            foreach (var cell in map.Decor.cellBounds.allPositionsWithin)
            {
                if (IsTuft(map.Decor.GetTile(cell)))
                {
                    tufts.Add(cell);
                }
            }

            return (tufts, tufts.Where(cell => !plain.Contains(cell) || IsBeside(BareGround, map.Ground, cell) || IsBeside(Water, map.Ground, cell)).ToList(), plain.Count);
        }

        private bool IsBeside(IReadOnlyList<string> grounds, Tilemap ground, Vector3Int cell)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    var tile = ground.GetTile(cell + new Vector3Int(x, y, 0));
                    if (tile != null && grounds.Contains(tile.name))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Every placeholder tile with the layer it is painted on.</summary>
        public IEnumerable<(string Name, MapLayer Layer)> All()
        {
            foreach (var name in Ground)
            {
                yield return (name, MapLayer.Ground);
            }

            foreach (var name in Walls)
            {
                yield return (name, MapLayer.Walls);
            }

            foreach (var name in Decor)
            {
                yield return (name, MapLayer.Decor);
            }
        }
    }
}
