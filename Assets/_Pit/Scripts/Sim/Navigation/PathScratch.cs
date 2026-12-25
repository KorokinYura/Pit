using System;
using Unity.Collections;

namespace Pit.Sim.Navigation
{
    /// <summary>
    /// Search memory reused by every A* search (GridPathfinder, StandSearch): per-cell arrays sized to the largest grid searched so far, and the open
    /// heap. Nothing is cleared between searches: a cell's cost and parent belong to the current search only when its
    /// stamp equals that search's number (likewise for closed cells), so a search touches only the cells it reaches.
    /// The stamps are cleared only when the search counter wraps. Persistent memory: the owner disposes it.
    /// </summary>
    public struct PathScratch : IDisposable
    {
        public NativeArray<int> Costs;
        public NativeArray<int> Parents;
        /// <summary>The search a cell's cost and parent belong to.</summary>
        public NativeArray<uint> Stamps;
        /// <summary>The search that closed (expanded) a cell.</summary>
        public NativeArray<uint> ClosedStamps;
        public NativeList<GridPathfinder.OpenNode> Open;
        /// <summary>
        /// The number of the latest search; 0 means none yet, so zeroed stamps belong to no search. Only
        /// <see cref="BeginSearch"/> advances it; only tests set it (to start near the wrap).
        /// </summary>
        public uint LastStamp;
        /// <summary>
        /// How many cells the latest <see cref="GridPathfinder.FindPath"/> or <see cref="StandSearch.Find"/> closed (0 when it answered without a search):
        /// diagnostics for measurements, never used for work.
        /// </summary>
        public int LastClosedCount;

        public PathScratch(int cellCount)
        {
            Costs = default;
            Parents = default;
            Stamps = default;
            ClosedStamps = default;
            LastStamp = 0;
            LastClosedCount = 0;
            Open = new NativeList<GridPathfinder.OpenNode>(64, Allocator.Persistent);
            AllocateCells(cellCount);
        }

        /// <summary>How many cells the per-cell arrays hold.</summary>
        public int Capacity => Costs.IsCreated ? Costs.Length : 0;

        /// <summary>Reallocates the per-cell arrays when a grid has more cells than they hold; a smaller grid keeps them.</summary>
        public void EnsureCapacity(int cellCount)
        {
            if (cellCount <= Capacity)
            {
                return;
            }

            if (Costs.IsCreated)
            {
                DisposeCells();
            }

            AllocateCells(cellCount);
            if (!Open.IsCreated)
            {
                Open = new NativeList<GridPathfinder.OpenNode>(64, Allocator.Persistent);
            }
        }

        /// <summary>Starts a search: returns its stamp and empties the open heap.</summary>
        public uint BeginSearch()
        {
            LastStamp++;
            if (LastStamp == 0)
            {
                // Wrapped: old stamps could equal new search numbers.
                for (int i = 0; i < Stamps.Length; i++)
                {
                    Stamps[i] = 0;
                    ClosedStamps[i] = 0;
                }

                LastStamp = 1;
            }

            Open.Clear();
            return LastStamp;
        }

        public void Dispose()
        {
            if (Costs.IsCreated)
            {
                DisposeCells();
            }

            if (Open.IsCreated)
            {
                Open.Dispose();
            }
        }

        /// <summary>Fresh per-cell arrays: zeroed stamps belong to no search, so the counter starts over.</summary>
        private void AllocateCells(int cellCount)
        {
            Costs = new NativeArray<int>(cellCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            Parents = new NativeArray<int>(cellCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            Stamps = new NativeArray<uint>(cellCount, Allocator.Persistent);
            ClosedStamps = new NativeArray<uint>(cellCount, Allocator.Persistent);
            LastStamp = 0;
        }

        private void DisposeCells()
        {
            Costs.Dispose();
            Parents.Dispose();
            Stamps.Dispose();
            ClosedStamps.Dispose();
        }
    }
}
