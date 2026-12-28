using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Movement
{
    /// <summary>When the unit's path was planned and toward which target; used to decide when to replan.</summary>
    public struct PathState : IComponentData
    {
        /// <summary>When the path is checked next, and from when on a failed search is tried again.</summary>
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
        /// The search ran out of its node budget: the path ends short of the target and its last waypoint is that end. The
        /// unit searches again once it has walked half the leg (<see cref="HalfLegLength"/>) or reached its end, when the
        /// target moves more than MovementRules.RetargetDistance from <see cref="PlannedTarget"/>, or at
        /// <see cref="RepathTick"/> only when it made no progress since the last check (<see cref="ProgressRemaining"/>).
        /// Not a failure.
        /// </summary>
        public bool IsPartial;
        /// <summary>
        /// In its last movement step a stun, a swing, a push or a charge held the unit from its own way, so standing still it is not
        /// stuck, and flying or running over its target it has not arrived. Still true in the decisions of the first tick after, whose velocity is
        /// that step's.
        /// </summary>
        public bool IsHeld
        {
            readonly get => (_marks & HeldMark) != 0;
            set => _marks = (byte)(value ? _marks | HeldMark : _marks & ~HeldMark);
        }

        /// <summary>
        /// A push or a charge has moved the unit since its last search, so its next waypoint may be behind a wall: with a path
        /// left it searches in its first free step, also when a stun or a swing follows first.
        /// </summary>
        public bool WasCarried;
        /// <summary>IsHeld and FailedChecks share a byte: with a fifth bool a chunk would hold too few enemies (TauntTests.Enemy_ChunkHoldsSixteen).</summary>
        private byte _marks;
        /// <summary>
        /// Partial path only: half the leg's length along its waypoints, from where it was planned. Once the way left is
        /// at most this (and MovementRules.RepathIntervalTicks have passed since <see cref="SearchTick"/>), the leg's middle
        /// is passed and the unit searches again. 0 when the search led to the previous leg's end again (a dead end deeper
        /// than the budget): the unit then walks to the end instead of halving the leg again.
        /// </summary>
        public float HalfLegLength;
        /// <summary>Partial path only: the leg's end, the last waypoint (a cell center), compared with the next leg's.</summary>
        public float2 PartialEnd;
        /// <summary>
        /// The way left along the waypoints at the last progress check (the search that found the path, then every
        /// <see cref="RepathTick"/>). Less than MovementRules.StuckDistance shorter at the next check means no progress.
        /// </summary>
        public float ProgressRemaining;
        /// <summary>
        /// The last <see cref="ChecksUntilStuck"/> progress checks of this walk found none: something, mostly other bodies, holds the unit
        /// up. It stays so until the next check that finds progress, a search for any other reason, a step in which the unit
        /// stands, is held or pushed, or a way to another place.
        /// </summary>
        public readonly bool IsStuck => FailedChecks >= ChecksUntilStuck;

        /// <summary>How many progress checks of this walk in a row found none, counted up to <see cref="ChecksUntilStuck"/>.</summary>
        public int FailedChecks
        {
            readonly get => _marks >> FailedChecksShift;
            set => _marks = (byte)((_marks & HeldMark) | (math.min(value, ChecksUntilStuck) << FailedChecksShift));
        }

        /// <summary>One alone may be an ally that is about to step aside.</summary>
        private const int ChecksUntilStuck = 2;
        private const byte HeldMark = 1;
        private const int FailedChecksShift = 1;
    }
}
