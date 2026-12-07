using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A tile of a location map: a plain <see cref="Tile"/> that knows which of the map's tilemaps it is painted on. The
    /// bake (MapReader) rejects a map tile on another layer's tilemap and any tile that is not a map tile.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Map Tile")]
    public sealed class MapTile : Tile
    {
        public MapLayer Layer;
    }
}
