using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;

namespace Pit.Tests.Support
{
    /// <summary>The placeholder map tiles (`Art/Placeholders/Tiles/`, on the Placeholders palette), each with its layer.</summary>
    public sealed class PlaceholderTiles
    {
        public const string Folder = "Assets/_Pit/Art/Placeholders/Tiles/";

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
        };

        /// <summary>The walls and decor that grow, so the wind moves them: each one's sprite has a sway mask.</summary>
        public IReadOnlyList<string> Plants { get; } = new[]
        {
            "tree_tile", "pine_tile", "birch_tile", "dead_tree_tile", "young_tree_tile", "young_birch_tile", "young_pine_tile",
            "bush_tile", "fern_tile", "tall_grass_tile", "flowers_red_tile", "flowers_yellow_tile", "grass_tuft_a_tile",
            "grass_tuft_b_tile", "grass_tuft_c_tile",
        };

        /// <summary>The tiles of the indoors (the cellar): every other placeholder is of the outdoors (the field and the hub's village).</summary>
        public IReadOnlyList<string> Indoor { get; } = new[] { "floor_tile", "floor_dark_tile", "floor_light_tile", "wall_tile" };

        /// <summary>The tiles of the outdoors: every one is painted on the shipped field.</summary>
        public IEnumerable<string> Outdoor()
        {
            return All().Select(tile => tile.Name).Except(Indoor);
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
