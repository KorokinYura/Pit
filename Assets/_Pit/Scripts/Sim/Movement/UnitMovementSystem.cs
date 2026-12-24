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
    /// out of walls and each other. A unit with an enabled MoveIntent follows a smoothed A* path, replanned when the
    /// target moves, the repath interval passes or it has none; on arrival or without a path the intent is disabled. A
    /// swinging unit (Swing enabled) stands still and keeps its MoveIntent and path for after the impact;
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
            if (_paths[unit].IsHeld != isHeld)
            {
                var held = _paths[unit];
                held.IsHeld = isHeld;
                _paths[unit] = held;
            }

            if (_pushes.IsComponentEnabled(unit))
            {
                FollowPush(unit, ref step);
                return;
            }

            if (isHeld)
            {
                // A stun has broken the charge off as it landed (ActionBreaker), so whoever still charges isn't stunned.
                bool isCharging = _busy.TryGetCharge(unit, out var charge);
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

            var path = _paths[unit];
            bool isPartialDue = false;
            bool isProgressed = false;
            if (path.IsPartial && waypoints.Length > 0)
            {
                uint repathTick = path.RepathTick;
                isPartialDue = CheckPartialLeg(ref path, body.Position, waypoints, reachDistance, step);
                isProgressed = !isPartialDue && path.RepathTick != repathTick;
            }

            if (isPartialDue || ShouldReplan(path, intent.TargetPosition, waypoints.Length, step))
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
                if (path.IsPartial)
                {
                    float legLength = CalculateRemainingLength(body.Position, waypoints);
                    // The same end as the last leg's is a dead end deeper than the budget: walking to it (the end rule)
                    // instead of halving the leg again keeps full-budget searches from bunching in front of it.
                    bool isSameEnd = previous.IsPartial && math.all(previous.PartialEnd == end);
                    path.HalfLegLength = isSameEnd ? 0f : legLength / 2f;
                    path.ProgressRemaining = legLength;
                    path.PartialEnd = end;
                }

                _paths[unit] = path;
            }
            else if (isProgressed)
            {
                // The unit progressed: its progress check moved on to the next RepathTick, without a search. A search in
                // the same tick (the target moved) writes its own PathState instead, so PathState is written once.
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
        /// True when a partial leg is due a new search: the unit reached its end; the way left along its waypoints is at
        /// most HalfLegLength and RepathIntervalTicks have passed since the last search (the leg's middle is passed, so the
        /// next search starts before a pocket at the leg's end); or RepathTick came and the rules call the unit stuck. At
        /// RepathTick a unit that made progress is not due, and its next check (RepathTick, ProgressRemaining) is set in
        /// <paramref name="path"/> for the caller to write.
        /// </summary>
        private bool CheckPartialLeg(ref PathState path, float2 position, DynamicBuffer<PathWaypoint> waypoints,
            float reachDistance, in StepContext step)
        {
            if (math.distance(position, waypoints[waypoints.Length - 1].Position) <= reachDistance)
            {
                return true;
            }

            // The way left is measured only in a tick where a check can pass: past the middle's tick guard (a leg whose
            // HalfLegLength is 0 walks to its end) or at RepathTick.
            bool isMiddleDue = path.HalfLegLength > 0f && step.Tick >= path.SearchTick + (uint)step.Rules.RepathIntervalTicks;
            bool isProgressDue = step.Tick >= path.RepathTick;
            if (!isMiddleDue && !isProgressDue)
            {
                return false;
            }

            float remaining = CalculateRemainingLength(position, waypoints);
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
        /// Due when the target moved more than RetargetDistance from the planned one, at RepathTick (except on a partial
        /// path, which CheckPartialLeg decides), or when a unit with no failed search has no path.
        /// </summary>
        private bool ShouldReplan(in PathState path, float2 targetPosition, int waypointCount, in StepContext step)
        {
            bool isTargetMoved = math.distance(targetPosition, path.PlannedTarget) > step.Rules.RetargetDistance;
            bool isDue = isTargetMoved || (!path.IsPartial && step.Tick >= path.RepathTick);
            return isDue || (waypointCount == 0 && !path.PathFailed);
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
