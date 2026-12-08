namespace Pit.Sim.Navigation
{
    /// <summary>What a grid search found.</summary>
    public enum PathResult
    {
        /// <summary>The goal is blocked, the start is off the map, or every reachable cell was searched without the goal.</summary>
        NotFound,
        /// <summary>The path ends at the goal.</summary>
        Found,
        /// <summary>The node budget ran out first: the path ends at the searched cell nearest the goal.</summary>
        Partial,
    }
}
