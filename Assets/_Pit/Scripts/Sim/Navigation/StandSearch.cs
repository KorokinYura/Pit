using Pit.Sim.Combat;
using Pit.Sim.Physics;
using Unity.Collections;
using Unity.Mathematics;

namespace Pit.Sim.Navigation
{
    /// <summary>
    /// Finds the nearest cell by the way walked from whose center a skill covers a target: in range, not too near, nobody in the
    /// way there, the line clear (asked last, a ray). Best-first over the walkability grid with GridPathfinder's steps, costs and heap:
    /// a cell's score is the way walked to it plus the least way from there into the range, so the first cell it closes that covers
    /// the target is the nearest. The estimate never exceeds the true way left (<see cref="Estimate"/>). It ends early when every cell
    /// in range that can be walked to has been refused, so a target nobody can reach costs little more than the cells around it.
    /// </summary>
    public struct StandSearch
    {
        /// <summary>
        /// The least a way costs a tile of straight line: 14 for a diagonal step of the square root of 2 tiles is 9.8995, any other way
        /// costs more. Rounded down.
        /// </summary>
        private const float LeastCostPerTile = 9.89f;

        /// <summary>Taken off the straight line for what positions are rounded by, far from the world's origin.</summary>
        private const float RoundingMargin = 0.01f;

        public UnitBody User;
        public UnitBody Target;
        /// <summary>The skill's, already less what the walk may end short of the cell's center.</summary>
        public SkillReach Reach;
        public ShotLine Line;
        /// <summary>The others that stand, or will, where they may be in the way of a stand.</summary>
        public NativeArray<UnitBody> Taken;
        /// <summary>By how much two bodies may overlap there and nobody is in the way: a walk may end that far beside the center.</summary>
        public float TouchDistance;
        /// <summary>Only a stand with a way shorter than this, in the pathfinder's cost, is worth it.</summary>
        public int MaxCost;
        /// <summary>What it may cost: the cells it closes and the lines it asks for together. A ray costs less than a cell.</summary>
        public int MaxCells;
        /// <summary>With no free cell to stand on, the nearest that another unit takes up will do.</summary>
        public bool MayTakeHeld;
        /// <summary><see cref="FailedCell"/> doesn't count.</summary>
        public bool HasFailedCell;
        public int2 FailedCell;
        /// <summary>How many lines the search asked for; written by <see cref="Find"/>.</summary>
        public int Rays;
        /// <summary>The cell found is one that another unit takes up; written by <see cref="Find"/>.</summary>
        public bool IsHeld;

        /// <summary>From how far off, center to center, the target is still in range.</summary>
        private float CenterRange => Reach.Range + User.Radius + Target.Radius;

        /// <summary>
        /// Found: the cell to stand on. NotFound: there is none worth it. Partial: MaxCells ran out; the cell is the closed one the
        /// range is nearest to (ties: the one closed first).
        /// </summary>
        public PathResult Find(in NavGridView map, ref PathScratch scratch, out int2 cell)
        {
            IsHeld = false;
            var result = FindFree(map, ref scratch, out cell, out var held);
            if (result == PathResult.Found || !IsHeld)
            {
                IsHeld = false;
                return result;
            }

            cell = held;
            return PathResult.Found;
        }

