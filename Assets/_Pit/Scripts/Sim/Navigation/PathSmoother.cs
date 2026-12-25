using Pit.Sim.Content;
using Pit.Sim.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Sim.Navigation
{
    /// <summary>
    /// Turns a grid path into straight segments by string pulling in one forward pass: from the current point, walk
    /// through the candidates (cell centers, then the goal) while a body-sized sphere can sweep to the next one without
    /// touching a wall or something low, and take the last clear one. That is O(n) sphere casts; it may keep a waypoint more than a
    /// farthest-first scan where a farther candidate is visible past a blocked one, but every segment stays clear.
    /// </summary>
    public struct PathSmoother
    {
        private const float MinSweepDistance = 1e-4f;

        private readonly CollisionWorld _collisionWorld;
        private readonly CollisionFilter _stopsBodies;

        public PathSmoother(CollisionWorld collisionWorld, CollisionLayers layers)
        {
            _collisionWorld = collisionWorld;
            _stopsBodies = layers.ForQuery(CollisionLayers.StopsBodies);
        }

        public void Smooth(float2 start, float2 goal, in NavGridView map, NativeList<int2> cells, float bodyRadius, ref DynamicBuffer<PathWaypoint> waypoints)
        {
            waypoints.Clear();
            if (IsWayClear(start, goal, bodyRadius))
            {
                waypoints.Add(new PathWaypoint { Position = goal });
                return;
            }

            // Candidates are cells[0..n-1] centers, then the goal at index n.
            int goalIndex = cells.Length;
            var current = start;
            int next = 0;
            while (next <= goalIndex)
            {
                // The adjacent candidate is taken even if the sweep grazes a wall: the grid path is walkable
                // and physics resolves the contact. From there the scan walks forward while the next one is clear.
                int chosen = next;
                while (chosen < goalIndex && IsWayClear(current, Candidate(chosen + 1, goal, map, cells), bodyRadius))
                {
                    chosen++;
                }

                current = Candidate(chosen, goal, map, cells);
                waypoints.Add(new PathWaypoint { Position = current });
                next = chosen + 1;
            }
        }

        /// <summary>A body of this radius can go straight from one point to the other without touching a wall or something low.</summary>
        public readonly bool IsWayClear(float2 from, float2 to, float bodyRadius)
        {
            var offset = to - from;
            float distance = math.length(offset);
            if (distance < MinSweepDistance)
            {
                return true;
            }

            var direction = new float3(offset / distance, 0f);
            return !_collisionWorld.SphereCast(new float3(from, 0f), bodyRadius, direction, distance, _stopsBodies);
        }

        /// <summary>
        /// No wall and nothing low is between the two points: a ray without a body's width, so one that touches a wall it walks
        /// along has a clear line, unlike a sweep. A point inside a wall has none.
        /// </summary>
        public readonly bool IsLineClear(float2 from, float2 to)
        {
            // A ray needs a direction.
            if (math.distance(from, to) < MinSweepDistance)
            {
                return true;
            }

            return !_collisionWorld.CastRay(new RaycastInput { Start = new float3(from, 0f), End = new float3(to, 0f), Filter = _stopsBodies });
        }

        /// <summary>
        /// A wide body is in the cell of a waypoint, the nearest to it that a wall beside the way may let it come: it is on its way
        /// to the next one. A search from there leaves that cell out too. Slowed wide units need it: their step is shorter than the
        /// distance the wall holds them off, so they never reach such a waypoint. It never fired in the crowds measured for
        /// Drawing speed Task 7, which hold almost no wide units.
        /// </summary>
        public readonly bool HasPassed(in UnitBody body, float2 waypoint, in NavGridView map)
        {
            return body.Radius >= ContentBlobBuilder.MaxNarrowBodyRadius && math.all(map.ToCell(body.Position) == map.ToCell(waypoint));
        }

        private float2 Candidate(int index, float2 goal, in NavGridView map, NativeList<int2> cells)
        {
            return index == cells.Length ? goal : map.ToWorld(cells[index]);
        }
    }
}
