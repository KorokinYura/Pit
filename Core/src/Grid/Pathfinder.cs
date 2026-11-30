using System;
using System.Collections.Generic;

namespace Pit.Core.Grid
{
    /// <summary>
    /// A* paths and reachability floods on one map. An instance reuses its map-sized buffers across calls,
    /// so a location keeps one; it is not thread-safe.
    /// </summary>
    public sealed class Pathfinder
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

            /// <summary>Total order (Seq is unique per search), so pops are fully deterministic.</summary>
            public bool Before(OpenNode o) => F != o.F ? F < o.F : Seq < o.Seq;
        }

        private readonly GridMap _map;

        // A* buffers; g/parent are valid only where _seenStamp == _searchStamp.
        private readonly int[] _g;
        private readonly int[] _parent;
        private readonly int[] _seenStamp;
        private readonly int[] _closedStamp;
        private readonly List<OpenNode> _open = new List<OpenNode>();
        private int _searchStamp;

        // Flood buffers; a cell is reached when _reachStamp == _floodStamp.
        private readonly int[] _reachStamp;
        private readonly int[] _queue;
        private int _floodStamp;
        private readonly bool[] _neighbourWalkable = new bool[8]; // of the cell being expanded; the corner rule reuses it
        private GridPos _floodFrom;

        public Pathfinder(GridMap map)
        {
            _map = map;
            int total = map.Width * map.Height;
            _g = new int[total];
            _parent = new int[total];
            _seenStamp = new int[total];
            _closedStamp = new int[total];
            _reachStamp = new int[total];
            _queue = new int[total];
        }

        /// <summary>
        /// Path excluding the start cell, ending at the first cell with DistanceTo(goal) &lt;= range.
        /// Empty if start is already in range; null if unreachable. Occupied cells are never entered,
        /// except the goal itself when range == 0.
        /// </summary>
        public static List<GridPos>? FindPath(GridMap map, GridPos from, GridPos goal, int range, Func<GridPos, bool> isOccupied) =>
            new Pathfinder(map).FindPath(from, goal, range, isOccupied);

        /// <inheritdoc cref="FindPath(GridMap, GridPos, GridPos, int, Func{GridPos, bool})"/>
        public List<GridPos>? FindPath(GridPos from, GridPos goal, int range, Func<GridPos, bool> isOccupied)
        {
            if (from.DistanceTo(goal) <= range) return new List<GridPos>();
            if (!_map.InBounds(from)) return null;

            int w = _map.Width;
            int total = _g.Length;
            if (_searchStamp == int.MaxValue) { ClearStamps(_seenStamp); ClearStamps(_closedStamp); _searchStamp = 0; }
            int stamp = ++_searchStamp;
            _open.Clear();
            int seq = 0;
            int startIdx = from.Y * w + from.X;
            _g[startIdx] = 0;
            _parent[startIdx] = -1;
            _seenStamp[startIdx] = stamp;
            Push(new OpenNode(Heuristic(from, goal, range), seq++, startIdx));

            int expansions = 0;
            while (_open.Count > 0 && expansions < total)
            {
                int idx = Pop().Index;
                if (_closedStamp[idx] == stamp) continue;
                _closedStamp[idx] = stamp;
                expansions++;

                var cur = new GridPos(idx % w, idx / w);
                if (cur.DistanceTo(goal) <= range) return Reconstruct(idx, w);

                for (int d = 0; d < 8; d++)
                {
                    var next = new GridPos(cur.X + Dx[d], cur.Y + Dy[d]);
                    if (!CanStep(cur, d)) continue;
                    int nIdx = next.Y * w + next.X;
                    if (_closedStamp[nIdx] == stamp) continue;
                    if (isOccupied(next) && !(range == 0 && next == goal)) continue;

                    bool diagonal = Dx[d] != 0 && Dy[d] != 0;
                    int ng = _g[idx] + (diagonal ? DiagonalCost : StraightCost);
                    if (_seenStamp[nIdx] == stamp && ng >= _g[nIdx]) continue;
                    _g[nIdx] = ng;
                    _parent[nIdx] = idx;
                    _seenStamp[nIdx] = stamp;
                    Push(new OpenNode(ng + Heuristic(next, goal, range), seq++, nIdx));
                }
            }
            return null;
        }

        /// <summary>
        /// Marks every cell reachable from <paramref name="from"/> over walkable, unoccupied cells (the start counts
        /// as reached). Answer queries with <see cref="CanReach"/> until the next flood; FindPath does not disturb it.
        /// </summary>
        public void Flood(GridPos from, Func<GridPos, bool> isOccupied)
        {
            if (_floodStamp == int.MaxValue) { ClearStamps(_reachStamp); _floodStamp = 0; }
            int stamp = ++_floodStamp;
            _floodFrom = from;
            if (!_map.InBounds(from)) return;

            int w = _map.Width;
            int head = 0, tail = 0;
            int startIdx = from.Y * w + from.X;
            _reachStamp[startIdx] = stamp;
            _queue[tail++] = startIdx;
            while (head < tail)
            {
                int idx = _queue[head++];
                int cx = idx % w, cy = idx / w;
                for (int d = 0; d < 8; d++) _neighbourWalkable[d] = _map.IsWalkable(new GridPos(cx + Dx[d], cy + Dy[d]));
                for (int d = 0; d < 8; d++)
                {
                    if (!_neighbourWalkable[d]) continue;
                    // Diagonals sit at odd d; their orthogonal neighbours are d-1 and d+1 (mod 8). Same rule as CanStep.
                    if ((d & 1) == 1 && !_neighbourWalkable[d - 1] && !_neighbourWalkable[(d + 1) & 7]) continue;
                    int nIdx = idx + Dy[d] * w + Dx[d];
                    if (_reachStamp[nIdx] == stamp || isOccupied(new GridPos(cx + Dx[d], cy + Dy[d]))) continue;
                    _reachStamp[nIdx] = stamp;
                    _queue[tail++] = nIdx;
                }
            }
        }

        /// <summary>
        /// Same answer as <c>FindPath(floodStart, goal, range, isOccupied) != null</c> with the occupancy the last
        /// <see cref="Flood"/> saw: some reached cell lies within range of the goal or, for range 0, the
        /// (possibly occupied) goal can be stepped into from a reached cell.
        /// </summary>
        public bool CanReach(GridPos goal, int range)
        {
            if (_floodFrom.DistanceTo(goal) <= range) return true;
            if (!_map.InBounds(_floodFrom)) return false;
            int w = _map.Width;
            int x0 = Math.Max(0, goal.X - range), x1 = Math.Min(_map.Width - 1, goal.X + range);
            int y0 = Math.Max(0, goal.Y - range), y1 = Math.Min(_map.Height - 1, goal.Y + range);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (_reachStamp[y * w + x] == _floodStamp) return true;
            if (range != 0 || !_map.IsWalkable(goal)) return false;
            for (int d = 0; d < 8; d++)
            {
                // Neighbour n = goal - (Dx, Dy); stepping from n in direction d lands on goal.
                var n = new GridPos(goal.X - Dx[d], goal.Y - Dy[d]);
                if (_map.InBounds(n) && _reachStamp[n.Y * w + n.X] == _floodStamp && CanStep(n, d)) return true;
            }
            return false;
        }

        /// <summary>Target cell walkable; a diagonal may not squeeze between two blocked orthogonal cells.</summary>
        private bool CanStep(GridPos cur, int d)
        {
            if (!_map.IsWalkable(new GridPos(cur.X + Dx[d], cur.Y + Dy[d]))) return false;
            bool diagonal = Dx[d] != 0 && Dy[d] != 0;
            return !diagonal
                || _map.IsWalkable(new GridPos(cur.X + Dx[d], cur.Y))
                || _map.IsWalkable(new GridPos(cur.X, cur.Y + Dy[d]));
        }

        /// <summary>Before a stamp counter wraps around, so stale marks can never match a new stamp.</summary>
        private static void ClearStamps(int[] stamps) => Array.Clear(stamps, 0, stamps.Length);

        private void Push(OpenNode n)
        {
            _open.Add(n);
            int i = _open.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (!n.Before(_open[p])) break;
                _open[i] = _open[p];
                i = p;
            }
            _open[i] = n;
        }

        private OpenNode Pop()
        {
            var top = _open[0];
            int last = _open.Count - 1;
            var moved = _open[last];
            _open.RemoveAt(last);
            if (last == 0) return top;
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1;
                if (l >= last) break;
                int r = l + 1;
                int c = r < last && _open[r].Before(_open[l]) ? r : l;
                if (!_open[c].Before(moved)) break;
                _open[i] = _open[c];
                i = c;
            }
            _open[i] = moved;
            return top;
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

        private List<GridPos> Reconstruct(int end, int w)
        {
            var path = new List<GridPos>();
            for (int i = end; _parent[i] != -1; i = _parent[i]) path.Add(new GridPos(i % w, i / w));
            path.Reverse();
            return path;
        }
    }
}
