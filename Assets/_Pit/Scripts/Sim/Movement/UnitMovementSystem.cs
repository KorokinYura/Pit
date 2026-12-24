using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Movement
{
    /// <summary>
    /// Steers every living unit by setting its PhysicsVelocity; Unity Physics then moves the bodies and keeps them
    /// out of walls and each other. A unit with an enabled MoveIntent follows a smoothed A* path; on arrival or without a
    /// path the intent is disabled. The walls and the water never change, so a complete path toward a target that stands stays the shortest:
    /// it is searched again when the target moves more than RetargetDistance, at RepathTick only when the target moved more than
    /// WaypointReachDistance, the unit made no progress (StuckDistance) or a wall or deep water is in the way of its next waypoint, and in the
    /// first free step after a push or a charge, a partial one too.
    /// A swinging unit (Swing enabled) stands still and keeps its MoveIntent and path for after the impact;
    /// so does a stunned one (Stunned), for after the stun. Before both, a pushed unit (Push enabled) has the push's
    /// velocity up to its EndTick and keeps them too; the push is disabled once its location is done in that tick.
    /// One on its charge (Charge enabled, not broken off) keeps them as well and runs straight at its target at the skill's
    /// ChargeSpeed, whatever its own speed, without a path; ChargeSystem ends the charge.
    /// A search that runs out of MovementRules.MaxSearchNodes gives a partial path toward its end (the last waypoint stays
    /// that cell's center, not the target); the unit searches again once it has walked half the leg and
    /// RepathIntervalTicks have passed since its last search, when it reaches the leg's end, when the target moves, or at
    /// RepathTick only when it made no progress along the leg (StuckDistance), so a long walk costs about one search per
    /// half-leg. A search that leads to the last leg's end again (the same-end guard: a dead end deeper than the budget)
    /// gets no middle, so the unit walks to that end. Searches run one at a time and share one PathScratch, sized to the
    /// largest location's grid.
    /// A moving unit waits while a moving unit with a smaller PersistentId touches it from ahead, so crowds in narrow
    /// passages file through instead of wedging. Units are processed per location in registry order, then by
    /// PersistentId, so the result is deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup), OrderFirst = true)]
    public partial struct UnitMovementSystem : ISystem
    {
        private EntityQuery _units;
        private ComponentLookup<PersistentId> _persistentIds;
        private ComponentLookup<Location> _locations;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<Dead> _dead;
        private ComponentLookup<Team> _teams;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<MoveIntent> _moveIntents;
        private ComponentLookup<PathState> _paths;
        private ComponentLookup<PhysicsVelocity> _velocities;
        private ComponentLookup<Push> _pushes;
        private BusyUnits _busy;
        private StunnedUnits _stunned;
        private BufferLookup<PathWaypoint> _waypoints;
        private PathScratch _scratch;
        private PathSearchCounts _searches;

        /// <summary>
        /// Read-only diagnostics: a copy of the search memory every unit's path search reuses (one search at a time, units
        /// in their fixed order), for checking it is not reallocated. Never search with it or dispose it: the copy's
        /// LastStamp does not follow the system's, so a search through it would leave stamps that corrupt later searches.
        /// </summary>
        public readonly PathScratch Scratch => _scratch;

        /// <summary>Read-only diagnostics: what the latest update's path searches cost. Never used for work.</summary>
        public readonly PathSearchCounts LastSearches => _searches;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _units = SystemAPI.QueryBuilder()
                .WithAll<LocationId, PersistentId, LocalTransform, BodyRadius, FinalStats>()
                .WithAllRW<PathState, PathWaypoint>()
                .WithAllRW<PhysicsVelocity>()
                .WithPresentRW<MoveIntent>()
                .WithPresentRW<Push>()
                .WithPresent<Swing, Stunned>()
                .WithDisabled<Dead>()
                .Build();
            state.RequireForUpdate(_units);
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<PhysicsWorldSingleton>();

            _persistentIds = state.GetComponentLookup<PersistentId>(true);
            _locations = state.GetComponentLookup<Location>(true);
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _radii = state.GetComponentLookup<BodyRadius>(true);
            _dead = state.GetComponentLookup<Dead>(true);
            _teams = state.GetComponentLookup<Team>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _moveIntents = state.GetComponentLookup<MoveIntent>();
            _paths = state.GetComponentLookup<PathState>();
            _velocities = state.GetComponentLookup<PhysicsVelocity>();
            _pushes = state.GetComponentLookup<Push>();
            _busy = new BusyUnits(ref state);
            _stunned = new StunnedUnits(ref state);
            _waypoints = state.GetBufferLookup<PathWaypoint>();
            _scratch = new PathScratch(0);
        }

        [BurstCompile]
        public void OnDestroy(ref SystemState state)
        {
            _scratch.Dispose();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread work on bodies and on the previous tick's physics world.
            state.CompleteDependency();
            UpdateLookups(ref state);

            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var layers = default(CollisionLayers);
            var rules = SystemAPI.GetSingleton<MovementRules>();
            var step = new StepContext
            {
                Rules = rules,
                Tick = SystemAPI.GetSingleton<SimClock>().Tick,
                DeltaTime = SystemAPI.Time.DeltaTime,
                CollisionWorld = collisionWorld,
                Smoother = new PathSmoother(collisionWorld, layers),
                Sensor = new UnitSensor(collisionWorld, rules.SensorMargin, _persistentIds, _dead, _radii, _transforms),
                Living = new LivingUnits(_teams, _dead, state.EntityManager),
                Content = content,
                Cells = new NativeList<int2>(64, Allocator.Temp),
                Neighbors = new NativeList<SensedUnit>(16, Allocator.Temp),
                EndedPushes = new NativeList<Entity>(16, Allocator.Temp),
            };
            var comparer = new PersistentIdComparer(_persistentIds);
            EnsureScratchFits(content, registry);
            _searches = default;

            for (int index = 0; index < registry.Count; index++)
            {
                var location = _locations[registry.GetLocation(index)];
                var map = new NavGridView(content, location.ContentIndex, location.Origin);
                _units.SetSharedComponentFilter(new LocationId { Index = location.Index });
                var units = _units.ToEntityArray(Allocator.Temp);
                units.Sort(comparer);
                for (int i = 0; i < units.Length; i++)
                {
                    MoveUnit(units[i], map, ref step);
                }

                EndPushes(ref step);
                units.Dispose();
            }

            _units.ResetFilter();
            step.Cells.Dispose();
            step.Neighbors.Dispose();
            step.EndedPushes.Dispose();
        }

        /// <summary>Grows the search memory to the largest open location's grid; it is reallocated only when that grows.</summary>
        private void EnsureScratchFits(BlobAssetReference<ContentBlob> content, in LocationLookup registry)
        {
            int largest = 0;
            for (int index = 0; index < registry.Count; index++)
            {
                var size = content.Value.Locations[_locations[registry.GetLocation(index)].ContentIndex].Size;
                largest = math.max(largest, size.x * size.y);
            }

            _scratch.EnsureCapacity(largest);
        }

        private void UpdateLookups(ref SystemState state)
        {
            _persistentIds.Update(ref state);
            _locations.Update(ref state);
            _transforms.Update(ref state);
            _radii.Update(ref state);
            _dead.Update(ref state);
            _teams.Update(ref state);
            _finalStats.Update(ref state);
            _moveIntents.Update(ref state);
            _paths.Update(ref state);
            _velocities.Update(ref state);
            _pushes.Update(ref state);
            _busy.Update(ref state);
            _stunned.Update(ref state);
            _waypoints.Update(ref state);
        }

        private void MoveUnit(Entity unit, in NavGridView map, ref StepContext step)
        {
            bool isHeld = _busy.IsBusy(unit) || _stunned.Contains(unit);
            bool isPushed = _pushes.IsComponentEnabled(unit);
            // A stun has broken the charge off as it landed (ActionBreaker), so whoever still charges isn't stunned.
            var charge = default(Charge);
            bool isCharging = isHeld && _busy.TryGetCharge(unit, out charge);
            var path = _paths[unit];
            bool wasCarried = path.WasCarried || isPushed || isCharging;
            if (path.IsHeld != isHeld || path.WasCarried != wasCarried)
            {
                path.IsHeld = isHeld;
                path.WasCarried = wasCarried;
                _paths[unit] = path;
            }

            if (isPushed)
            {
                FollowPush(unit, ref step);
                return;
            }

            if (isHeld)
            {
                SetVelocity(unit, isCharging ? CalculateChargeVelocity(unit, charge, step) : float2.zero);
                return;
            }

            var waypoints = _waypoints[unit];
            if (!_moveIntents.IsComponentEnabled(unit))
            {
                Stand(unit, waypoints);
                return;
            }

            var intent = _moveIntents[unit];
            var body = new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
            float distanceToStop = step.Rules.CalculateDistanceToStop(body, intent.TargetPosition, intent.StopDistance);
            if (distanceToStop <= step.Rules.WaypointReachDistance)
            {
                EndMove(unit, waypoints);
                return;
            }

            // Capped so the step never carries the body past its stop point.
            float speed = math.min(step.Rules.CalculateMoveSpeed(_finalStats[unit].Value.MoveSpeed), distanceToStop / step.DeltaTime);

            // A waypoint within one step is passed now, otherwise the body would step over it and turn back.
            float reachDistance = math.max(step.Rules.WaypointReachDistance, speed * step.DeltaTime);

            bool isPathDue = false;
            bool isProgressed = false;
            if (waypoints.Length > 0)
            {
                uint repathTick = path.RepathTick;
                isPathDue = CheckPath(ref path, body, intent.TargetPosition, waypoints, reachDistance, map, step);
                isProgressed = !isPathDue && path.RepathTick != repathTick;
            }

            if (isPathDue || ShouldReplan(path, intent.TargetPosition, waypoints.Length, step))
            {
                var previous = path;
                var result = new GridPathfinder().FindPath(map, map.ToCell(body.Position), map.ToCell(intent.TargetPosition),
                    step.Rules.MaxSearchNodes, ref _scratch, ref step.Cells);
                // A partial search that got no nearer than the start cell leaves nothing to walk: treated as failed.
                bool isFailed = result == PathResult.NotFound || (result == PathResult.Partial && step.Cells.Length == 0);
                path = new PathState
                {
                    RepathTick = step.Tick + (uint)step.Rules.RepathIntervalTicks,
                    SearchTick = step.Tick,
                    PlannedTarget = intent.TargetPosition,
                    PathFailed = isFailed,
                    IsPartial = result == PathResult.Partial && !isFailed,
                };
                Count(path, _scratch.LastClosedCount);
                if (isFailed)
                {
                    _paths[unit] = path;
                    EndMove(unit, waypoints);
                    return;
                }

                var end = path.IsPartial ? map.ToWorld(step.Cells[step.Cells.Length - 1]) : intent.TargetPosition;
                step.Smoother.Smooth(body.Position, end, map, step.Cells, body.Radius, ref waypoints);
                float legLength = CalculateRemainingLength(body.Position, waypoints);
                path.ProgressRemaining = legLength;
                if (path.IsPartial)
                {
                    // The same end as the last leg's is a dead end deeper than the budget: walking to it (the end rule)
                    // instead of halving the leg again keeps full-budget searches from bunching in front of it. Not after a
                    // push or a charge: that search came before the leg's middle, which still needs its own.
                    bool isSameEnd = previous.IsPartial && !previous.WasCarried && math.all(previous.PartialEnd == end);
                    path.HalfLegLength = isSameEnd ? 0f : legLength / 2f;
                    path.PartialEnd = end;
                }

                _paths[unit] = path;
            }
            else if (isProgressed)
            {
                // The unit progressed: its progress check moved on to the next RepathTick, without a search. A search in
                // the same tick (the target moved) writes its own PathState instead: the check and the search share one write.
                _paths[unit] = path;
            }
            else if (waypoints.Length == 0)
            {
                // Recently failed toward this target: give up again without searching.
                EndMove(unit, waypoints);
                return;
            }

            if (!path.IsPartial)
            {
                // The last waypoint is the target itself; it follows a target that moved less than RetargetDistance.
                waypoints[waypoints.Length - 1] = new PathWaypoint { Position = intent.TargetPosition };
            }

            while (waypoints.Length > 1 && math.distance(body.Position, waypoints[0].Position) <= reachDistance)
            {
                waypoints.RemoveAt(0);
            }

            var direction = math.normalizesafe(waypoints[0].Position - body.Position);
            if (ShouldYield(unit, body, direction, ref step))
            {
                SetVelocity(unit, float2.zero);
                return;
            }

            SetVelocity(unit, direction * speed);
        }

        /// <summary>
        /// Straight at where the target is now, and no farther than to its edge in this step. Zero without a target to run at:
        /// ChargeSystem ends the charge later in the tick.
        /// </summary>
        private float2 CalculateChargeVelocity(Entity unit, in Charge charge, in StepContext step)
        {
            ref var content = ref step.Content.Value;
            if (!charge.HasTarget(unit, ref content, step.Living, out int skillIndex))
            {
                return float2.zero;
            }

            var body = new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
            var target = new UnitBody(_transforms[charge.Target].Position.xy, _radii[charge.Target].Value);
            float speed = math.min(content.Skills[skillIndex].ChargeSpeed, body.EdgeDistanceTo(target) / step.DeltaTime);
            return math.normalizesafe(target.Position - body.Position) * speed;
        }

        /// <summary>The velocity of the unit's push; its last step puts it down for EndPushes.</summary>
        private void FollowPush(Entity unit, ref StepContext step)
        {
            var push = _pushes[unit];
            SetVelocity(unit, push.Velocity);
            if (step.Tick >= push.EndTick)
            {
                step.EndedPushes.Add(unit);
            }
        }

        /// <summary>
        /// Disables the pushes that had their last step. After the whole location, so whoever is processed later in the tick
        /// still sees the unit pushed (ShouldYield), whatever their ids.
        /// </summary>
        private void EndPushes(ref StepContext step)
        {
            for (int i = 0; i < step.EndedPushes.Length; i++)
            {
                _pushes.SetComponentEnabled(step.EndedPushes[i], false);
            }

            step.EndedPushes.Clear();
        }

        private void Count(in PathState path, int closedCells)
        {
            _searches.Searches++;
            _searches.ClosedCells += closedCells;
            _searches.MostClosedCells = math.max(_searches.MostClosedCells, closedCells);
            _searches.PartialPaths += path.IsPartial ? 1 : 0;
            _searches.FailedPaths += path.PathFailed ? 1 : 0;
        }

        /// <summary>
        /// True when a unit that has a path is due a new search though its target is within RetargetDistance of the planned one:
        /// a push or a charge carried it off (the way left is measured through walls, so it may seem nearer behind one); or
        /// RepathTick came and the rules call it stuck. A complete path also when, at RepathTick, the target is farther than
        /// WaypointReachDistance from the planned one (the last leg follows it and may end up behind a corner) or a wall or deep water is
        /// between the unit's center and its next waypoint (bodies shoved it around a corner). A partial leg also when the unit
        /// reached its end, and when the way left is at most HalfLegLength and RepathIntervalTicks have passed since the last
        /// search (the leg's middle is passed, so the next search starts before a pocket at the leg's end).
        /// At RepathTick it drops, without a search, the next waypoint a wide body has passed (PathSmoother.HasPassed) and, on a
        /// complete path, the one before a waypoint the body has a clear way to (bodies shoved it past a corner). A unit that is
        /// not due gets its next check (RepathTick, ProgressRemaining) set in <paramref name="path"/> for the caller to write.
        /// </summary>
        private bool CheckPath(ref PathState path, in UnitBody body, float2 targetPosition, DynamicBuffer<PathWaypoint> waypoints,
            float reachDistance, in NavGridView map, in StepContext step)
        {
            if (path.WasCarried || (path.IsPartial && math.distance(body.Position, waypoints[waypoints.Length - 1].Position) <= reachDistance))
            {
                return true;
            }

            // The way left is measured only in a tick where a check can pass: at RepathTick, or on a partial leg past the
            // middle's tick guard (one whose HalfLegLength is 0 walks to its end).
            bool isMiddleDue = path.IsPartial && path.HalfLegLength > 0f && step.Tick >= path.SearchTick + (uint)step.Rules.RepathIntervalTicks;
            bool isProgressDue = step.Tick >= path.RepathTick;
            if (!isMiddleDue && !isProgressDue)
            {
                return false;
            }

            if (!path.IsPartial && math.distance(targetPosition, path.PlannedTarget) > step.Rules.WaypointReachDistance)
            {
                return true;
            }

            // Before the stuck check: a slowed wide body that a wall holds off this waypoint would be stuck at every cell.
            if (isProgressDue && waypoints.Length > 1 && step.Smoother.HasPassed(body, waypoints[0].Position, map))
            {
                waypoints.RemoveAt(0);
            }

            float remaining = CalculateRemainingLength(body.Position, waypoints);
            if (isMiddleDue && remaining <= path.HalfLegLength)
            {
                return true;
            }

            if (!isProgressDue)
            {
                return false;
            }

            if (step.Rules.IsStuck(path.ProgressRemaining, remaining))
            {
                return true;
            }

            // Asked last, so a sweep or a ray is cast only for a unit that seems to get on.
            if (!path.IsPartial)
            {
                if (waypoints.Length > 1 && step.Smoother.IsWayClear(body.Position, waypoints[1].Position, body.Radius))
                {
                    waypoints.RemoveAt(0);
                    remaining = CalculateRemainingLength(body.Position, waypoints);
                }
                else if (!step.Smoother.IsLineClear(body.Position, waypoints[0].Position))
                {
                    return true;
                }
            }

            path.RepathTick = step.Tick + (uint)step.Rules.RepathIntervalTicks;
            path.ProgressRemaining = remaining;
            return false;
        }

        /// <summary>The way left: from the position to the first waypoint, then along the waypoints to the last.</summary>
        private float CalculateRemainingLength(float2 position, DynamicBuffer<PathWaypoint> waypoints)
        {
            float length = math.distance(position, waypoints[0].Position);
            for (int i = 1; i < waypoints.Length; i++)
            {
                length += math.distance(waypoints[i - 1].Position, waypoints[i].Position);
            }

            return length;
        }

        /// <summary>
        /// Due when the target moved more than RetargetDistance from the planned one, or when the unit has no path, after a
        /// failed search only from RepathTick on. The rest is CheckPath's.
        /// </summary>
        private bool ShouldReplan(in PathState path, float2 targetPosition, int waypointCount, in StepContext step)
        {
            bool isTargetMoved = math.distance(targetPosition, path.PlannedTarget) > step.Rules.RetargetDistance;
            return isTargetMoved || (waypointCount == 0 && (!path.PathFailed || step.Tick >= path.RepathTick));
        }

        /// <summary>
        /// True when a moving unit with a smaller PersistentId touches this one (edge distance up to YieldDistance) from
        /// the side it is heading to. The smallest id never waits, so waiting never forms a cycle.
        /// </summary>
        private bool ShouldYield(Entity unit, in UnitBody body, float2 direction, ref StepContext step)
        {
            // The sensor re-measures every body of the previous tick's physics world from the unit's current position
            // and skips one that is gone, dead or no longer a unit; locations are far apart, so a neighbour that went
            // to another location is out of reach.
            step.Sensor.CollectNearestFirst(body, step.Rules.YieldDistance, CollisionLayers.Player | CollisionLayers.Enemy, unit, ref step.Neighbors);

            ulong id = _persistentIds[unit].Value;
            for (int i = 0; i < step.Neighbors.Length; i++)
            {
                var other = step.Neighbors[i].Unit;
                // A swinging or stunned unit stands still even with its MoveIntent enabled, a pushed one doesn't go its own way,
                // and a charging one runs through whoever it meets, so nobody waits for them.
                bool isMoving = _moveIntents.HasComponent(other) && _moveIntents.IsComponentEnabled(other)
                    && !_busy.IsBusy(other)
                    && !_stunned.Contains(other);
                if (!isMoving)
                {
                    continue;
                }

                if (step.Neighbors[i].Id < id && math.dot(_transforms[other].Position.xy - body.Position, direction) > 0f)
                {
                    return true;
                }
            }

            return false;
        }

        private void EndMove(Entity unit, DynamicBuffer<PathWaypoint> waypoints)
        {
            Stand(unit, waypoints);
            _moveIntents.SetComponentEnabled(unit, false);
        }

        private void Stand(Entity unit, DynamicBuffer<PathWaypoint> waypoints)
        {
            SetVelocity(unit, float2.zero);
            if (waypoints.Length > 0)
            {
                waypoints.Clear();
            }
        }

        private void SetVelocity(Entity unit, float2 linear)
        {
            _velocities[unit] = new PhysicsVelocity { Linear = new float3(linear, 0f), Angular = float3.zero };
        }

        /// <summary>Per-update values and scratch memory shared by every unit processed this tick.</summary>
        private struct StepContext
        {
            public MovementRules Rules;
            public uint Tick;
            public float DeltaTime;
            public CollisionWorld CollisionWorld;
            public PathSmoother Smoother;
            public UnitSensor Sensor;
            public LivingUnits Living;
            public BlobAssetReference<ContentBlob> Content;
            public NativeList<int2> Cells;
            public NativeList<SensedUnit> Neighbors;
            /// <summary>The units of the location whose push had its last step in this tick.</summary>
            public NativeList<Entity> EndedPushes;
        }
    }
}