        /// <param name="held">The nearest cell that would do but for the unit on it; read only with IsHeld.</param>
        private PathResult FindFree(in NavGridView map, ref PathScratch scratch, out int2 cell, out int2 held)
        {
            cell = default;
            held = default;
            Rays = 0;
            scratch.LastClosedCount = 0;
            var start = map.ToCell(User.Position);
            var size = map.Size;
            int candidatesLeft = math.any(start < 0) || math.any(start >= size) ? 0 : CountCandidates(map, start);
            if (candidatesLeft == 0)
            {
                return PathResult.NotFound;
            }

            scratch.EnsureCapacity(size.x * size.y);
            uint stamp = scratch.BeginSearch();
            var costs = scratch.Costs;
            var stamps = scratch.Stamps;
            var closed = scratch.ClosedStamps;
            var grid = new GridPathfinder();
            int startIndex = start.y * size.x + start.x;
            int sequence = 0;
            costs[startIndex] = 0;
            stamps[startIndex] = stamp;
            int startEstimate = Estimate(map, start);
            grid.Push(ref scratch.Open, new GridPathfinder.OpenNode { Index = startIndex, Score = startEstimate, Estimate = startEstimate, Sequence = sequence++ });
            int nearestEstimate = int.MaxValue;
            while (scratch.Open.Length > 0)
            {
                var node = grid.Pop(ref scratch.Open);
                if (closed[node.Index] == stamp)
                {
                    continue;
                }

                if (node.Score >= MaxCost)
                {
                    // No way left to look at is shorter.
                    return PathResult.NotFound;
                }

                if (scratch.LastClosedCount + Rays >= MaxCells)
                {
                    return PathResult.Partial;
                }

                closed[node.Index] = stamp;
                scratch.LastClosedCount++;
                var current = new int2(node.Index % size.x, node.Index / size.x);
                if (IsCandidate(map, current))
                {
                    if (Covers(map, current, ref held))
                    {
                        cell = current;
                        return PathResult.Found;
                    }

                    candidatesLeft--;
                    if (candidatesLeft == 0)
                    {
                        return PathResult.NotFound;
                    }
                }

                if (node.Estimate < nearestEstimate)
                {
                    nearestEstimate = node.Estimate;
                    cell = current;
                }

                for (int direction = 0; direction < GridPathfinder.DirectionCount; direction++)
                {
                    if (!grid.TryStep(map, current, direction, out var next, out int stepCost))
                    {
                        continue;
                    }

                    int nextIndex = next.y * size.x + next.x;
                    int cost = costs[node.Index] + stepCost;
                    if (closed[nextIndex] == stamp || (stamps[nextIndex] == stamp && cost >= costs[nextIndex]))
                    {
                        continue;
                    }

                    costs[nextIndex] = cost;
                    stamps[nextIndex] = stamp;
                    int estimate = Estimate(map, next);
                    grid.Push(ref scratch.Open, new GridPathfinder.OpenNode { Index = nextIndex, Score = cost + estimate, Estimate = estimate, Sequence = sequence++ });
                }
            }

            return PathResult.NotFound;
        }

        /// <summary>
        /// The least the way from the cell into the range costs. Every step costs at least <see cref="LeastCostPerTile"/> for each tile
        /// of straight line it covers, and the range begins no nearer than its circle around the target, so no way there is cheaper. A
        /// step never lowers it by more than the step costs either, so a cell's first closing is its cheapest.
        /// </summary>
        private int Estimate(in NavGridView map, int2 cell)
        {
            float away = math.distance(map.ToWorld(cell), Target.Position) - CenterRange - RoundingMargin;
            return (int)(math.max(0f, away) * LeastCostPerTile);
        }

        /// <summary>
        /// How many cells a path leads to are in range, whoever stands there and the line aside. A body shoved onto a blocked cell is in no
        /// region, so for it all of them count.
        /// </summary>
        private int CountCandidates(in NavGridView map, int2 start)
        {
            bool isInRegion = map.IsWalkable(start);
            float range = CenterRange;
            var low = math.max(map.ToCell(Target.Position - range), int2.zero);
            var high = math.min(map.ToCell(Target.Position + range), map.Size - 1);
            int count = 0;
            for (int y = low.y; y <= high.y; y++)
            {
                for (int x = low.x; x <= high.x; x++)
                {
                    var cell = new int2(x, y);
                    if (IsCandidate(map, cell) && (!isInRegion || map.AreConnected(start, cell)))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private UnitBody At(in NavGridView map, int2 cell)
        {
            return new UnitBody(map.ToWorld(cell), User.Radius);
        }

        private bool IsCandidate(in NavGridView map, int2 cell)
        {
            var there = At(map, cell);
            return map.IsWalkable(cell) && !(HasFailedCell && math.all(cell == FailedCell)) && Reach.IsInRange(there, Target) && !Reach.IsTooClose(there, Target);
        }

        private bool Covers(in NavGridView map, int2 cell, ref int2 held)
        {
            var there = At(map, cell);
            bool isTaken = IsTaken(there);
            if (isTaken && (!MayTakeHeld || IsHeld))
            {
                return false;
            }

            Rays += Reach.NeedsLine ? 1 : 0;
            bool isClear = Reach.HasClearLine(there, Target, Line);
            if (isTaken && isClear)
            {
                IsHeld = true;
                held = cell;
            }

            return isClear && !isTaken;
        }

        /// <summary>Another unit stands, or will, where the user's body would have to be.</summary>
        private bool IsTaken(in UnitBody there)
        {
            for (int i = 0; i < Taken.Length; i++)
            {
                if (math.distance(there.Position, Taken[i].Position) < there.Radius + Taken[i].Radius - TouchDistance)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
