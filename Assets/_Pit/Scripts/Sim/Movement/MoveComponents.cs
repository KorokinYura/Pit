using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Movement
{
    /// <summary>When the unit's path was planned and toward which target; used to decide when to replan.</summary>
    public struct PathState : IComponentData
    {
        public uint RepathTick;
        /// <summary>The tick of the last search (one that answered without a search included).</summary>
        public uint SearchTick;
        public float2 PlannedTarget;
        /// <summary>
        /// The last search toward <see cref="PlannedTarget"/> found no path, or ran out of MovementRules.MaxSearchNodes
        /// without getting nearer than the start cell (no progress within the budget); it is not retried before RepathTick.
        /// </summary>
        public bool PathFailed;
        /// <summary>
        /// The search ran out of its node budget: the path ends short of the target, its last waypoint is that end, and
        /// the unit searches again once it gets there (not at <see cref="RepathTick"/>; sooner only when the target moves
        /// more than MovementRules.RetargetDistance from <see cref="PlannedTarget"/>). Not a failure.
        /// </summary>
        public bool IsPartial;
    }
}
