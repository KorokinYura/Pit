using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// A manually controlled character of the observed group follows its ManualOrder, after a skill-bar slot used by hand
    /// that waits in it (TryHandUse), for which it walks up to the one or the point the player named (TryWalkToUse).
    /// Orders ignore the character's SearchRadius.
    /// An attack order on an enemy that cannot be reached keeps trying until the target dies or leaves; a move order
    /// ends on arrival or when no path leads to the point; a use ends when no path leads to its target.
    /// </summary>
    internal struct ManualOrders
    {
        /// <summary>IsStandReached: far longer than letting a file of walkers pass takes, which is about a second: 20 ticks, 2 s, as shipped.</summary>
        private const int StandStillIntervals = 4;

        /// <summary>
        /// Spread: a manually controlled character that follows its orders (IsFollowingOrders) and is ordered to attack a
        /// living enemy of this location claims that enemy for its group before anyone decides, as an autobattle pick
        /// would, so the group's autobattle members take other enemies while any is left.
        /// </summary>
        public void ReserveManualTarget(Entity character, ref DecisionContext context)
        {
            var order = context.ManualOrders[character];
            if (order.Kind != ManualOrderKind.Attack || !context.IsFollowingOrders(character))
            {
                return;
            }

            var group = context.GroupMembers[character].Group;
            bool isSpread = context.Tactics.TryGetComponent(group, out var tactics) && tactics.Mode == GroupTargetMode.Spread;
            if (isSpread && IsLivingEnemyHere(character, order.Target, ref context))
            {
                context.Leaders.Claim(group, order.Target);
            }
        }

        public void FollowManualOrder(Entity character, in NavGridView map, ref SkillBlob basicAttack, ref DecisionContext context)
        {
            var order = context.ManualOrders[character];
            bool isAttacking = order.Kind == ManualOrderKind.Attack && IsLivingEnemyHere(character, order.Target, ref context);
            var group = context.GroupMembers[character].Group;
            if (isAttacking && context.Leaders.IsLeader(character, group))
            {
                // A watched manual leader's attack order is its group's focus target, also while it walks to use a slot and in the tick it does.
                context.Leaders.SetLeaderTarget(group, order.Target);
            }

            if (TryHandUse(character, order, isAttacking ? order.Target : Entity.Null, map, ref context))
            {
                return;
            }

            switch (order.Kind)
            {
                case ManualOrderKind.Move:
                    FollowMoveOrder(character, order.Position, ref context);
                    return;

                case ManualOrderKind.Attack:
                    if (isAttacking)
                    {
                        context.Engage(character, order.Target, ref basicAttack, true);
                        return;
                    }

                    // The target died or left: the order is done.
                    context.EndOrder(character);
                    context.MoveIntents.SetComponentEnabled(character, false);
                    return;

                default:
                    // No order: never move, but hit the nearest enemy its attack covers from here.
                    context.MoveIntents.SetComponentEnabled(character, false);
                    if (context.CanUse(character, ref basicAttack, default))
                    {
                        var enemy = context.HandTargets.NearestEnemy(character, context.ReachOf(character, ref basicAttack, 1));
                        if (enemy != Entity.Null)
                        {
                            context.Act(character, basicAttack.Id, enemy);
                        }
                    }

                    return;
            }
        }

        /// <summary>
        /// The skill-bar slot used by hand that waits in the order: a busy character (BusyUnits) keeps it waiting; once it is
        /// free, its skill (an item's use skill) is used at the place the player pointed at (an aimed skill:
        /// SkillBlob.IsAimed; with nobody needed there), on the living enemy or ally the player named
        /// (SkillBlob.TakesNamedUnit), on the dead member it named, or, for a skill that goes at once, on the target
        /// HandUseTarget picks. Whoever the player named is binding; a use that names nothing for a skill that needs it never
        /// waits here (HandUseRefusal.IsUnaimed). While the one or the point (NeedsPoint) it named is out of reach, or a shot's
        /// line or a charge's way to it blocked, the character walks there (TryWalkToUse), unless an order came after the use
        /// (UseWalk.Forbidden). True when it is used or walked for in this tick, so nothing else is done. With its skill gone,
        /// not usable by then (HandUseRefusal, asked in every tick of the walk too), no target, no way there, or refused by
        /// SkillHits.CollectStartTargets (IsStartRefused), as the swing start asks it in the same tick, it is refused with the
        /// reason. Used or refused it waits no more; the order beside it stays.
        /// </summary>
        private bool TryHandUse(Entity character, in ManualOrder order, Entity attackTarget, in NavGridView map, ref DecisionContext context)
        {
            if (!order.HasUse || context.Busy.IsBusy(character))
            {
                return false;
            }

            var skillId = context.Content.Value.UsedSkill(order.UseSkillId, order.UseItemId);
            int skillIndex = context.Content.Value.FindSkill(skillId);
            if (skillIndex < 0)
            {
                // Removed from content since the slot was filled.
                context.RefuseUse(character, HandUseRefusal.Unusable);
                return false;
            }

            if (default(HandUseRefusal).IsRefused(character, skillId, order.UseItemId, ref context.Usability, context.Content, context.Tick, out var reason))
            {
                context.RefuseUse(character, reason);
                return false;
            }

            ref var skill = ref context.Content.Value.Skills[skillIndex];
            int level = context.Levels.LevelOfUse(character, ref skill, order.UseItemId, ref context.Content.Value);
            bool isNamed = NeedsNamedOne(ref skill);
            bool isPoint = NeedsPoint(ref skill);
            if (!TryFindTarget(character, order.UseAim, attackTarget, ref skill, level, ref context, out var target, out var aim, out reason))
            {
                context.RefuseUse(character, reason);
                return false;
            }

            var start = isNamed ? CheckNamed(character, target, ref skill, level, ref context)
                : isPoint ? CheckPoint(character, aim, ref skill, level, ref context)
                : CheckStart(character, target, aim, ref skill, level, ref context);
            bool isOutOfReach = start == SkillUseResult.OutOfRange || start == SkillUseResult.NoClearLine;
            if ((isNamed || isPoint) && isOutOfReach && order.UseWalk != UseWalk.Forbidden)
            {
                if (TryWalkToUse(character, order, start, target, aim, ref skill, level, map, ref context, out reason))
                {
                    return true;
                }

                context.RefuseUse(character, reason);
                return false;
            }

            // Asked only for a use refused anyway, so no other one casts a ray more.
            bool isWayBlocked = order.IsWayBlocked
                || (start == SkillUseResult.TooClose
                    && !context.ReachOf(character, ref skill, level).HasClearLine(context.Body(character), context.Body(target), context.Line));
            if (IsStartRefused(start, isNamed || isPoint, isWayBlocked, ref skill, out reason))
            {
                context.RefuseUse(character, reason);
                return false;
            }

            if (order.Kind == ManualOrderKind.None || order.IsWalkingToUse)
            {
                // Nothing left to walk for: a walk to use this slot is over, and without an order so is one left from autobattle.
                context.MoveIntents.SetComponentEnabled(character, false);
            }

            context.ClearUse(character);
            context.Act(character, skill.Id, target, order.UseItemId, aim);
            return true;
        }

        /// <summary>
        /// Walks toward the one or the point the player named until the skill reaches it, as an attack order does
        /// (DecisionContext.Approach); the walk ends a move order. False with the reason when the character would walk for
        /// nothing: the one named would not take the buff, or no path leads there. That is known at once from the map's connected
        /// regions; where they say nothing (a search out of its budget) the second failed search in a row says it, since the
        /// target may move and the first may have been bad luck. A point where nobody can stand stays there, so that is no way at
        /// once too, but for one on deep water: to it, and to a point across deep water, the walk goes to a shore the skill reaches
        /// it from (TryFindStand), chosen once, as it starts; with none, or there without being able to use it, that is no way
        /// either. Units don't count for a path, so one that stands in the way fails none. No path is
        /// NoWayThere, but for a charge in range whose way is blocked NoClearWay.
        /// </summary>
        /// <param name="start">Why it can't be used from here: out of range, or its line or way blocked.</param>
        private bool TryWalkToUse(Entity character, ManualOrder order, SkillUseResult start, Entity target, in SkillAim aim, ref SkillBlob skill, int level, in NavGridView map, ref DecisionContext context, out FixedString128Bytes reason)
        {
            reason = default;
            if (!aim.IsPlace && context.Hits.IsBuffRefused(target, ref skill, level, context.Content))
            {
                reason = HandUseRefusal.StrongerEffect;
                return false;
            }

            order.IsWayBlocked = start == SkillUseResult.NoClearLine;
            var body = context.Body(character);
            var targetBody = aim.IsPlace ? new UnitBody(aim.Place, 0f) : BodyOf(target, ref skill, ref context);
            var reach = context.ReachOf(character, ref skill, level);
            if (aim.IsPlace)
            {
                reach = reach.FromCenterOf(body);
            }

            bool isStarting = !order.IsWalkingToUse;
            if (isStarting && !TryChooseStand(character, ref order, aim, ref skill, level, map, ref context))
            {
                reason = HandUseRefusal.NoWayThere;
                return false;
            }

            bool isStandReached = order.HasUseStand && !isStarting && IsStandReached(character, ref order, ref context);
            bool isNowhere = !order.HasUseStand
                && ((aim.IsPlace && !map.IsWalkable(map.ToCell(aim.Place))) || IsCutOff(body.Position, targetBody.Position, map));
            // A search counts only once this walk began: the last one may have been for an order.
            bool hasJustFailed = order.IsWalkingToUse && context.HasWalkJustFailed(character, out _);
            bool hasFailedBefore = order.UseWalk == UseWalk.SearchFailed;
            if (isStandReached || isNowhere || (hasJustFailed && hasFailedBefore))
            {
                if (order.IsWayBlocked && skill.IsCharge)
                {
                    reason = HandUseRefusal.NoClearWay;
                }
                else
                {
                    reason = HandUseRefusal.NoWayThere;
                }

                return false;
            }

            bool isStillFailed = hasFailedBefore && context.Paths[character].PathFailed;
            order.UseWalk = hasJustFailed || isStillFailed ? UseWalk.SearchFailed : UseWalk.Walking;
            if (order.Kind == ManualOrderKind.Move)
            {
                order.Kind = ManualOrderKind.None;
                order.Position = default;
            }

            context.ManualOrders[character] = order;
            if (order.HasUseStand)
            {
                context.Move(character, order.UseStand, 0f);
            }
            else
            {
                context.Approach(character, targetBody, reach, true);
            }

            return true;
        }

        /// <summary>
        /// As the walk starts: for a place on or across deep water the shore to use the skill from (TryFindStand) goes into the
        /// order. False when there is none; true as well for a use that needs none.
        /// </summary>
        private bool TryChooseStand(Entity character, ref ManualOrder order, in SkillAim aim, ref SkillBlob skill, int level, in NavGridView map, ref DecisionContext context)
        {
            if (!aim.IsPlace || !IsOnOrAcrossWater(context.Body(character).Position, aim.Place, map))
            {
                return true;
            }

            order.HasUseStand = TryFindStand(character, aim, ref skill, level, map, ref context, out order.UseStand);
            return order.HasUseStand;
        }

        /// <summary>
        /// The walk to the order's stand is over: the character is there, or it covers the stand and has stood still for
        /// StandStillIntervals repath intervals (somebody holds its center for good). A shorter stop is no end, unlike a move
        /// order's (HasArrived): a walker also stands still while it lets another one pass. Counts the ticks in the order.
        /// They are ticks in a row: whoever is held from its way in between (a swing, a push) begins anew.
        /// </summary>
        private bool IsStandReached(Entity character, ref ManualOrder order, ref DecisionContext context)
        {
            if (context.Paths[character].IsHeld)
            {
                // Whoever was busy comes by here in its first free tick: movement held it in the tick before.
                order.StandStillTicks = 0;
                return false;
            }

            if (math.distance(context.Body(character).Position, order.UseStand) <= context.ReachDistance)
            {
                return true;
            }

            order.StandStillTicks = HasArrived(character, order.UseStand, ref context) ? order.StandStillTicks + 1 : 0;
            return order.StandStillTicks >= StandStillIntervals * context.RepathIntervalTicks;
        }

        /// <summary>
        /// The point is on deep water, or on ground one can stand on with deep water on the straight line there. One on a wall or
        /// outside the map is neither.
        /// </summary>
        private bool IsOnOrAcrossWater(float2 from, float2 point, in NavGridView map)
        {
            var cell = map.ToCell(point);
            return map.IsDeepWater(cell) || (map.IsWalkable(cell) && map.IsDeepWaterBetween(from, point));
        }

        /// <summary>
        /// Where to use the skill at the place from: of the cells the character can walk to whose center has the place in reach, with
        /// ReachDistance to spare as a walk may end that far from it, and for a shot a clear line, the one nearest to the character,
        /// as the crow flies (of equally near ones the first, row-major). It looks only at the cells within reach of the place, and
        /// casts a ray only for one nearer than the best so far.
        /// </summary>
        private bool TryFindStand(Entity character, in SkillAim aim, ref SkillBlob skill, int level, in NavGridView map, ref DecisionContext context, out float2 stand)
        {
            stand = default;
            float range = context.ReachOf(character, ref skill, level).Range - context.ReachDistance;
            var user = context.Body(character).Position;
            var start = map.ToCell(user);
            var low = math.max(map.ToCell(aim.Place - range), int2.zero);
            var high = math.min(map.ToCell(aim.Place + range), map.Size - 1);
            float nearest = float.MaxValue;
            for (int y = low.y; y <= high.y; y++)
            {
                for (int x = low.x; x <= high.x; x++)
                {
                    var cell = new int2(x, y);
                    var center = map.ToWorld(cell);
                    float distance = math.distance(user, center);
                    if (distance < nearest
                        && math.distance(center, aim.Place) <= range
                        && map.AreConnected(start, cell)
                        && aim.IsLineClear(center, ref skill, context.Line))
                    {
                        nearest = distance;
                        stand = center;
                    }
                }
            }

            return nearest < float.MaxValue;
        }

        /// <summary>Both stand on walkable cells of regions that no path joins (NavGridView.AreConnected).</summary>
        private bool IsCutOff(float2 from, float2 to, in NavGridView map)
        {
            var start = map.ToCell(from);
            var goal = map.ToCell(to);
            return map.IsWalkable(start) && map.IsWalkable(goal) && !map.AreConnected(start, goal);
        }

        /// <summary>The living unit's body, or for a skill that raises the place the dead member lies at.</summary>
        private UnitBody BodyOf(Entity target, ref SkillBlob skill, ref DecisionContext context)
        {
            return skill.Target == SkillTarget.FallenAlly && context.FallenReach.TryFindPlace(target, context.LocationIndex, out var place)
                ? new UnitBody(place, 0f)
                : context.Body(target);
        }

        /// <summary>The skill is used on one the player names: a living unit, or a dead member.</summary>
        private bool NeedsNamedOne(ref SkillBlob skill)
        {
            return skill.TakesNamedUnit || skill.Target == SkillTarget.FallenAlly;
        }

        /// <summary>The skill is used at a point the character has to reach; a cone only turns to its place.</summary>
        private bool NeedsPoint(ref SkillBlob skill)
        {
            return skill.IsAimed && skill.Target != SkillTarget.EnemiesInCone;
        }

        /// <summary>
        /// Whom or what place the use goes to: the one the player pointed at, for a skill that needs that, else HandUseTarget's.
        /// False with the reason. That it named one was asked at the click (HandUseRefusal.IsUnaimed); the one named is
        /// checked after this (CheckNamed).
        /// </summary>
        private bool TryFindTarget(Entity character, in SkillAim pointed, Entity attackTarget, ref SkillBlob skill, int level, ref DecisionContext context, out Entity target, out SkillAim aim, out FixedString128Bytes reason)
        {
            target = Entity.Null;
            aim = default;
            reason = default;
            if (skill.IsAimed)
            {
                aim.Kind = AimKind.Place;
                aim.Place = pointed.Place;
                return true;
            }

            if (NeedsNamedOne(ref skill))
            {
                target = pointed.NamedUnit;
                if (skill.TakesNamedUnit)
                {
                    // The swing remembers it, and lands though the target leaves the reach (SkillHits.CollectTargets).
                    aim = new SkillAim { Kind = AimKind.Unit, Unit = target };
                }

                return true;
            }

            target = context.HandTargets.Pick(character, attackTarget, ref skill, level);
            reason = "No target in range.";
            return target != Entity.Null;
        }

        /// <summary>What the swing start would say to this use, in the same tick.</summary>
        private SkillUseResult CheckStart(Entity character, Entity target, in SkillAim aim, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return context.Hits.CollectStartTargets(character, target, aim, ref skill, level, context.Content, context.Combat, context.Line, context.Sensor, ref context.HitTargets);
        }

        /// <summary>The same for the one the player named: the swing start asks only for its side, but by hand a heal stays in the group.</summary>
        private SkillUseResult CheckNamed(Entity character, Entity unit, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return skill.TakesNamedAlly && !IsInGroupOf(character, unit, ref context)
                ? SkillUseResult.InvalidTarget
                : CheckStart(character, unit, default, ref skill, level, ref context);
        }

        /// <summary>The same for a point: the swing start asks only for a shot's clear line there, the range counts here.</summary>
        private SkillUseResult CheckPoint(Entity character, in SkillAim aim, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return context.ReachOf(character, ref skill, level).IsPointInRange(context.Body(character), aim.Place)
                ? CheckStart(character, Entity.Null, aim, ref skill, level, ref context)
                : SkillUseResult.OutOfRange;
        }

        /// <summary>
        /// The words for what SkillHits.CollectStartTargets refuses: a blocked line or way, an enemy too close (nobody walks
        /// for it; but the blocked line or way is named when there is one between them too (<paramref name="isWayBlocked"/>), since
        /// stepping back would not help, and when the walk that was to clear it ended there: a player who never saw the enemy
        /// near would read "Too close." as a mistake), an exclusive buff, and whom or the point the player named
        /// (<paramref name="isNamed"/>) out of range, no enemy or ally here, or a member that can't be raised any more. Any other
        /// refusal is left to the swing start.
        /// </summary>
        private bool IsStartRefused(SkillUseResult start, bool isNamed, bool isWayBlocked, ref SkillBlob skill, out FixedString128Bytes reason)
        {
            switch (start)
            {
                case SkillUseResult.NoClearLine:
                case SkillUseResult.TooClose when isWayBlocked:
                    reason = BlockedWords(ref skill);
                    return true;

                case SkillUseResult.TooClose:
                    reason = HandUseRefusal.TooClose;
                    return true;

                case SkillUseResult.StrongerEffectActive:
                    reason = HandUseRefusal.StrongerEffect;
                    return true;

                case SkillUseResult.OutOfRange when skill.Target == SkillTarget.FallenAlly:
                    reason = HandUseRefusal.TooFarToRaise;
                    return true;

                case SkillUseResult.InvalidTarget when skill.Target == SkillTarget.FallenAlly:
                    reason = HandUseRefusal.NoLongerRaisable;
                    return true;

                case SkillUseResult.OutOfRange when isNamed:
                    reason = HandUseRefusal.OutOfRange;
                    return true;

                case SkillUseResult.InvalidTarget when isNamed && skill.TakesNamedEnemy:
                    reason = HandUseRefusal.NoEnemyThere;
                    return true;

                case SkillUseResult.InvalidTarget when isNamed:
                    reason = HandUseRefusal.NoAllyThere;
                    return true;

                default:
                    reason = default;
                    return false;
            }
        }

        /// <summary>What stops a shot, and what stops a charge, whose user's whole body needs the way.</summary>
        private FixedString128Bytes BlockedWords(ref SkillBlob skill)
        {
            if (skill.IsCharge)
            {
                return HandUseRefusal.NoClearWay;
            }

            return ShotLine.NotClear;
        }

        private bool IsInGroupOf(Entity character, Entity other, ref DecisionContext context)
        {
            return context.GroupMembers.TryGetComponent(other, out var member) && member.Group == context.GroupMembers[character].Group;
        }

        /// <summary>Walks to the ordered point; the order ends on arrival, when stuck covering it, or when no path leads there.</summary>
        private void FollowMoveOrder(Entity character, float2 position, ref DecisionContext context)
        {
            var path = context.Paths[character];
            bool unreachable = path.PathFailed && math.distance(path.PlannedTarget, position) <= context.ReachDistance;
            if (HasArrived(character, position, ref context) || unreachable)
            {
                context.EndOrder(character);
                context.MoveIntents.SetComponentEnabled(character, false);
                return;
            }

            context.Move(character, position, 0f);
        }

        /// <summary>
        /// The walk to the point is over. A body stuck while covering the point also counts: the exact spot may be too close to a
        /// wall to stand on. One held from its way (PathState.IsHeld) stands still too, or flies over the point, and goes on after
        /// that. Not asked in the tick a walk starts: a body that covers the point has not moved yet, as if it were stuck.
        /// </summary>
        private bool HasArrived(Entity character, float2 position, ref DecisionContext context)
        {
            var body = context.Body(character);
            float distance = math.distance(body.Position, position);
            bool isStuck = math.length(context.Velocities[character].Linear) < context.ReachDistance;
            return !context.Paths[character].IsHeld && (distance <= context.ReachDistance || (distance <= body.Radius && isStuck));
        }

        private bool IsLivingEnemyHere(Entity character, Entity target, ref DecisionContext context)
        {
            // A recalled or destroyed target is no living unit any more.
            return new LivingUnits(context.Teams, context.Dead, context.Entities).IsAliveIn(target, context.LocationIndex)
                && context.Teams[target].Value != context.Teams[character].Value;
        }
    }
}
