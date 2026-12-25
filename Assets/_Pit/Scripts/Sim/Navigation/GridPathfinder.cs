using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Mathematics;

namespace Pit.Sim.Navigation
{
    /// <summary>
    /// A* over a location's walkability grid. 8 directions in a fixed order, cost 10 straight / 14 diagonal,
    /// octile heuristic, no corner cutting. Only blocked cells (walls, what is low) block; units are separated by physics.
    /// Deterministic: among open nodes of equal score the one with the lower estimate to the goal goes first (on open
    /// ground the search runs straight down the band of equally short paths instead of closing all of it), then the one
    /// inserted first. At most <c>maxSearchNodes</c> cells are closed
    /// (expanded); when the budget runs out first the result is <see cref="PathResult.Partial"/>, a path to the closed
    /// cell with the lowest estimate to the goal (ties: the one closed first). A walkable start whose region (baked in
    /// <see cref="NavGridView"/>) does not hold the goal is NotFound before any search. Burst-compatible; all memory comes from a
    /// reused <see cref="PathScratch"/>, so a search touches only the cells it reaches. Its steps and its heap serve
    /// <see cref="StandSearch"/> too.
    /// </summary>
    public struct GridPathfinder
    {
        internal const int DirectionCount = 8;
        internal const int StraightCost = 10;
        private const int DiagonalCost = 14;

        /// <summary>
        /// Fills <paramref name="cells"/> with the path's cells after the start, ending at the goal (Found) or at the
        /// partial end (Partial); empty when NotFound or when the start is the goal. Grows the scratch if the map has
        /// more cells than it holds.
        /// </summary>
        public PathResult FindPath(in NavGridView map, int2 startCell, int2 goalCell, int maxSearchNodes, ref PathScratch scratch, ref NativeList<int2> cells)
        {
            cells.Clear();
            scratch.LastClosedCount = 0;
            if (math.all(startCell == goalCell))
            {
                return PathResult.Found;
            }

            var size = map.Size;
            if (!map.IsWalkable(goalCell) || math.any(startCell < 0) || math.any(startCell >= size))
            {
                return PathResult.NotFound;
            }

            // The baked regions answer at once what a search would learn only after closing the start's whole region,
            // which can exceed the budget and give a Partial path toward a goal that can never be reached.
            if (map.IsWalkable(startCell) && !map.AreConnected(startCell, goalCell))
            {
                return PathResult.NotFound;
            }

            scratch.EnsureCapacity(size.x * size.y);
            uint stamp = scratch.BeginSearch();
            var costs = scratch.Costs;
            var parents = scratch.Parents;
            var stamps = scratch.Stamps;
            var closed = scratch.ClosedStamps;

            int startIndex = startCell.y * size.x + startCell.x;
            int goalIndex = goalCell.y * size.x + goalCell.x;
            int sequence = 0;
            costs[startIndex] = 0;
            parents[startIndex] = -1;
            stamps[startIndex] = stamp;
            int startEstimate = Estimate(startCell, goalCell);
            Push(ref scratch.Open, new OpenNode { Index = startIndex, Score = startEstimate, Estimate = startEstimate, Sequence = sequence++ });

            var result = PathResult.NotFound;
            int closedCount = 0;
            int nearestIndex = startIndex;
            int nearestEstimate = int.MaxValue;
            while (scratch.Open.Length > 0)
            {
                var node = Pop(ref scratch.Open);
                if (closed[node.Index] == stamp)
                {
                    continue;
                }

                if (node.Index == goalIndex)
                {
                    result = PathResult.Found;
                    break;
                }

                if (closedCount >= maxSearchNodes)
                {
                    result = PathResult.Partial;
                    break;
                }

                closed[node.Index] = stamp;
                closedCount++;
                var cell = new int2(node.Index % size.x, node.Index / size.x);
                int estimate = Estimate(cell, goalCell);
                if (estimate < nearestEstimate)
                {
                    nearestEstimate = estimate;
                    nearestIndex = node.Index;
                }

                for (int direction = 0; direction < DirectionCount; direction++)
                {
                    if (!TryStep(map, cell, direction, out var next, out int stepCost))
                    {
                        continue;
                    }

                    int nextIndex = next.y * size.x + next.x;
                    if (closed[nextIndex] == stamp)
                    {
                        continue;
                    }

                    int cost = costs[node.Index] + stepCost;
                    if (stamps[nextIndex] == stamp && cost >= costs[nextIndex])
                    {
                        continue;
                    }

                    costs[nextIndex] = cost;
                    parents[nextIndex] = node.Index;
                    stamps[nextIndex] = stamp;
                    int nextEstimate = Estimate(next, goalCell);
                    Push(ref scratch.Open, new OpenNode { Index = nextIndex, Score = cost + nextEstimate, Estimate = nextEstimate, Sequence = sequence++ });
                }
            }

            scratch.LastClosedCount = closedCount;
            if (result == PathResult.NotFound)
            {
                return result;
            }

            int endIndex = result == PathResult.Found ? goalIndex : nearestIndex;
            for (int index = endIndex; index != startIndex; index = parents[index])
            {
                cells.Add(new int2(index % size.x, index / size.x));
            }

            Reverse(ref cells);
            return result;
        }

