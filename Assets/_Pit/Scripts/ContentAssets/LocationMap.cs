using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The root of a location's painted map prefab, next to its isometric <see cref="Grid"/>: a cell (x, y) is walkable
    /// when <see cref="Ground"/> has a tile there that is not deep water (<see cref="MapTile.Water"/>) and
    /// <see cref="Walls"/> has none. Tilemap cells are the location's
    /// cells, so the map's size is set by its ground tiles. <see cref="Decor"/> (bushes) is only drawn and never blocks;
    /// anything else that blocks (walls, trees, fences) is painted on <see cref="Walls"/> and takes a whole cell. Every tile is
    /// a <see cref="MapTile"/> painted on its own layer's tilemap, and every wall, decor or zone tile stands on a ground
    /// tile. <see cref="Zones"/> marks the cells of the location's spawn zones, one zone tile per zone (a zone tile under a
    /// wall or on deep water is skipped); it renders on Overlay so it shows while painting, and is never drawn in play. The baker reads
    /// and checks all four through MapReader; presentation draws the first three.
    /// </summary>
    public sealed class LocationMap : MonoBehaviour
    {
        public Tilemap Ground = null!;
        public Tilemap Walls = null!;
        public Tilemap Decor = null!;
        public Tilemap Zones = null!;
    }
}
