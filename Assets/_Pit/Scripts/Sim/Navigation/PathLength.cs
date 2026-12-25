using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Navigation
{
    /// <summary>The way left on a path: from the position to the first waypoint, then along the waypoints to the last.</summary>
    public readonly struct PathLength
    {
        /// <summary>0 without waypoints.</summary>
        public float From(float2 position, DynamicBuffer<PathWaypoint> waypoints)
        {
            float length = 0f;
            var last = position;
            for (int i = 0; i < waypoints.Length; i++)
            {
                length += math.distance(last, waypoints[i].Position);
                last = waypoints[i].Position;
            }

            return length;
        }
    }
}
