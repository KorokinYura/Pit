using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A tile of a location map: a plain <see cref="Tile"/> that knows which of the map's tilemaps it is painted on. The
    /// bake (MapReader) rejects a map tile on another layer's tilemap and any tile that is not a map tile.
    /// A ground tile may blend into its neighbors in play (road, dirt, dark and dry grass): painting shows its own sprite, a full diamond, and
    /// the drawn map puts <see cref="Under"/> in its cells and draws <see cref="Blend"/> on a dual grid over them (the
    /// presentation's GroundBlend). The bake never reads the blend fields.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Map Tile")]
    public sealed class MapTile : Tile
    {
        public MapLayer Layer;

        [Tooltip("Empty, or exactly 16 sprites indexed by the corner mask: drawn in play on the corners between cells, each picked by which of the corner's four cells hold this tile (bit 0 the cell (i, j), bit 1 (i + 1, j), bit 2 (i, j + 1), bit 3 (i + 1, j + 1)). The floor's diamond, pivoted at its center.")]
        public Sprite[] Blend = Array.Empty<Sprite>();

        [Tooltip("The ground tile drawn in play in this tile's cells, under its blend. Required with Blend.")]
        public MapTile? Under;

        [Tooltip("Blend tiles draw in this order, low first (ties by name), so a higher one covers a lower one where they meet.")]
        public int BlendOrder;
    }
}
