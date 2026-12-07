using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The root of a location's painted map prefab, next to its isometric <see cref="Grid"/>: a cell (x, y) is walkable
    /// when <see cref="Ground"/> has a tile there and <see cref="Walls"/> has none. Tilemap cells are the location's
    /// cells, so the map's size is set by its ground tiles. The baker reads it through MapReader; presentation draws it.
    /// </summary>
    public sealed class LocationMap : MonoBehaviour
    {
        public Tilemap Ground = null!;
        public Tilemap Walls = null!;
    }
}
