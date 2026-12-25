using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Singleton: what this tick's searches for a stand have cost so far, those of every decision system together (Stands, the only one
    /// that reads and writes it). Never carried into the next tick.
    /// </summary>
    public struct StandBudget : IComponentData
    {
        /// <summary>The tick <see cref="SpentCells"/> counts for.</summary>
        public uint Tick;
        /// <summary>Closed cells and lines asked for.</summary>
        public int SpentCells;
    }
}