        /// <summary>One step from a cell: only onto a walkable one, and diagonally only past two walkable corners.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryStep(in NavGridView map, int2 cell, int direction, out int2 next, out int cost)
        {
            var step = Direction(direction);
            next = cell + step;
            cost = StraightCost;
            if (!map.IsWalkable(next))
            {
                return false;
            }

            if (step.x == 0 || step.y == 0)
            {
                return true;
            }

            cost = DiagonalCost;
            return map.IsWalkable(new int2(next.x, cell.y)) && map.IsWalkable(new int2(cell.x, next.y));
        }

        private int Estimate(int2 from, int2 to)
        {
            var delta = math.abs(to - from);
            return StraightCost * (delta.x + delta.y) + (DiagonalCost - 2 * StraightCost) * math.min(delta.x, delta.y);
        }

        private int2 Direction(int direction)
        {
            switch (direction)
            {
                case 0: return new int2(1, 0);
                case 1: return new int2(-1, 0);
                case 2: return new int2(0, 1);
                case 3: return new int2(0, -1);
                case 4: return new int2(1, 1);
                case 5: return new int2(1, -1);
                case 6: return new int2(-1, 1);
                default: return new int2(-1, -1);
            }
        }

        private void Reverse(ref NativeList<int2> cells)
        {
            for (int left = 0, right = cells.Length - 1; left < right; left++, right--)
            {
                (cells[left], cells[right]) = (cells[right], cells[left]);
            }
        }

        // Binary min-heap ordered by score, then by estimate to the goal, then by insertion sequence.
        internal void Push(ref NativeList<OpenNode> heap, OpenNode node)
        {
            heap.Add(node);
            int child = heap.Length - 1;
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (!heap[child].IsBefore(heap[parent]))
                {
                    break;
                }

                (heap[child], heap[parent]) = (heap[parent], heap[child]);
                child = parent;
            }
        }

        internal OpenNode Pop(ref NativeList<OpenNode> heap)
        {
            var top = heap[0];
            int last = heap.Length - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);

            int parent = 0;
            while (true)
            {
                int left = parent * 2 + 1;
                int right = left + 1;
                int smallest = parent;
                if (left < heap.Length && heap[left].IsBefore(heap[smallest]))
                {
                    smallest = left;
                }

                if (right < heap.Length && heap[right].IsBefore(heap[smallest]))
                {
                    smallest = right;
                }

                if (smallest == parent)
                {
                    break;
                }

                (heap[parent], heap[smallest]) = (heap[smallest], heap[parent]);
                parent = smallest;
            }

            return top;
        }

        /// <summary>An open-heap entry; public only so <see cref="PathScratch"/> can hold the heap.</summary>
        public struct OpenNode
        {
            public int Index;
            public int Score;
            /// <summary>The heuristic part of <see cref="Score"/>: the estimate from this cell to the goal.</summary>
            public int Estimate;
            public int Sequence;

            /// <summary>Lower score first; equal scores go toward the goal (lower estimate), then first inserted first.</summary>
            public bool IsBefore(OpenNode other)
            {
                if (Score != other.Score)
                {
                    return Score < other.Score;
                }

                if (Estimate != other.Estimate)
                {
                    return Estimate < other.Estimate;
                }

                return Sequence < other.Sequence;
            }
        }
    }
}
