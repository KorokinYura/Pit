using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The one question whether a unit's way leads round something: read from the waypoints movement already follows, so it costs no
    /// search and no ray. Shared by ChaseMemory and Stands. Whoever owns one creates it in OnCreate and updates it with its own lookups.
    /// </summary>
    public struct PlannedWay
    {
        private ComponentLookup<PathState> _paths;
        private BufferLookup<PathWaypoint> _waypoints;
        private float _retargetDistance;
        private float _longShare;

        public PlannedWay(ref SystemState state)
        {
            _paths = state.GetComponentLookup<PathState>(true);
            _waypoints = state.GetBufferLookup<PathWaypoint>(true);
            _retargetDistance = 0f;
            _longShare = 0f;
        }

        public void Update(ref SystemState state, in DecisionRules decisions, in MovementRules movement)
        {
            _paths.Update(ref state);
            _waypoints.Update(ref state);
            _retargetDistance = movement.RetargetDistance;
            _longShare = 1f + decisions.DetourPercent / 100f;
        }

        /// <summary>Movement has planned the unit's way to where the target is. Not in the tick it sets out: movement comes after the decisions.</summary>
        public bool LeadsTo(Entity unit, float2 targetPosition)
        {
            if (_waypoints[unit].Length == 0)
            {
                return false;
            }

            var path = _paths.GetRefRO(unit);
            return !path.ValueRO.PathFailed && math.distance(path.ValueRO.PlannedTarget, targetPosition) <= _retargetDistance;
        }

        /// <summary>The search for the way ran out: it ends short of the target.</summary>
        public bool IsPartial(Entity unit)
        {
            return _paths.GetRefRO(unit).ValueRO.IsPartial;
        }

        /// <summary>
        /// The way ahead is longer than the straight line by more than DecisionRules.DetourPercent. That line is measured to the path's
        /// end, so a target that moved since makes no false detour. Most units walk straight, on a single waypoint, and end the question
        /// there.
        /// </summary>
        /// <param name="length">The way ahead; 0 when it isn't long.</param>
        public bool IsLong(Entity unit, float2 position, out float length)
        {
            length = 0f;
            var waypoints = _waypoints[unit];
            if (waypoints.Length <= 1)
            {
                return false;
            }

            float way = default(PathLength).From(position, waypoints);
            float straight = math.distance(position, waypoints[waypoints.Length - 1].Position);
            if (way <= straight * _longShare)
            {
                return false;
            }

            length = way;
            return true;
        }
    }
}
