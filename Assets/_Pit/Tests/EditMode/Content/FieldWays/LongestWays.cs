using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Pit.Sim.Navigation;
using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>
    /// The longest ways between two cells of a map that are near each other in a straight line, found by looking at every start for each
    /// target: the way from cell to cell, straight or diagonal, not past a corner, as the path search counts it before smoothing.
    /// </summary>
    public sealed class LongestWays
    {
        private const int StraightCost = 10;
        private const int DiagonalCost = 14;
        private const int BucketCount = DiagonalCost + 1;
        private readonly int2 _size;
        private readonly bool[] _walkable;

        public LongestWays(NavGridView grid, int2 size)
        {
            _size = size;
            _walkable = Enumerable.Range(0, size.x * size.y).Select(index => grid.IsWalkable(CellOf(index))).ToArray();
        }

        /// <summary>For each target the start within that distance that has the farthest to go, the longest first.</summary>
        public List<FieldPair> ToEach(IReadOnlyList<int2> targets, float within)
        {
            var found = new (FieldPair Pair, int Cost)[targets.Count];
            Parallel.For(0, targets.Count, i => found[i] = Farthest(targets[i], within));
            return found.Where(way => way.Cost > 0).OrderByDescending(way => way.Cost).Select(way => way.Pair).ToList();
        }

        private (FieldPair Pair, int Cost) Farthest(int2 target, float within)
        {
            var costs = CostsTo(target);
            var farthest = (Pair: new FieldPair(target, target), Cost: 0);
            int reach = (int)math.ceil(within);
            for (int y = math.max(0, target.y - reach); y <= math.min(_size.y - 1, target.y + reach); y++)
            {
                for (int x = math.max(0, target.x - reach); x <= math.min(_size.x - 1, target.x + reach); x++)
                {
                    int cost = costs[y * _size.x + x];
                    if (cost != int.MaxValue && cost > farthest.Cost && math.distance(new int2(x, y), target) <= within)
                    {
                        farthest = (new FieldPair(new int2(x, y), target), cost);
                    }
                }
            }

            return farthest;
        }

        /// <summary>Dijkstra with a bucket for each cost that can be waiting, int.MaxValue where there is no way.</summary>
        private int[] CostsTo(int2 target)
        {
            var costs = new int[_walkable.Length];
            System.Array.Fill(costs, int.MaxValue);
            var buckets = Enumerable.Range(0, BucketCount).Select(_ => new Queue<int>()).ToArray();
            int first = target.y * _size.x + target.x;
            costs[first] = 0;
            buckets[0].Enqueue(first);
            int waiting = 1;
            for (int cost = 0; waiting > 0; cost++)
            {
                var bucket = buckets[cost % BucketCount];
                while (bucket.Count > 0)
                {
                    int index = bucket.Dequeue();
                    waiting--;
                    if (costs[index] != cost)
                    {
                        continue;
                    }

                    var cell = CellOf(index);
                    for (int i = 0; i < 9; i++)
                    {
                        var step = new int2(i % 3 - 1, i / 3 - 1);
                        bool isDiagonal = step.x != 0 && step.y != 0;
                        if (!IsWalkable(cell + step) || (isDiagonal && !(IsWalkable(cell + new int2(step.x, 0)) && IsWalkable(cell + new int2(0, step.y)))))
                        {
                            continue;
                        }

                        int next = (cell.y + step.y) * _size.x + cell.x + step.x;
                        int nextCost = cost + (isDiagonal ? DiagonalCost : StraightCost);
                        if (nextCost < costs[next])
                        {
                            costs[next] = nextCost;
                            buckets[nextCost % BucketCount].Enqueue(next);
                            waiting++;
                        }
                    }
                }
            }

            return costs;
        }

        private int2 CellOf(int index) => new int2(index % _size.x, index / _size.x);

        private bool IsWalkable(int2 cell) => math.all(cell >= 0) && math.all(cell < _size) && _walkable[cell.y * _size.x + cell.x];
    }
}
