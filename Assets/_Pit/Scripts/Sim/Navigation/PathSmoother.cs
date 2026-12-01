using Pit.Sim.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Sim.Navigation
{
    /// <summary>
    /// Turns a grid path into straight segments by string pulling: from the current point, jump to the farthest
    /// candidate (cell centers, then the goal) that a body-sized sphere can sweep to without touching a wall.
    /// </summary>
    public struct PathSmoother
    {
        private const float MinSweepDistance = 1e-4f;

        private readonly CollisionWorld _collisionWorld;
        private readonly CollisionFilter _walls;

        public PathSmoother(CollisionWorld collisionWorld, CollisionLayers layers)
        {
            _collisionWorld = collisionWorld;
            _walls = layers.ForQuery(CollisionLayers.Wall);
        }

        public void Smooth(float2 start, float2 goal, in NavGridView map, NativeList<int2> cells, float bodyRadius, ref DynamicBuffer<PathWaypoint> waypoints)
        {
            waypoints.Clear();
            if (IsClear(start, goal, bodyRadius))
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
                int chosen = next;
                for (int candidate = goalIndex; candidate > next; candidate--)
                {
                    if (IsClear(current, Candidate(candidate, goal, map, cells), bodyRadius))
                    {
                        chosen = candidate;
                        break;
                    }
                }

                // The adjacent candidate is taken even if the sweep grazes a wall: the grid path is walkable
                // and physics resolves the contact.
                current = Candidate(chosen, goal, map, cells);
                waypoints.Add(new PathWaypoint { Position = current });
                next = chosen + 1;
            }
        }

        private float2 Candidate(int index, float2 goal, in NavGridView map, NativeList<int2> cells)
        {
            return index == cells.Length ? goal : map.ToWorld(cells[index]);
        }

        private bool IsClear(float2 from, float2 to, float bodyRadius)
        {
            var offset = to - from;
            float distance = math.length(offset);
            if (distance < MinSweepDistance)
            {
                return true;
            }

            var direction = new float3(offset / distance, 0f);
            return !_collisionWorld.SphereCast(new float3(from, 0f), bodyRadius, direction, distance, _walls);
        }
    }
}
