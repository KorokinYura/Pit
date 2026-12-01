using Unity.Collections;
using Unity.Mathematics;

namespace Pit.Sim.Navigation
{
    /// <summary>
    /// A* over a location's walkability grid. 8 directions in a fixed order, cost 10 straight / 14 diagonal,
    /// octile heuristic, no corner cutting. Only walls block; units are separated by physics.
    /// Deterministic: open-set ties go to the node inserted first. Burst-compatible; scratch memory is Temp.
    /// </summary>
    public struct GridPathfinder
    {
        private const int StraightCost = 10;
        private const int DiagonalCost = 14;

        public bool TryFindPath(in NavGridView map, int2 startCell, int2 goalCell, ref NativeList<int2> cells)
        {
            cells.Clear();
            if (math.all(startCell == goalCell))
            {
                return true;
            }

            var size = map.Size;
            if (!map.IsWalkable(goalCell) || math.any(startCell < 0) || math.any(startCell >= size))
            {
                return false;
            }

            int cellCount = size.x * size.y;
            var costs = new NativeArray<int>(cellCount, Allocator.Temp);
            var parents = new NativeArray<int>(cellCount, Allocator.Temp);
            var closed = new NativeArray<bool>(cellCount, Allocator.Temp);
            var open = new NativeList<OpenNode>(64, Allocator.Temp);
            for (int i = 0; i < cellCount; i++)
            {
                costs[i] = int.MaxValue;
                parents[i] = -1;
            }

            int startIndex = startCell.y * size.x + startCell.x;
            int goalIndex = goalCell.y * size.x + goalCell.x;
            int sequence = 0;
            costs[startIndex] = 0;
            Push(ref open, new OpenNode { Index = startIndex, Score = Estimate(startCell, goalCell), Sequence = sequence++ });

            bool found = false;
            while (open.Length > 0)
            {
                var node = Pop(ref open);
                if (closed[node.Index])
                {
                    continue;
                }

                if (node.Index == goalIndex)
                {
                    found = true;
                    break;
                }

                closed[node.Index] = true;
                var cell = new int2(node.Index % size.x, node.Index / size.x);
                for (int direction = 0; direction < 8; direction++)
                {
                    var step = Direction(direction);
                    var next = cell + step;
                    if (!map.IsWalkable(next))
                    {
                        continue;
                    }

                    bool diagonal = step.x != 0 && step.y != 0;
                    if (diagonal && (!map.IsWalkable(new int2(next.x, cell.y)) || !map.IsWalkable(new int2(cell.x, next.y))))
                    {
                        continue;
                    }

                    int nextIndex = next.y * size.x + next.x;
                    if (closed[nextIndex])
                    {
                        continue;
                    }

                    int cost = costs[node.Index] + (diagonal ? DiagonalCost : StraightCost);
                    if (cost >= costs[nextIndex])
                    {
                        continue;
                    }

                    costs[nextIndex] = cost;
                    parents[nextIndex] = node.Index;
                    Push(ref open, new OpenNode { Index = nextIndex, Score = cost + Estimate(next, goalCell), Sequence = sequence++ });
                }
            }

            if (found)
            {
                for (int index = goalIndex; index != startIndex; index = parents[index])
                {
                    cells.Add(new int2(index % size.x, index / size.x));
                }

                Reverse(ref cells);
            }

            costs.Dispose();
            parents.Dispose();
            closed.Dispose();
            open.Dispose();
            return found;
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

        // Binary min-heap ordered by score, then by insertion sequence.
        private void Push(ref NativeList<OpenNode> heap, OpenNode node)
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

        private OpenNode Pop(ref NativeList<OpenNode> heap)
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

        private struct OpenNode
        {
            public int Index;
            public int Score;
            public int Sequence;

            public bool IsBefore(OpenNode other)
            {
                return Score < other.Score || (Score == other.Score && Sequence < other.Sequence);
            }
        }
    }
}
