using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Movement
{
    /// <summary>Singleton with movement balance values and formulas.</summary>
    public struct MovementRules : IComponentData
    {
        /// <summary>World units per second at MoveSpeed 100.</summary>
        public float BaseMoveSpeed;
        /// <summary>
        /// A moving unit checks its path every this many ticks (PathState.RepathTick), and searches again when its target moved
        /// a little, it is stuck or, on a complete path, a wall or something low is in the way; a failed search is tried again after as many.
        /// </summary>
        public int RepathIntervalTicks;
        /// <summary>How close counts as reached, both for waypoints and for the stop point.</summary>
        public float WaypointReachDistance;
        /// <summary>A target that moved farther than this from the planned one is replanned right away.</summary>
        public float RetargetDistance;
        /// <summary>Edge distance at which a moving unit waits for a moving unit ahead of it with a smaller PersistentId.</summary>
        public float YieldDistance;
        /// <summary>
        /// Extra reach of unit sensor queries: the collision world is built by the previous physics step, so a unit may
        /// have moved up to about one step's distance since. At least the speed of the fastest unit, a knocked back or charging one
        /// too, times the tick length.
        /// </summary>
        public float SensorMargin;
        /// <summary>Gap between neighbouring bodies when a group is placed in formation at a location's entry point.</summary>
        public float FormationGap;
        /// <summary>
        /// How many cells one path search may close (expand). A search that runs out first returns a partial path toward
        /// the target; the unit walks it and searches again past the leg's middle, at its end, or when stuck
        /// (<see cref="StuckDistance"/>).
        /// </summary>
        public int MaxSearchNodes;
        /// <summary>
        /// A unit whose way left along its path shrank by less than this since the last RepathTick made no progress (held
        /// against a wall or blocked) and searches again.
        /// </summary>
        public float StuckDistance;

        /// <summary>World units per second a knocked back unit flies at, at most (<see cref="CalculatePush"/>).</summary>
        public float PushSpeed;

        /// <summary>
        /// The edge distance to its target within which a charge has arrived. More than an ordinary walker's step in a tick, since
        /// the target steps after the runner aimed.
        /// </summary>
        public float ChargeStopDistance;

        /// <summary>
        /// True when the way left along a path shrank by less than <see cref="StuckDistance"/> from
        /// <paramref name="lastRemaining"/> (the last progress check) to <paramref name="remaining"/>: no progress.
        /// </summary>
        public readonly bool IsStuck(float lastRemaining, float remaining)
        {
            return lastRemaining - remaining < StuckDistance;
        }

        /// <summary>World units per second for a MoveSpeed stat given in percent.</summary>
        public float CalculateMoveSpeed(int moveSpeedPercent)
        {
            return BaseMoveSpeed * moveSpeedPercent / 100f;
        }

        /// <summary>
        /// The knockback of a hit that lands in this tick: the whole distance over the fewest whole ticks from the next one on
        /// that keep it within <see cref="PushSpeed"/>.
        /// </summary>
        /// <param name="direction">A unit vector.</param>
        /// <param name="distance">Above 0.</param>
        /// <param name="deltaTime">The length of a tick, in seconds.</param>
        public Push CalculatePush(float2 direction, float distance, uint tick, float deltaTime)
        {
            int ticks = (int)math.ceil(distance / (PushSpeed * deltaTime));
            return new Push { Velocity = direction * (distance / (ticks * deltaTime)), EndTick = tick + (uint)ticks };
        }

        /// <summary>
        /// How far the body's center still has to travel to its stop point; the unit has arrived once this is at most
        /// <see cref="WaypointReachDistance"/>. A positive stop distance is the edge distance from the body to the target
        /// that must not be exceeded, so the stop point lies <see cref="WaypointReachDistance"/> inside it;
        /// zero means standing on the target point.
        /// </summary>
        public float CalculateDistanceToStop(in UnitBody body, float2 targetPosition, float stopDistance)
        {
            return stopDistance > 0f
                ? body.EdgeDistanceTo(targetPosition) - stopDistance + WaypointReachDistance
                : math.distance(body.Position, targetPosition);
        }
    }
}
