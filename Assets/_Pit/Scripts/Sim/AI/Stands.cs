using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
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
    /// The one rule of a unit that can reach its target from this side of whatever stands between, water, a fence or a grove: when its way to
    /// the target leads round something (PlannedWay), or there is none, it goes to the nearest place its skill covers the target from
    /// (StandSearch), and round only when there is no such place. The answer is held in ChosenStand and asked for anew when the target
    /// moves away from it, somebody takes the place, or it doesn't do after all; without a stand it is asked again later and later. Only with no way at all does
    /// a place somebody stands on do, when there is no free one, and only then may a search cost more than DecisionRules.StandSearchCells.
    /// A skill that has to be beside its target (DecisionRules.MinStandRange) and a charge go round as ever. The caller asks only
    /// while the skill doesn't cover the target, and overrides its walk with the place. The searches of a tick share a number of cells,
    /// each decision system its own: once they are spent, whoever still asks keeps the answer it had, asks again in the next tick, and goes
    /// on as before. While many wait like that, whoever had its search asks again later (QueueTicks), so that everybody has a turn.
    /// A decision system creates it in OnCreate, updates it at the start of every OnUpdate after completing its dependency, tells it each
    /// location (BeginLocation) and disposes it.
    /// It holds the search's memory: a copy that has searched must be written back over the original.
    /// </summary>
    public struct Stands : IDisposable
    {
        /// <summary>
        /// From how far off, center to center, a unit sees that somebody stands on its stand: farther than it walks between two looks, so
        /// it turns off before it pushes the other.
        /// </summary>
        private const float SeesStandDistance = 2f;

        /// <summary>From here on the wait before a further turn no longer grows: it is days long.</summary>
        private const int MaxDoublings = 20;

        /// <summary>
        /// By how many tiles the way between two places on one side of a stream or a fence may be longer than the straight line: what its
        /// bends and the trees along it cost on the shipped field, whose stream takes far more to cross but beside its fords and bridge.
        /// </summary>
        private const float LongestBend = 3f;

        /// <summary>
        /// So many steps from stand to stand along one side a unit makes as fast as it looks for them: following a target that walks off
        /// seldom takes more (on the shipped field a bound of 4 made it wait where it had better gone on).
        /// </summary>
        private const int FreeSteps = 8;

        /// <summary>
        /// After its free steps a unit keeps each stand for so many looks (RepathIntervalTicks), or until the target is so many times
        /// RetargetDistance off: time to get there and for a target that shuttles as fast as it looks to come back. A slower one it
        /// meets at its stand anyway.
        /// </summary>
        private const int HeldLooks = 4;

        /// <summary>A body with a larger radius is wide: it doesn't fit a cell between two blocked ones.</summary>
        private const float HalfCell = 0.5f;

        private ComponentLookup<ChosenStand> _chosen;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<MoveIntent> _moveIntents;
        private PlannedWay _way;
        private EntityQuery _units;
        private PathScratch _scratch;
        private NativeList<StandingUnit> _taken;
        private NativeList<UnitBody> _near;
        private bool _isTakenKnown;
        private DecisionRules _decisions;
        private MovementRules _movement;
        private uint _tick;
        private int _cellsPerTick;
        private int _refused;
        private int _queueTicks;
        private StandSearchCounts _counts;

        /// <summary>Takes the lookups it needs; call in the system's OnCreate.</summary>
        public Stands(ref SystemState state)
        {
            this = default;
            _chosen = state.GetComponentLookup<ChosenStand>();
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _radii = state.GetComponentLookup<BodyRadius>(true);
            _moveIntents = state.GetComponentLookup<MoveIntent>();
            _way = new PlannedWay(ref state);
            _units = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<LocationId, LocalTransform, BodyRadius>()
                .WithPresent<MoveIntent>()
                .WithDisabled<Dead>()
                .Build(ref state);
            _scratch = new PathScratch(0);
            _taken = new NativeList<StandingUnit>(64, Allocator.Persistent);
            _near = new NativeList<UnitBody>(16, Allocator.Persistent);
        }

        /// <summary>Read-only diagnostics: what the searches since the last <see cref="Update"/> cost. Never used for work.</summary>
        public readonly StandSearchCounts Counts => _counts;

        /// <summary>
        /// How many ticks it takes to serve those the latest tick refused a search: at the pace of that tick, or at the least a tick
        /// serves of usual searches when one that cost more took its cells. All of this struct that the next tick depends on.
        /// </summary>
        public readonly int QueueTicks => math.min(_refused / math.max(1, _counts.Searches), _refused * _decisions.StandSearchCells / math.max(1, _cellsPerTick));

        /// <param name="cellsPerTick">What this system's searches of the tick may cost together: its own share, which no other can spend.</param>
        public void Update(ref SystemState state, in DecisionRules decisions, in MovementRules movement, uint tick, int cellsPerTick)
        {
            _chosen.Update(ref state);
            _transforms.Update(ref state);
            _radii.Update(ref state);
            _moveIntents.Update(ref state);
            _way.Update(ref state, decisions, movement);
            _decisions = decisions;
            _movement = movement;
            _tick = tick;
            _cellsPerTick = cellsPerTick;
            _queueTicks = QueueTicks;
            _refused = 0;
            _counts = default;
        }

        /// <summary>Grows the search memory to the largest open location's grid; call before the first location.</summary>
        public void EnsureFits(BlobAssetReference<ContentBlob> content, in LocationLookup registry, in ComponentLookup<Location> locations)
        {
            _scratch.EnsureFits(content, registry, locations);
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
            _near.Dispose();
        }

        /// <summary>
        /// The one place where whoever goes after a target sets out to it: an enemy, a character on autobattle and one with an attack
        /// order. As <see cref="Approach"/>, but to the place the reach covers the target from on this side of whatever stands between,
        /// when there is one. Answers whether the reach covers the target.
        /// </summary>
        /// <param name="target">A unit, or a dead member whose body is the <paramref name="targetBody"/>.</param>
        public bool WalkIntoReach(Entity unit, Entity target, in UnitBody targetBody, in SkillReach reach, in NavGridView map, in ShotLine line, bool mayWalk)
        {
            if (Approach(unit, targetBody, reach, line, mayWalk))
            {
                Forget(unit);
                return true;
            }

            if (mayWalk && TryFind(unit, target, targetBody, reach, map, line, true, out var place))
            {
                Move(unit, place, 0f);
            }

            return false;
        }

        /// <summary>
        /// The unit stands when the reach covers the target, and then this answers true; otherwise it walks into range, and in
        /// range with the line it needs blocked on toward the target until the line opens; or stands when <paramref name="mayWalk"/> is false. The
        /// caller rules out SkillReach.IsTooClose first: a target nearer than the minimum is not covered, so the unit would walk nearer
        /// still. The target may be no unit: a dead member's body is a point (FallenReach.TryFindPlace, radius 0).
        /// </summary>
        public bool Approach(Entity unit, in UnitBody targetBody, in SkillReach reach, in ShotLine line, bool mayWalk)
        {
            var body = BodyOf(unit);
            bool isCovered = reach.Covers(body, targetBody, line);
            if (isCovered || !mayWalk)
            {
                _moveIntents.SetComponentEnabled(unit, false);
                return isCovered;
            }

            Move(unit, targetBody.Position, reach.StopDistanceTo(body, targetBody));
            return false;
        }

        /// <summary>
        /// The place to walk to instead of to the target, which the skill doesn't cover from here. False: go on as without a stand. With
        /// no way to the target at all that means there is none; a search that ran out then gives a place on the way to where one may be.
        /// </summary>
        /// <param name="target">Entity.Null for a use at a place, whose point is the <paramref name="targetBody"/>.</param>
        /// <param name="reach">The skill's own, for a use at a place too.</param>
        /// <param name="mayWait">False for a use by hand: it is searched for though the tick's cells are spent.</param>
        public bool TryFind(Entity unit, Entity target, in UnitBody targetBody, in SkillReach reach, in NavGridView map, in ShotLine line, bool mayWait, out float2 place)
        {
            place = default;
            if (reach.IsBodyWide || reach.Range < _decisions.MinStandRange)
            {
                Forget(unit);
                return false;
            }

            var body = BodyOf(unit);
            var question = new Question
            {
                Unit = unit,
                Target = target,
                Body = body,
                TargetBody = targetBody,
                Reach = target == Entity.Null ? reach.FromCenterOf(body) : reach,
                HasNoWay = HasNoWay(body.Position, targetBody.Position, map),
                MayWait = mayWait,
            };
            var before = _chosen[unit];
            var last = AskedFor(before, question);
            question.MayTurn = MayTurn(last, HasMoved(last, targetBody));
            var chosen = last.Answer == StandAnswer.Stand ? RenewStand(last, question, map, line) : RenewNoStand(last, question, map, line);
            chosen = CountTurn(last, chosen, question, map, line);
            if (!chosen.Equals(before))
            {
                _chosen[unit] = chosen;
            }

            if (chosen.Answer == StandAnswer.Stand && !math.all(chosen.Place == before.Place))
            {
                // For whoever decides after it in this tick.
                _taken.Add(new StandingUnit { Unit = unit, Body = new UnitBody(chosen.Place, body.Radius) });
            }

            place = chosen.Place;
            return chosen.Answer == StandAnswer.Stand || (chosen.Answer == StandAnswer.NotKnown && question.HasNoWay);
        }

        /// <summary>
        /// The unit's place is one that somebody else stands on, for want of a free one, and it has looked for another beside it until the
        /// wait between two looks was at its longest.
        /// </summary>
        public bool HasWaitedForRoom(Entity unit)
        {
            var chosen = _chosen[unit];
            return chosen.Answer == StandAnswer.Stand && chosen.WaitTicks >= _decisions.UnreachableRetryTicks;
        }

        /// <summary>Where the unit walks for this target, which is there (ChosenStand.PlaceToReach).</summary>
        public float2 PlaceToReach(Entity unit, Entity target, float2 targetPosition)
        {
            return _chosen.GetRefRO(unit).ValueRO.PlaceToReach(target, targetPosition);
        }

        /// <summary>When the order, the use or the target ends, or the skill covers the target.</summary>
        public void Forget(Entity unit)
        {
            // Asked for every idle and every melee enemy in every tick, so it copies nothing.
            ref readonly var chosen = ref _chosen.GetRefRO(unit).ValueRO;
            if (chosen.Answer != StandAnswer.NotAsked || chosen.Turns > 0 || chosen.Steps > 0)
            {
                _chosen[unit] = default;
            }
        }

        /// <summary>
        /// The unit uses a skill on its way: when the reach it walks to its stand for covers the target now, the way is over, whatever the
        /// target does during the swing. One that only a longer reach covers it walks on to.
        /// </summary>
        public void ForgetWhenCovered(Entity unit, Entity target, in UnitBody targetBody, in ShotLine line)
        {
            var chosen = _chosen[unit];
            if (chosen.Answer != StandAnswer.NotAsked && chosen.Target == target && chosen.Reach.Covers(BodyOf(unit), targetBody, line))
            {
                _chosen[unit] = default;
            }
        }

        /// <summary>
        /// No path can exist: the two are on walkable cells of regions that nothing joins (NavGridView.AreConnected), or the target is on
        /// a low cell, where nobody stands.
        /// </summary>
        public bool HasNoWay(float2 from, float2 to, in NavGridView map)
        {
            var start = map.ToCell(from);
            var goal = map.ToCell(to);
            return map.IsLow(goal) || (map.IsWalkable(start) && map.IsWalkable(goal) && !map.AreConnected(start, goal));
        }

        private UnitBody BodyOf(Entity unit)
        {
            return new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
        }

        private void Move(Entity unit, float2 place, float stopDistance)
        {
            _moveIntents[unit] = new MoveIntent { TargetPosition = place, StopDistance = stopDistance };
            _moveIntents.SetComponentEnabled(unit, true);
        }

        /// <summary>
        /// What the unit knows, as an answer to this question. Another unit to go after is as one target that moved there, and another
        /// reach as a target that got out of the one before: either is looked at at once, a stand that does for it too is kept, and so are
        /// the turns, since a unit whose targets or skills take turns must arrive as well. The answer has the reach it was found for until
        /// that look, which may have to wait for the tick's cells. After another unit it has its free steps again. For a use at a place
        /// another place is a new question.
        /// </summary>
        private ChosenStand AskedFor(in ChosenStand last, in Question question)
        {
            bool isSame = last.Target == question.Target && last.Reach.Equals(question.Reach);
            if (last.Target == Entity.Null || question.Target == Entity.Null)
            {
                return isSame && math.all(last.TargetPosition == question.TargetBody.Position) ? last : default;
            }

            if (isSame)
            {
                return last;
            }

            var asked = last;
            if (last.Target != question.Target)
            {
                asked.Steps = 0;
            }

            asked.Target = question.Target;
            asked.AskAgainTick = _tick;
            asked.WaitTicks = 0;
            return asked;
        }

        /// <summary>
        /// A unit on its way may turn off it: the first time at once, then only for a target that has stood still for RepathIntervalTicks,
        /// twice as long after each turn. So it arrives in the end, whatever the target does.
        /// </summary>
        private bool MayTurn(in ChosenStand last, bool hasMoved)
        {
            return last.Turns == 0 || (!hasMoved && _tick - last.SeenTick >= (long)_movement.RepathIntervalTicks << math.min(last.Turns, MaxDoublings));
        }

        /// <summary>
        /// A unit may leave its stand for a target that moved off. After FreeSteps it keeps each one, going there and waiting there, as
        /// HeldLooks tells. So it still follows a target that walks off, one that shuttles comes back while it is there, and one that
        /// stops out of reach is waited for a moment only.
        /// </summary>
        private bool MayStep(in ChosenStand last, in UnitBody targetBody)
        {
            return last.Steps < FreeSteps
                || math.distance(last.TargetPosition, targetBody.Position) > HeldLooks * _movement.RetargetDistance
                || _tick - last.SeenTick >= HeldLooks * _movement.RepathIntervalTicks;
        }

        /// <summary>
        /// The one place that tells a turn and counts it, whatever the renewal found it by: the unit was on its way to one place, a stand
        /// or the target itself, and the stand it has now lies on another side of water or a wall from there (IsRoundABend). One that only
        /// follows its target along the shore doesn't turn: that is a step (LeaveLostStand). A unit that may not turn goes round to
        /// the target itself, if there is a way to it.
        /// </summary>
        private ChosenStand CountTurn(in ChosenStand last, in ChosenStand chosen, in Question question, in NavGridView map, in ShotLine line)
        {
            bool isOnItsWay = last.Answer != StandAnswer.NotAsked || last.Turns > 0;
            bool wasToStand = last.Answer == StandAnswer.Stand;
            if (!isOnItsWay || chosen.Answer != StandAnswer.Stand || (wasToStand && math.all(chosen.Place == last.Place)))
            {
                return chosen;
            }

            var from = new UnitBody(wasToStand ? last.Place : last.TargetPosition, question.Body.Radius);
            if (line.IsWayClear(from, new UnitBody(chosen.Place, 0f)) || IsRoundABend(from.Position, chosen.Place, map, line))
            {
                return chosen;
            }

            var turned = chosen;
            if (!question.MayTurn && !question.HasNoWay)
            {
                turned = SeenThere(last, question);
                turned.Answer = StandAnswer.None;
                return turned;
            }

            turned.Turns = OneMore(turned.Turns);
            return turned;
        }

        /// <summary>
        /// The two places lie on one side of what is between them: a way leads there that is longer than the straight line by less than
        /// LongestBend. A shore bends and trees stand on it, so the straight line alone doesn't tell. Its cells count to the tick's.
        /// </summary>
        private bool IsRoundABend(float2 from, float2 to, in NavGridView map, in ShotLine line)
        {
            // Asked as a search for a stand that only the place itself can be.
            var search = new StandSearch
            {
                User = new UnitBody(from, 0f),
                Target = new UnitBody(to, 0f),
                Reach = new SkillReach(_movement.WaypointReachDistance, 0f, false, false),
                Line = line,
                MaxCost = CostOf(math.distance(from, to) + LongestBend),
                MaxCells = _decisions.StandSearchCells,
            };
            bool isFound = search.Find(map, ref _scratch, out _) == PathResult.Found;
            _counts.Bends++;
            _counts.ClosedCells += _scratch.LastClosedCount;
            return isFound;
        }

        /// <summary>
        /// The answer of a unit that has a stand. It searches anew when it is there and the target still isn't covered, and, looking once
        /// in RepathIntervalTicks, when the stand no longer covers a target that moved or the reach is another, both as LeaveLostStand
        /// allows, or when somebody else stands on it. A stand that still covers a target that moved is left only for one nearer than a long
        /// way left to it, since the target may have come up to this side, and as often as MayTurn allows.
        /// </summary>
        private ChosenStand RenewStand(in ChosenStand last, in Question question, in NavGridView map, in ShotLine line)
        {
            var there = new UnitBody(last.Place, question.Body.Radius);
            float distance = math.distance(question.Body.Position, last.Place);
            bool hasMoved = HasMoved(last, question.TargetBody);
            bool isNewReach = !last.Reach.Equals(question.Reach);
            if (distance <= RoomToStop(question.Body.Radius))
            {
                if (question.Reach.Covers(there, question.TargetBody, line))
                {
                    return LeaveFailedStand(last, question, hasMoved || isNewReach, map, line);
                }

                return LeaveLostStand(last, last, question, map, line);
            }

            if (!IsDue(last, hasMoved))
            {
                return last;
            }

            if (distance <= SeesStandDistance && IsTaken(question.Unit, there))
            {
                return TrySearch(last, question, map, line, int.MaxValue, out var another) ? another : last;
            }

            // A stand that was kept though it was lost is asked about at every look: it has the reach of the question by then.
            bool isNewQuestion = hasMoved || isNewReach || last.Steps >= FreeSteps;
            if (isNewQuestion && !WithRoomToStop(question).Covers(there, question.TargetBody, line))
            {
                return LeaveLostStand(last, last, question, map, line);
            }

            var kept = ForReachOf(question, hasMoved ? SeenThere(last, question) : last);
            kept.AskAgainTick = _tick + (uint)_movement.RepathIntervalTicks;
            // For a unit that hasn't turned yet, a target that stands where it stood is no news.
            bool isNews = hasMoved || isNewReach || last.Turns > 0;
            if (!isNews || !question.MayTurn || !_way.LeadsTo(question.Unit, last.Place) || !_way.IsLong(question.Unit, question.Body.Position, out float way))
            {
                return kept;
            }

            if (!TrySearch(kept, question, map, line, CostOf(way), out var nearer))
            {
                return last;
            }

            kept.SeenTick = _tick;
            kept.AskAgainTick = _tick + (uint)(_movement.RepathIntervalTicks + QueueTicksOf(question));
            return nearer.Answer == StandAnswer.Stand ? nearer : kept;
        }

        /// <summary>
        /// The stand no longer does, since the target moved or the reach is another: the unit steps on to another one, and the step is
        /// counted, or, while it may not (MayStep), keeps this one until the next look. The one place that asks and counts steps: a stand
        /// left because somebody took it or for a nearer one is none.
        /// </summary>
        /// <param name="known">The <paramref name="last"/> answer with what the search is to know besides.</param>
        private ChosenStand LeaveLostStand(in ChosenStand last, in ChosenStand known, in Question question, in NavGridView map, in ShotLine line)
        {
            if (!MayStep(last, question.TargetBody))
            {
                var held = ForReachOf(question, last);
                held.AskAgainTick = _tick + (uint)_movement.RepathIntervalTicks;
                return held;
            }

            if (!TrySearch(known, question, map, line, int.MaxValue, out var next))
            {
                return last;
            }

            if (next.Answer != StandAnswer.Stand || !math.all(next.Place == last.Place))
            {
                next.Steps = OneMore(next.Steps);
            }

            return next;
        }

        /// <summary>Counts on to the most a byte holds.</summary>
        private byte OneMore(byte count)
        {
            return (byte)math.min(count + 1, byte.MaxValue);
        }

        /// <summary>The answer stays for the question's reach; the place that failed for another one is free again.</summary>
        private ChosenStand ForReachOf(in Question question, in ChosenStand last)
        {
            var answer = last;
            if (!last.Reach.Equals(question.Reach))
            {
                answer.Reach = question.Reach;
                answer.HasFailedPlace = false;
                answer.FailedPlace = default;
            }

            return answer;
        }

        /// <summary>The answer stays for a target that has moved: it is where it is seen now, and the next look is due in RepathIntervalTicks.</summary>
        private ChosenStand SeenThere(in ChosenStand last, in Question question)
        {
            var seen = last;
            seen.TargetPosition = question.TargetBody.Position;
            seen.SeenTick = _tick;
            seen.HasFailedPlace = false;
            seen.FailedPlace = default;
            seen.WaitTicks = 0;
            seen.AskAgainTick = _tick + (uint)_movement.RepathIntervalTicks;
            return seen;
        }

        /// <summary>
        /// The skill covers the target from the cell's center and not from the body a little beside it, so a search that counts this cell
        /// would only find it again: it is out until the target moves or the reach is another. If the same happens on the next one, there is
        /// none until then; so two such cells never send the unit back and forth.
        /// </summary>
        private ChosenStand LeaveFailedStand(in ChosenStand last, in Question question, bool isNews, in NavGridView map, in ShotLine line)
        {
            var failed = last;
            failed.TargetPosition = question.TargetBody.Position;
            failed.Reach = question.Reach;
            failed.SeenTick = _tick;
            failed.HasFailedPlace = true;
            failed.FailedPlace = last.Place;
            if (isNews)
            {
                return LeaveLostStand(last, failed, question, map, line);
            }

            if (!last.HasFailedPlace)
            {
                return TrySearch(failed, question, map, line, int.MaxValue, out var next) ? next : last;
            }

            failed.Answer = StandAnswer.None;
            failed.WaitTicks = 0;
            failed.AskAgainTick = ChosenStand.WhenTargetMoves;
            return failed;
        }

        /// <summary>
        /// The answer of a unit without a stand: it searches when it never did or its wait is over, and there is reason to. Where a search
        /// that ran out has led it, with no way on, it asks at once. While it may not turn (MayTurn), it walks to the target itself.
        /// </summary>
        private ChosenStand RenewNoStand(in ChosenStand last, in Question question, in NavGridView map, in ShotLine line)
        {
            bool hasMoved = HasMoved(last, question.TargetBody);
            bool isDue = last.Answer == StandAnswer.NotAsked
                || IsDue(last, hasMoved)
                || (question.HasNoWay && HasArrivedWhereItRanOut(last, question));
            if (!isDue)
            {
                return last;
            }

            if (!question.MayTurn && !question.HasNoWay)
            {
                return hasMoved ? SeenThere(last, question) : last;
            }

            if (!IsAsked(question, out int maxCost) || !TrySearch(last, question, map, line, maxCost, out var chosen))
            {
                return last;
            }

            return chosen;
        }

        private bool HasArrivedWhereItRanOut(in ChosenStand chosen, in Question question)
        {
            return chosen.Answer == StandAnswer.NotKnown && math.distance(question.Body.Position, chosen.Place) <= RoomToStop(question.Body.Radius);
        }

        /// <summary>
        /// The answer is to be looked at again: its wait is over, or, however long that is, the target has moved and RepathIntervalTicks
        /// have passed since it was asked.
        /// </summary>
        private bool IsDue(in ChosenStand chosen, bool hasMoved)
        {
            if (chosen.AskAgainTick == ChosenStand.WhenTargetMoves)
            {
                return hasMoved;
            }

            long askedTick = (long)chosen.AskAgainTick - chosen.WaitTicks;
            return _tick >= chosen.AskAgainTick || (hasMoved && _tick >= askedTick + _movement.RepathIntervalTicks);
        }

        private bool HasMoved(in ChosenStand chosen, in UnitBody targetBody)
        {
            return math.distance(chosen.TargetPosition, targetBody.Position) > _movement.RetargetDistance;
        }

        /// <summary>
        /// A unit without a stand has reason to look for one: there is no way to the target, or the way planned there leads round
        /// something or ends short of it.
        /// </summary>
        /// <param name="maxCost">The way left round, which a stand must save something of; int.MaxValue when it isn't known.</param>
        private bool IsAsked(in Question question, out int maxCost)
        {
            maxCost = int.MaxValue;
            if (question.HasNoWay)
            {
                return true;
            }

            if (!_way.LeadsTo(question.Unit, question.TargetBody.Position))
            {
                return false;
            }

            if (_way.IsPartial(question.Unit))
            {
                return true;
            }

            bool isLong = _way.IsLong(question.Unit, question.Body.Position, out float way);
            maxCost = CostOf(way);
            return isLong;
        }

        /// <summary>How much later whoever was served asks again, for those who still wait. A use by hand takes no part in it.</summary>
        private int QueueTicksOf(in Question question)
        {
            return question.MayWait ? _queueTicks : 0;
        }

        private int CostOf(float way)
        {
            return (int)(way * GridPathfinder.StraightCost);
        }

        /// <summary>
        /// False when the tick's cells are spent and the asker may wait: then the unit keeps the answer it had before this renewal, so
        /// that it asks the same in the next tick.
        /// </summary>
        /// <param name="last">The answer so far: how long it was waited for, which cell failed, how far a search that ran out got.</param>
        /// <param name="maxCost">A stand's way must be shorter; int.MaxValue: any will do.</param>
        private bool TrySearch(in ChosenStand last, in Question question, in NavGridView map, in ShotLine line, int maxCost, out ChosenStand chosen)
        {
            if (question.MayWait && _counts.ClosedCells + _counts.Rays >= _cellsPerTick)
            {
                _refused++;
                chosen = default;
                return false;
            }

            bool isFresh = last.Answer == StandAnswer.NotAsked || HasMoved(last, question.TargetBody) || !last.Reach.Equals(question.Reach);
            bool hasFailedPlace = last.HasFailedPlace && !isFresh;
            var reach = WithRoomToStop(question);
            CollectNear(question.Unit, question.TargetBody.Position, reach.Range + question.TargetBody.Radius + 2f * question.Body.Radius);
            var search = new StandSearch
            {
                User = question.Body,
                Target = question.TargetBody,
                Reach = reach,
                Line = line,
                Taken = _near.AsArray(),
                TouchDistance = _movement.WaypointReachDistance,
                MaxCost = maxCost,
                MaxCells = question.HasNoWay ? _movement.MaxSearchNodes : _decisions.StandSearchCells,
                MayTakeHeld = question.HasNoWay && maxCost == int.MaxValue,
                HasFailedCell = hasFailedPlace,
                FailedCell = map.ToCell(last.FailedPlace),
            };
            var result = search.Find(map, ref _scratch, out var cell);
            _counts.Searches++;
            _counts.ClosedCells += _scratch.LastClosedCount;
            _counts.Rays += search.Rays;

            // A unit that walks on after a search that ran out gets nearer to a stand it could find, so its wait doesn't grow.
            bool isGettingNearer = result == PathResult.Partial && !question.HasNoWay;
            int lastWait = isFresh || isGettingNearer ? 0 : last.WaitTicks;
            chosen = new ChosenStand
            {
                Target = question.Target,
                TargetPosition = question.TargetBody.Position,
                Reach = question.Reach,
                Turns = last.Turns,
                Steps = last.Steps,
                SeenTick = _tick,
                HasFailedPlace = hasFailedPlace,
                FailedPlace = hasFailedPlace ? last.FailedPlace : default,
                WaitTicks = math.max(_movement.RepathIntervalTicks, math.min(2 * lastWait, _decisions.UnreachableRetryTicks)),
            };
            switch (result)
            {
                case PathResult.Found:
                    chosen.Answer = StandAnswer.Stand;
                    chosen.Place = map.ToWorld(cell);
                    // For one that somebody holds a free one is looked for again, later and later. That wait starts here: the one before
                    // was for another answer, and a use is refused by its length (HasWaitedForRoom).
                    int heldWait = last.Answer == StandAnswer.Stand ? chosen.WaitTicks : _movement.RepathIntervalTicks;
                    chosen.WaitTicks = search.IsHeld ? heldWait : 0;
                    break;

                case PathResult.Partial:
                    chosen.Answer = StandAnswer.NotKnown;
                    chosen.Place = map.ToWorld(cell);
                    if (question.HasNoWay && !isFresh && last.Answer == StandAnswer.NotKnown)
                    {
                        KeepNearerPlace(ref chosen, last, question);
                    }

                    break;

                default:
                    chosen.Answer = StandAnswer.None;
                    break;
            }

            bool holdsUntilMove = chosen.Answer == StandAnswer.None && hasFailedPlace;
            chosen.AskAgainTick = holdsUntilMove ? ChosenStand.WhenTargetMoves : _tick + (uint)(math.max(chosen.WaitTicks, _movement.RepathIntervalTicks) + QueueTicksOf(question));
            return true;
        }

        /// <summary>
        /// Walking on from place to place, a unit must get nearer to the target each time: one that doesn't keeps the place it walks to,
        /// and once there it is at the end of what searches can find.
        /// </summary>
        private void KeepNearerPlace(ref ChosenStand chosen, in ChosenStand last, in Question question)
        {
            var target = question.TargetBody.Position;
            if (math.distance(chosen.Place, target) < math.distance(last.Place, target))
            {
                return;
            }

            chosen.Place = last.Place;
            chosen.Answer = HasArrivedWhereItRanOut(last, question) ? StandAnswer.None : StandAnswer.NotKnown;
        }

        /// <summary>The question's reach from anywhere the unit's walk to a cell's center may end.</summary>
        private SkillReach WithRoomToStop(in Question question)
        {
            var reach = question.Reach;
            float room = RoomToStop(question.Body.Radius);
            return new SkillReach(reach.Range - room, reach.MinRange > 0f ? reach.MinRange + room : 0f, reach.NeedsLine, reach.IsBodyWide);
        }

        /// <summary>
        /// How far beside a cell's center a walk there may end: up to WaypointReachDistance, and for a body wider than a cell as far as
        /// what blocks the cells beside it, in a corner on two sides, holds it off. Such a body has arrived that far off in the open too: up
        /// to 0.38 tiles for the widest (ContentBlobBuilder.MaxWideBodyRadius). No shipped unit with a bow is that wide.
        /// </summary>
        private float RoomToStop(float bodyRadius)
        {
            return _movement.WaypointReachDistance + math.SQRT2 * math.max(0f, bodyRadius - HalfCell);
        }

        /// <summary>Another unit stands, or will, where the unit's body would have to be.</summary>
        private bool IsTaken(Entity unit, in UnitBody there)
        {
            CollectNear(unit, there.Position, there.Radius - _movement.WaypointReachDistance);
            return _near.Length > 0;
        }

        /// <summary>The others whose body reaches nearer to the place than this. Who stands where is collected once a location and tick.</summary>
        private void CollectNear(Entity unit, float2 place, float distance)
        {
            if (!_isTakenKnown)
            {
                CollectTaken();
                _isTakenKnown = true;
            }

            _near.Clear();
            for (int i = 0; i < _taken.Length; i++)
            {
                var other = _taken[i];
                if (other.Unit != unit && math.distance(other.Body.Position, place) < distance + other.Body.Radius)
                {
                    _near.Add(other.Body);
                }
            }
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

        /// <summary>Who wants to use what on whom, from where to where.</summary>
        private struct Question
        {
            public Entity Unit;
            public Entity Target;
            public UnitBody Body;
            public UnitBody TargetBody;
            /// <summary>For a use at a place counted from the user's center.</summary>
            public SkillReach Reach;
            /// <summary>No path leads to the target (Stands.HasNoWay).</summary>
            public bool HasNoWay;
            /// <summary>The tick's cells being spent, it is answered in a later one.</summary>
            public bool MayWait;
            /// <summary>It may leave the way it is on (Stands.MayTurn).</summary>
            public bool MayTurn;
        }
    }
}
