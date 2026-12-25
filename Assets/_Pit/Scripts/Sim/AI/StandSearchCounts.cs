namespace Pit.Sim.AI
{
    /// <summary>What one update's searches for a stand cost (Stands): diagnostics for tests and measurements, never used for work.</summary>
    public struct StandSearchCounts
    {
        public int Searches;
        /// <summary>How often a search was needed to tell whether a new stand is a turn; its cells are among the closed ones.</summary>
        public int Bends;
        public int ClosedCells;
        /// <summary>Lines asked for by the searches; a stand kept casts one more now and then, which isn't counted.</summary>
        public int Rays;
    }
}
