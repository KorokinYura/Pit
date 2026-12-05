namespace Pit.Presentation.Input
{
    public enum PointerHitKind
    {
        /// <summary>Nothing to act on: off the map, or the hub view.</summary>
        None = 0,
        /// <summary>The map's floor or walls, or a character of another group (a click there walks).</summary>
        Ground = 10,
        /// <summary>A character of the watched group.</summary>
        OwnCharacter = 20,
        Enemy = 30,
    }
}
