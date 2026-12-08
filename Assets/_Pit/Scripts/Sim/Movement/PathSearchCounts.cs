namespace Pit.Sim.Movement
{
    /// <summary>
    /// What one tick's path requests cost (UnitMovementSystem's diagnostics, read only by tests and measurements; never
    /// used for work): how many paths were requested (FindPath calls, counted in Searches, including the ones answered
    /// without a search, which close 0 cells), how many cells they closed in total and at most in one request, and how
    /// many ended as partial paths or failed.
    /// </summary>
    public struct PathSearchCounts
    {
        public int Searches;
        public int ClosedCells;
        public int MostClosedCells;
        public int PartialPaths;
        public int FailedPaths;
    }
}
