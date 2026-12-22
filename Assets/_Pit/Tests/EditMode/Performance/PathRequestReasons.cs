using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// Why the units of a test world asked for their paths, tick by tick: read from every unit's PathState and waypoints as
    /// they were before and after the tick, by the branches of UnitMovementSystem.ShouldReplan. A unit that is gone after the
    /// tick it searched in is missed.
    /// </summary>
    public sealed class PathRequestReasons
    {
        private readonly Dictionary<Entity, (PathState Path, bool HasWaypoints)> _units = new Dictionary<Entity, (PathState Path, bool HasWaypoints)>();

        /// <summary>Remembers every unit as it is; what happened before is not counted.</summary>
        public PathRequestReasons(SimTestWorld sim)
        {
            Count(sim);
        }

        /// <summary>The path requests since the last call; call it after every tick.</summary>
        public Requests Count(SimTestWorld sim)
        {
            var rules = sim.GetSingleton<MovementRules>();
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PathState>(), ComponentType.ReadOnly<PathWaypoint>());
            using var units = query.ToEntityArray(Allocator.Temp);
            using var states = query.ToComponentDataArray<PathState>(Allocator.Temp);
            var requests = default(Requests);
            var byTarget = new Dictionary<float2, int>();
            for (int i = 0; i < units.Length; i++)
            {
                var now = states[i];
                if (_units.TryGetValue(units[i], out var last) && now.SearchTick != last.Path.SearchTick)
                {
                    requests.Add(last.Path, last.HasWaypoints, now, rules);
                    byTarget[now.PlannedTarget] = byTarget.GetValueOrDefault(now.PlannedTarget) + 1;
                }

                _units[units[i]] = (now, sim.EntityManager.GetBuffer<PathWaypoint>(units[i], true).Length > 0);
            }

            requests.MostForOneTarget = byTarget.Count > 0 ? byTarget.Values.Max() : 0;
            return requests;
        }

        /// <summary>One tick's path requests by reason; each is counted under one of the first six.</summary>
        public struct Requests
        {
            /// <summary>The unit never searched before.</summary>
            public int First;
            /// <summary>The unit had no waypoints left: it stood (in range with a clear line, no order) and walks again.</summary>
            public int Dropped;
            /// <summary>RepathIntervalTicks had passed, the target within RetargetDistance of the planned one.</summary>
            public int Interval;
            /// <summary>RepathIntervalTicks had passed and the target was farther than RetargetDistance: due by either.</summary>
            public int IntervalAndTargetMoved;
            /// <summary>
            /// Before RepathTick, the target farther than RetargetDistance from the planned one (it moved, or it is another
            /// one): a longer interval would not save this request.
            /// </summary>
            public int TargetMoved;
            /// <summary>A partial leg was due (UnitMovementSystem.CheckPartialLeg).</summary>
            public int PartialLeg;
            /// <summary>
            /// Of all: the same target (moved less than RetargetDistance) searched again before RepathIntervalTicks had passed
            /// since the last search, so the path was dropped in between.
            /// </summary>
            public int Early;
            /// <summary>Of all: the most toward one point, which the chasers of one target share.</summary>
            public int MostForOneTarget;

            public void Add(in PathState last, bool hadWaypoints, in PathState now, in MovementRules rules)
            {
                bool isTargetMoved = math.distance(now.PlannedTarget, last.PlannedTarget) > rules.RetargetDistance;
                if (last.SearchTick == 0)
                {
                    First++;
                    return;
                }

                if (!isTargetMoved && now.SearchTick - last.SearchTick < (uint)rules.RepathIntervalTicks)
                {
                    Early++;
                }

                if (!hadWaypoints)
                {
                    Dropped++;
                }
                else if (last.IsPartial && !isTargetMoved)
                {
                    PartialLeg++;
                }
                else if (last.IsPartial || now.SearchTick < last.RepathTick)
                {
                    TargetMoved++;
                }
                else if (isTargetMoved)
                {
                    IntervalAndTargetMoved++;
                }
                else
                {
                    Interval++;
                }
            }

            public string Describe()
            {
                return $"interval {Interval}, interval and target moved {IntervalAndTargetMoved}, target moved {TargetMoved}, path dropped {Dropped}, first path {First}, partial leg {PartialLeg}";
            }
        }
    }
}
