using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// Why the units of a test world asked for their paths, tick by tick: read from every unit's PathState, waypoints and
    /// position as they were before and after the tick, by the branches of UnitMovementSystem. Whether a unit on a complete path
    /// is stuck the counter works out itself, by the movement's rule: the way left at this RepathTick against
    /// PathState.ProgressRemaining, the way left at the last check. As in the movement, the way left and the ray leave out the
    /// waypoint that a wide body has passed. A unit that is gone after the tick it searched in is missed.
    /// </summary>
    public sealed class PathRequestReasons
    {
        private readonly Dictionary<Entity, Seen> _units = new Dictionary<Entity, Seen>();

        /// <summary>
        /// Remembers every unit as it is; what happened before is not counted. Whether a push or a charge has moved a unit since
        /// its last search is unknown then, so start some ticks before those that matter.
        /// </summary>
        public PathRequestReasons(SimTestWorld sim)
        {
            Count(sim);
        }

        /// <summary>The path requests since the last call; call it after every tick.</summary>
        public Requests Count(SimTestWorld sim)
        {
            var rules = sim.GetSingleton<MovementRules>();
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PathState>(), ComponentType.ReadOnly<PathWaypoint>(), ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<BodyRadius>(), ComponentType.ReadOnly<LocationId>());
            using var units = query.ToEntityArray(Allocator.Temp);
            using var states = query.ToComponentDataArray<PathState>(Allocator.Temp);
            using var transforms = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            using var radii = query.ToComponentDataArray<BodyRadius>(Allocator.Temp);
            var maps = Maps(sim);
            // Asked for walls and water alone, which stand still, so the last tick's world does.
            var smoother = new PathSmoother(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld, default(CollisionLayers));
            var requests = default(Requests);
            var byTarget = new Dictionary<float2, int>();
            for (int i = 0; i < units.Length; i++)
            {
                var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(units[i], true);
                var position = transforms[i].Position.xy;
                // The movement drops a waypoint that a wide body has passed before it measures at RepathTick.
                bool hasPassed = waypoints.Length > 1 && smoother.HasPassed(new UnitBody(position, radii[i].Value), waypoints[0].Position,
                    maps[sim.EntityManager.GetSharedComponent<LocationId>(units[i]).Index]);
                int next = hasPassed ? 1 : 0;
                var now = new Seen
                {
                    Path = states[i],
                    HasWaypoints = waypoints.Length > 0,
                    NextWaypoint = waypoints.Length > 0 ? waypoints[next].Position : position,
                    Position = position,
                    WayLeft = CalculateWayLeft(position, waypoints, next),
                    IsCarried = IsCarried(sim.EntityManager, units[i]),
                };
                if (_units.TryGetValue(units[i], out var last))
                {
                    if (now.Path.SearchTick != last.Path.SearchTick)
                    {
                        Add(ref requests, last, now.Path, rules, smoother);
                        byTarget[now.Path.PlannedTarget] = byTarget.GetValueOrDefault(now.Path.PlannedTarget) + 1;
                    }
                    else
                    {
                        now.IsCarried |= last.IsCarried;
                    }
                }

                _units[units[i]] = now;
            }

            requests.MostForOneTarget = byTarget.Count > 0 ? byTarget.Values.Max() : 0;
            return requests;
        }

        /// <summary>Counts one request under its reason: the unit as it was before the tick, its path after it.</summary>
        private void Add(ref Requests requests, in Seen last, in PathState now, in MovementRules rules, in PathSmoother smoother)
        {
            if (last.Path.SearchTick == 0)
            {
                requests.First++;
                return;
            }

            float shift = math.distance(now.PlannedTarget, last.Path.PlannedTarget);
            bool isTargetMoved = shift > rules.RetargetDistance;
            if (!last.HasWaypoints && !isTargetMoved && now.SearchTick - last.Path.SearchTick < (uint)rules.RepathIntervalTicks)
            {
                requests.Early++;
            }

            if (!last.HasWaypoints)
            {
                requests.Dropped++;
            }
            else if (isTargetMoved && !last.Path.IsPartial && now.SearchTick >= last.Path.RepathTick)
            {
                requests.IntervalAndTargetMoved++;
            }
            else if (isTargetMoved)
            {
                requests.TargetMoved++;
            }
            else if (last.IsCarried)
            {
                requests.AfterPush++;
            }
            else if (last.Path.IsPartial)
            {
                requests.PartialLeg++;
            }
            else if (shift > rules.WaypointReachDistance)
            {
                requests.IntervalTargetShifted++;
            }
            else if (rules.IsStuck(last.Path.ProgressRemaining, last.WayLeft))
            {
                requests.IntervalStuck++;
            }
            else if (!smoother.IsLineClear(last.Position, last.NextWaypoint))
            {
                requests.IntervalWallInTheWay++;
            }
            else
            {
                requests.IntervalProgressing++;
            }
        }

        /// <summary>The map of every location, by Location.Index.</summary>
        private Dictionary<int, NavGridView> Maps(SimTestWorld sim)
        {
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var locations = query.ToComponentDataArray<Location>(Allocator.Temp);
            return locations.ToArray().ToDictionary(location => location.Index, location => new NavGridView(content, location.ContentIndex, location.Origin));
        }

        /// <summary>UnitMovementSystem's way left: from the position to the next waypoint, then along those after it. 0 without any.</summary>
        private float CalculateWayLeft(float2 position, DynamicBuffer<PathWaypoint> waypoints, int next)
        {
            float length = 0f;
            for (int i = next; i < waypoints.Length; i++)
            {
                length += math.distance(position, waypoints[i].Position);
                position = waypoints[i].Position;
            }

            return length;
        }

        /// <summary>The next movement step is a push's or a charge's.</summary>
        private bool IsCarried(EntityManager entityManager, Entity unit)
        {
            return (entityManager.HasComponent<Push>(unit) && entityManager.IsComponentEnabled<Push>(unit))
                || (entityManager.HasComponent<Charge>(unit) && entityManager.IsComponentEnabled<Charge>(unit) && !entityManager.GetComponentData<Charge>(unit).IsCancelled);
        }

        /// <summary>A unit after a tick, which is what UnitMovementSystem finds in the next one.</summary>
        private struct Seen
        {
            public PathState Path;
            public bool HasWaypoints;
            public float2 NextWaypoint;
            public float2 Position;
            public float WayLeft;
            /// <summary>A push or a charge has moved it since its last search, or is about to.</summary>
            public bool IsCarried;
        }

        /// <summary>One tick's path requests by reason, or many ticks' together; each is counted under one of the first ten.</summary>
        public struct Requests
        {
            /// <summary>The unit never searched before.</summary>
            public int First;
            /// <summary>The unit had no waypoints left: it stood (in range with a clear line, no order) and walks again.</summary>
            public int Dropped;
            /// <summary>
            /// RepathIntervalTicks had passed on a complete path, the target within WaypointReachDistance of the planned one, the
            /// unit nearer to it and no wall before its next waypoint: nothing asks for this one but the timer. Always 0, since the
            /// movement only moves its check on then; more says that it searches for nothing again.
            /// </summary>
            public int IntervalProgressing;
            /// <summary>
            /// RepathIntervalTicks had passed on a complete path, the target farther than WaypointReachDistance from the planned
            /// one, but within RetargetDistance; the unit may be stuck too.
            /// </summary>
            public int IntervalTargetShifted;
            /// <summary>RepathIntervalTicks had passed on a complete path, the target stood and the unit made no progress (MovementRules.IsStuck).</summary>
            public int IntervalStuck;
            /// <summary>
            /// RepathIntervalTicks had passed on a complete path, the target stood and the unit got on, but a wall was between its
            /// center and its next waypoint: other bodies shoved it around a corner.
            /// </summary>
            public int IntervalWallInTheWay;
            /// <summary>RepathIntervalTicks had passed and the target was farther than RetargetDistance: due by either.</summary>
            public int IntervalAndTargetMoved;
            /// <summary>
            /// Before RepathTick, the target farther than RetargetDistance from the planned one (it moved, or it is another
            /// one): a longer interval would not save this request.
            /// </summary>
            public int TargetMoved;
            /// <summary>
            /// The first search since a push or a charge moved the unit, on a path it still had, the target within RetargetDistance
            /// of the planned one: asked for in its first free step, whatever RepathTick says.
            /// </summary>
            public int AfterPush;
            /// <summary>A partial leg was due (UnitMovementSystem.CheckPath).</summary>
            public int PartialLeg;
            /// <summary>
            /// Of the dropped: the same target (moved less than RetargetDistance) searched again before RepathIntervalTicks had
            /// passed since the last search.
            /// </summary>
            public int Early;
            /// <summary>Of all: the most toward one point in one tick, which the chasers of one target share.</summary>
            public int MostForOneTarget;

            public readonly int Total => First + Dropped + IntervalProgressing + IntervalTargetShifted + IntervalStuck + IntervalWallInTheWay + IntervalAndTargetMoved + TargetMoved + AfterPush + PartialLeg;

            /// <summary>These and another tick's together.</summary>
            public readonly Requests Plus(in Requests other)
            {
                return new Requests
                {
                    First = First + other.First,
                    Dropped = Dropped + other.Dropped,
                    IntervalProgressing = IntervalProgressing + other.IntervalProgressing,
                    IntervalTargetShifted = IntervalTargetShifted + other.IntervalTargetShifted,
                    IntervalStuck = IntervalStuck + other.IntervalStuck,
                    IntervalWallInTheWay = IntervalWallInTheWay + other.IntervalWallInTheWay,
                    IntervalAndTargetMoved = IntervalAndTargetMoved + other.IntervalAndTargetMoved,
                    TargetMoved = TargetMoved + other.TargetMoved,
                    AfterPush = AfterPush + other.AfterPush,
                    PartialLeg = PartialLeg + other.PartialLeg,
                    Early = Early + other.Early,
                    MostForOneTarget = math.max(MostForOneTarget, other.MostForOneTarget),
                };
            }

            public readonly string Describe()
            {
                return string.Join(", ", ByReason().Select(reason => $"{reason.Name} {reason.Count}"));
            }

            /// <summary>The same with each reason's share of all.</summary>
            public readonly string DescribeShares()
            {
                double all = math.max(Total, 1);
                return $"{Total} in all: " + string.Join(", ", ByReason().Select(reason => $"{reason.Name} {reason.Count} ({100.0 * reason.Count / all:F1} %)"));
            }

            private readonly (string Name, int Count)[] ByReason()
            {
                return new[]
                {
                    ("interval, progressing toward a standing target", IntervalProgressing),
                    ("interval, target shifted", IntervalTargetShifted),
                    ("interval, stuck", IntervalStuck),
                    ("interval, wall in the way", IntervalWallInTheWay),
                    ("interval and target moved", IntervalAndTargetMoved),
                    ("target moved", TargetMoved),
                    ("path dropped", Dropped),
                    ("first path", First),
                    ("after a push or a charge", AfterPush),
                    ("partial leg", PartialLeg),
                };
            }
        }
    }
}
