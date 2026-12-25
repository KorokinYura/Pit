namespace Pit.Tests.Content.FieldWays
{
    /// <summary>What stands on the straight line between the two cells of a pair.</summary>
    public enum ObstacleKind
    {
        None = 0,
        /// <summary>One cell with a tree, a stump or a boulder, nothing blocked around it.</summary>
        LoneTree = 10,
        /// <summary>Several such cells, side by side or one after another.</summary>
        Trees = 20,
        Fence = 30,
        Water = 40,
        Mixed = 50,
    }
}
