namespace Pit.Sim.Movement
{
    /// <summary>
    /// What one tick's path searches cost (UnitMovementSystem's diagnostics, read only by tests and measurements; never
    /// used for work): how many searches ran, how many cells they closed in total and at most in one search, and how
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
