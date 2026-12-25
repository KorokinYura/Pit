using System;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The one rule of a unit that can reach its target from this side of whatever stands between, water or a fence: when its way to
    /// the target leads round something (PlannedWay), or there is none, it goes to the nearest place its skill covers the target from
    /// (StandSearch), and round only when there is no such place. The answer is held in ChosenStand and asked for anew when the target
    /// moves away from it, somebody takes the place, or it doesn't do after all; without a stand it is asked again later and later.
    /// A skill that has to be beside its target (DecisionRules.MinStandRange) and a charge go round as ever. The caller asks only
    /// while the skill doesn't cover the target, and overrides its walk with the place. A decision system creates it in OnCreate,
    /// updates it at the start of every OnUpdate after completing its dependency, tells it each location (BeginLocation) and disposes it.
    /// It holds the search's memory: a copy that has searched must be written back over the original.
    /// </summary>
    public struct Stands : IDisposable
    {
        /// <summary>
        /// From how far off, center to center, a unit sees that somebody stands on its stand: farther than it walks between two looks, so
        /// it turns off before it pushes the other.
        /// </summary>
        private const float SeesStandDistance = 2f;

        private ComponentLookup<ChosenStand> _chosen;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<MoveIntent> _moveIntents;
        private PlannedWay _way;
        private EntityQuery _units;
        private PathScratch _scratch;
        private NativeList<StandingUnit> _taken;
        private bool _isTakenKnown;
        private DecisionRules _decisions;
        private MovementRules _movement;
        private uint _tick;
        private StandSearchCounts _counts;

        /// <summary>Takes the lookups it needs; call in the system's OnCreate.</summary>
        public Stands(ref SystemState state)
        {
            this = default;
            _chosen = state.GetComponentLookup<ChosenStand>();
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _radii = state.GetComponentLookup<BodyRadius>(true);
            _moveIntents = state.GetComponentLookup<MoveIntent>(true);
            _way = new PlannedWay(ref state);
            _units = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<LocationId, LocalTransform, BodyRadius>()
                .WithPresent<MoveIntent>()
                .WithDisabled<Dead>()
                .Build(ref state);
            _scratch = new PathScratch(0);
            _taken = new NativeList<StandingUnit>(64, Allocator.Persistent);
        }

        /// <summary>Read-only diagnostics: what the searches since the last <see cref="Update"/> cost. Never used for work.</summary>
        public readonly StandSearchCounts Counts => _counts;

        public void Update(ref SystemState state, in DecisionRules decisions, in MovementRules movement, uint tick)
        {
            _chosen.Update(ref state);
            _transforms.Update(ref state);
            _radii.Update(ref state);
            _moveIntents.Update(ref state);
            _way.Update(ref state, decisions, movement);
            _decisions = decisions;
            _movement = movement;
            _tick = tick;
            _counts = default;
        }

        /// <summary>The units asked about from here on are in this location.</summary>
        public void BeginLocation(in LocationId location)
        {
            _units.SetSharedComponentFilter(location);
            _isTakenKnown = false;
        }

        public void Dispose()
        {
            _scratch.Dispose();
            _taken.Dispose();
        }

        /// <summary>
        /// The place to walk to instead of to the target, which the reach doesn't cover from here. False: go on as without a stand. With
        /// no way to the target at all that means there is none; a search that ran out then gives a place on the way to where one may be.
        /// </summary>
        /// <param name="target">Entity.Null for a use at a place, whose point is the <paramref name="targetBody"/>.</param>
        /// <param name="reach">For a place counted from the user's center (SkillReach.FromCenterOf).</param>
        public bool TryFind(Entity unit, Entity target, in UnitBody targetBody, in SkillReach reach, in NavGridView map, in ShotLine line, out float2 place)
        {
            place = default;
            if (reach.IsBodyWide || reach.Range < _decisions.MinStandRange)
            {
                Forget(unit);
                return false;
            }

            var body = new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
            var chosen = _chosen[unit];
            if (!IsSameQuestion(chosen, target, targetBody.Position, reach))
            {
                chosen = default;
            }

            bool hasNoWay = HasNoWay(body.Position, targetBody.Position, map);
            if (!IsHeld(ref chosen, unit, body, targetBody, line) && IsAsked(unit, body, targetBody, chosen, hasNoWay, out int maxCost))
            {
                chosen = Search(chosen, unit, target, body, targetBody, reach, map, line, maxCost);
            }

            _chosen[unit] = chosen;
            place = chosen.Place;
            return chosen.Answer == StandAnswer.Stand || (chosen.Answer == StandAnswer.NotKnown && hasNoWay);
        }

        /// <summary>When the order, the use or the target ends, or the skill covers the target.</summary>
        public void Forget(Entity unit)
        {
            if (_chosen[unit].Answer != StandAnswer.NotAsked)
            {
                _chosen[unit] = default;
            }
        }

        /// <summary>
        /// No path can exist: the two are on walkable cells of regions that nothing joins (NavGridView.AreConnected), or the target is on
        /// deep water.
        /// </summary>
        public bool HasNoWay(float2 from, float2 to, in NavGridView map)
        {
            var start = map.ToCell(from);
            var goal = map.ToCell(to);
            return map.IsDeepWater(goal) || (map.IsWalkable(start) && map.IsWalkable(goal) && !map.AreConnected(start, goal));
        }

        private bool IsSameQuestion(in ChosenStand chosen, Entity target, float2 targetPosition, in SkillReach reach)
        {
            // A place never moves: another one is another question.
            return chosen.Target == target && chosen.Reach.Equals(reach) && (target != Entity.Null || math.all(chosen.TargetPosition == targetPosition));
        }

        /// <summary>The answer still holds, or its time to be looked at again has not come.</summary>
        private bool IsHeld(ref ChosenStand chosen, Entity unit, in UnitBody body, in UnitBody targetBody, in ShotLine line)
        {
            switch (chosen.Answer)
            {
                case StandAnswer.Stand:
                    return IsStandHeld(ref chosen, unit, body, targetBody, line);

                case StandAnswer.None:
                case StandAnswer.NotKnown:
                    return chosen.AskAgainTick == ChosenStand.WhenTargetMoves ? !HasMoved(chosen, targetBody) : _tick < chosen.AskAgainTick;

                default:
                    return false;
            }
        }

        /// <summary>
        /// On the stand, and the target still isn't covered: the target moved a little, and another stand is due at once, or the line is
        /// clear from the cell's center and not from the body beside it, and no search would find better, so there is none until the
        /// target moves. On the way there, once in RepathIntervalTicks: a target that moved is still covered from there, and nobody else
        /// stands there.
        /// </summary>
        private bool IsStandHeld(ref ChosenStand chosen, Entity unit, in UnitBody body, in UnitBody targetBody, in ShotLine line)
        {
            var there = new UnitBody(chosen.Place, body.Radius);
            float distance = math.distance(body.Position, chosen.Place);
            if (distance <= _movement.WaypointReachDistance)
            {
                if (!chosen.Reach.Covers(there, targetBody, line))
                {
                    return false;
                }

                chosen.Answer = StandAnswer.None;
                chosen.TargetPosition = targetBody.Position;
                chosen.AskAgainTick = ChosenStand.WhenTargetMoves;
                return true;
            }

            if (_tick < chosen.AskAgainTick)
            {
                return true;
            }

            chosen.AskAgainTick = _tick + (uint)_movement.RepathIntervalTicks;
            if (HasMoved(chosen, targetBody))
            {
                if (!WithRoomToStop(chosen.Reach).Covers(there, targetBody, line))
                {
                    return false;
                }

                chosen.TargetPosition = targetBody.Position;
            }

            return distance > SeesStandDistance || !NewSearch(unit).IsTaken(there);
        }

        private bool HasMoved(in ChosenStand chosen, in UnitBody targetBody)
        {
            return math.distance(chosen.TargetPosition, targetBody.Position) > _movement.RetargetDistance;
        }

        /// <summary>
        /// There is reason to look for a stand: no way to the target, a stand that was lost, or a way planned there that leads round
        /// something or ends short of it.
        /// </summary>
        /// <param name="maxCost">The way left round, which a stand must save something of; int.MaxValue when it isn't known.</param>
        private bool IsAsked(Entity unit, in UnitBody body, in UnitBody targetBody, in ChosenStand chosen, bool hasNoWay, out int maxCost)
        {
            maxCost = int.MaxValue;
            if (hasNoWay || chosen.Answer == StandAnswer.Stand)
            {
                return true;
            }

            if (!_way.LeadsTo(unit, targetBody.Position))
            {
                return false;
            }

            if (_way.IsPartial(unit))
            {
                return true;
            }

            bool isLong = _way.IsLong(unit, body.Position, out float way);
            maxCost = (int)(way * GridPathfinder.StraightCost);
            return isLong;
        }

        private ChosenStand Search(in ChosenStand last, Entity unit, Entity target, in UnitBody body, in UnitBody targetBody, in SkillReach reach, in NavGridView map, in ShotLine line, int maxCost)
        {
            var search = NewSearch(unit);
            search.User = body;
            search.Target = targetBody;
            search.Reach = WithRoomToStop(reach);
            search.Line = line;
            search.MaxCost = maxCost;
            search.MaxCells = _movement.MaxSearchNodes;
            var result = search.Find(map, ref _scratch, out var cell);
            _counts.Searches++;
            _counts.ClosedCells += _scratch.LastClosedCount;
            _counts.Rays += search.Rays;

            var chosen = new ChosenStand { Target = target, TargetPosition = targetBody.Position, Reach = reach };
            if (result == PathResult.Found)
            {
                chosen.Answer = StandAnswer.Stand;
                chosen.Place = map.ToWorld(cell);
                chosen.AskAgainTick = _tick + (uint)_movement.RepathIntervalTicks;
                _taken.Add(new StandingUnit { Unit = unit, Body = new UnitBody(chosen.Place, body.Radius) });
                return chosen;
            }

            if (result == PathResult.Partial)
            {
                chosen.Answer = StandAnswer.NotKnown;
                chosen.Place = map.ToWorld(cell);
            }
            else
            {
                chosen.Answer = StandAnswer.None;
            }

            chosen.WaitTicks = math.max(_movement.RepathIntervalTicks, math.min(2 * last.WaitTicks, _decisions.UnreachableRetryTicks));
            chosen.AskAgainTick = _tick + (uint)chosen.WaitTicks;
            return chosen;
        }

        /// <summary>The reach from anywhere a walk to a point may end: up to WaypointReachDistance beside it.</summary>
        private SkillReach WithRoomToStop(in SkillReach reach)
        {
            float room = _movement.WaypointReachDistance;
            return new SkillReach(reach.Range - room, reach.MinRange > 0f ? reach.MinRange + room : 0f, reach.NeedsLine, reach.IsBodyWide);
        }

        /// <summary>A search that knows who stands where: collected once a location and tick, by the first that needs it.</summary>
        private StandSearch NewSearch(Entity unit)
        {
            if (!_isTakenKnown)
            {
                CollectTaken();
                _isTakenKnown = true;
            }

            return new StandSearch { Unit = unit, Taken = _taken.AsArray(), TouchDistance = _movement.WaypointReachDistance };
        }

        /// <summary>Whoever stands still takes its own place, whoever walks to a stand that one; a passer-by takes none.</summary>
        private void CollectTaken()
        {
            _taken.Clear();
            var units = _units.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < units.Length; i++)
            {
                var place = _transforms[units[i]].Position.xy;
                if (_moveIntents.IsComponentEnabled(units[i]))
                {
                    if (!_chosen.TryGetComponent(units[i], out var chosen) || chosen.Answer != StandAnswer.Stand)
                    {
                        continue;
                    }

                    place = chosen.Place;
                }

                _taken.Add(new StandingUnit { Unit = units[i], Body = new UnitBody(place, _radii[units[i]].Value) });
            }

            units.Dispose();
        }
    }
}
