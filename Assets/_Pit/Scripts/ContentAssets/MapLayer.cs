namespace Pit.ContentAssets
{
    /// <summary>The tilemap of a <see cref="LocationMap"/> a <see cref="MapTile"/> belongs on.</summary>
    public enum MapLayer
    {
        /// <summary>Walkable floor: grass, road, stone floor. Water too, and only deep water blocks (<see cref="MapTile.Water"/>).</summary>
        Ground = 0,

        /// <summary>A blocker taking its whole cell, standing on ground: a wall, tree or fence.</summary>
        Walls = 10,

        /// <summary>Drawn only, never blocks, standing on ground: a bush.</summary>
        Decor = 20,

        /// <summary>
        /// Marks a cell of a spawn zone, standing on ground; each zone tile names one zone of its location. Read at bake
        /// time and never drawn in play.
        /// </summary>
        Zones = 30,
    }
}
