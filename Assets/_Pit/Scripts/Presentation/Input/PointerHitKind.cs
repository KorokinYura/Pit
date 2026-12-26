namespace Pit.Presentation.Input
{
    public enum PointerHitKind
    {
        /// <summary>Nothing to act on: off the map, or in the hub view anything but a building with a window.</summary>
        None = 0,
        /// <summary>The map's floor or walls, or a character of another group (a right click there walks).</summary>
        Ground = 10,
        /// <summary>A character of the watched group, or a walker of the player's character in the hub view.</summary>
        OwnCharacter = 20,
        Enemy = 30,
        /// <summary>In the hub view, a building with a window (<see cref="PointerHit.Building"/>): a click opens it.</summary>
        Building = 40,
    }
}
