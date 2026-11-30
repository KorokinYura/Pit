using System;
using System.Collections.Generic;

namespace Pit.Core.Grid
{
    public static class Pathfinder
    {
        private const int StraightCost = 10;
        private const int DiagonalCost = 14;

        // N, NE, E, SE, S, SW, W, NW (y grows downward; N = y-1). Fixed order for determinism.
        private static readonly int[] Dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly int[] Dy = { -1, -1, 0, 1, 1, 1, 0, -1 };

        private readonly struct OpenNode
        {
            public readonly int F;
            public readonly int Seq;
            public readonly int Index;

            public OpenNode(int f, int seq, int index)
            {
                F = f;
                Seq = seq;
                Index = index;
            }
        }

        private sealed class OpenComparer : IComparer<OpenNode>
        {
            public int Compare(OpenNode a, OpenNode b)
            {
                if (a.F != b.F) return a.F < b.F ? -1 : 1;
                return a.Seq.CompareTo(b.Seq);
            }
        }

        /// <summary>
        /// Path excluding the start cell, ending at the first cell with DistanceTo(goal) &lt;= range.
        /// Empty if start is already in range; null if unreachable.
        /// </summary>
        public static List<GridPos>? FindPath(GridMap map, GridPos from, GridPos goal, int range, Func<GridPos, bool> isOccupied)
        {
            if (from.DistanceTo(goal) <= range) return new List<GridPos>();
            if (!map.InBounds(from)) return null;

            int w = map.Width;
            int total = w * map.Height;
            var g = new int[total];
            var parent = new int[total];
            var closed = new bool[total];
            for (int i = 0; i < total; i++) { g[i] = int.MaxValue; parent[i] = -1; }

            var open = new SortedSet<OpenNode>(new OpenComparer());
            int seq = 0;
            int startIdx = from.Y * w + from.X;
            g[startIdx] = 0;
            open.Add(new OpenNode(Heuristic(from, goal, range), seq++, startIdx));

            int expansions = 0;
            while (open.Count > 0 && expansions < total)
            {
                var node = open.Min;
                open.Remove(node);
                int idx = node.Index;
                if (closed[idx]) continue;
                closed[idx] = true;
                expansions++;

                var cur = new GridPos(idx % w, idx / w);
                if (cur.DistanceTo(goal) <= range) return Reconstruct(parent, idx, w);

                for (int d = 0; d < 8; d++)
                {
                    var next = new GridPos(cur.X + Dx[d], cur.Y + Dy[d]);
                    if (!map.IsWalkable(next)) continue;
                    int nIdx = next.Y * w + next.X;
                    if (closed[nIdx]) continue;
                    if (isOccupied(next) && !(range == 0 && next == goal)) continue;

                    bool diagonal = Dx[d] != 0 && Dy[d] != 0;
                    if (diagonal
                        && !map.IsWalkable(new GridPos(cur.X + Dx[d], cur.Y))
                        && !map.IsWalkable(new GridPos(cur.X, cur.Y + Dy[d])))
                        continue;

                    int ng = g[idx] + (diagonal ? DiagonalCost : StraightCost);
                    if (ng >= g[nIdx]) continue;
                    g[nIdx] = ng;
                    parent[nIdx] = idx;
                    open.Add(new OpenNode(ng + Heuristic(next, goal, range), seq++, nIdx));
                }
            }
            return null;
        }

        // Octile distance to the square of cells within `range` of the goal (admissible).
        private static int Heuristic(GridPos p, GridPos goal, int range)
        {
            int dx = Math.Max(0, Math.Abs(p.X - goal.X) - range);
            int dy = Math.Max(0, Math.Abs(p.Y - goal.Y) - range);
            int min = Math.Min(dx, dy);
            int max = Math.Max(dx, dy);
            return DiagonalCost * min + StraightCost * (max - min);
        }

        private static List<GridPos> Reconstruct(int[] parent, int end, int w)
        {
            var path = new List<GridPos>();
            for (int i = end; parent[i] != -1; i = parent[i]) path.Add(new GridPos(i % w, i / w));
            path.Reverse();
            return path;
        }
    }
}
