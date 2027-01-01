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
    /// A manually controlled character follows its ManualOrder, after a skill-bar slot or a consumable of the bag used by hand
    /// that waits in it (TryHandUse), for which it walks up to the one or the point the player named (TryWalkToUse). Orders
    /// ignore the character's SearchRadius. An attack order on an enemy that cannot be reached keeps trying until the target
    /// dies or leaves; a move order ends on arrival or when no path leads to the point; a follow order goes on until the ally
    /// dies or leaves; an approach order ends beside its NPC, where the character talks to it, at its passage, which its group
    /// then goes through (both Arrivals), or where a move order would; a use ends when no path leads to its target.
    /// </summary>
    internal struct ManualOrders
    {
        private AutobattleTargets _targets;

        /// <summary>
        /// Spread: a manually controlled character that is under orders (IsUnderOrders) and is ordered to attack a
        /// living enemy of this location claims that enemy for its group before anyone decides, as an autobattle pick
        /// would, so the group's autobattle members take other enemies while any is left.
        /// </summary>
        public void ReserveManualTarget(Entity character, ref DecisionContext context)
        {
            var order = context.ManualOrders[character];
            if (order.Kind != ManualOrderKind.Attack || !context.IsUnderOrders(character))
            {
                return;
            }

            var group = context.GroupMembers[character].Group;
            bool isSpread = context.Tactics.TryGetComponent(group, out var tactics) && tactics.Mode == GroupTargetMode.Spread;
            if (isSpread && IsLivingEnemyHere(character, order.Target, ref context))
            {
                context.Leaders.Claim(group, order.Target, SpreadClaimKind.Attacked);
            }
        }

        /// <summary>
        /// Carries out the order and the hand use. False when there is neither (a use refused just now is none any more), or when
        /// it stands by the ally it follows, so the character may attack by itself (AutoAttack); a busy one whose use waits stands.
        /// </summary>
        public bool TryCarryOut(Entity character, in NavGridView map, NativeArray<Entity> enemies, ref SkillBlob basicAttack, ref DecisionContext context)
        {
            var order = context.ManualOrders[character];
            if (order.Kind == ManualOrderKind.Follow && !IsAllyHere(character, order.Target, ref context))
            {
                // Asked in every tick, a walk for a use included: the ally may be back before it ends. Nobody gave the character a
                // place of its own, so it holds none.
                context.EndOrder(character);
                context.EndHold(character);
                order = context.ManualOrders[character];
            }

            bool isAttacking = order.Kind == ManualOrderKind.Attack && IsLivingEnemyHere(character, order.Target, ref context);
            var group = context.GroupMembers[character].Group;
            var target = isAttacking ? order.Target : order.AutoTarget;
            if (context.Leaders.IsLeader(character, group) && (isAttacking || IsLivingEnemyHere(character, target, ref context)))
            {
                // Whom a manual leader attacks is its group's focus target, also while it walks to use a slot and in the tick it does.
                context.Leaders.SetLeaderTarget(group, target);
            }

            if (TryHandUse(character, order, isAttacking ? order.Target : Entity.Null, map, ref context))
            {
                return true;
            }

            switch (order.Kind)
            {
                case ManualOrderKind.Move:
                    context.Stands.Forget(character);
                    WalkToPlace(character, order.Position, ref context);
                    return true;

                case ManualOrderKind.Attack:
                    if (isAttacking)
                    {
                        context.Engage(character, order.Target, ref basicAttack, map, true);
                        return true;
                    }

                    // The target died or left: the order is done.
                    context.EndOrder(character);
                    context.Stay(character);
                    return true;

                case ManualOrderKind.Approach:
                    context.Stands.Forget(character);
                    WalkUpTo(character, order, ref context);
                    return true;

                case ManualOrderKind.Follow:
                    return TryFollowAlly(character, order.Target, map, enemies, ref basicAttack, ref context);

                default:
                    if (!context.ManualOrders[character].HasUse)
                    {
                        return false;
                    }

                    context.Stay(character);
                    return true;
            }
        }

        /// <summary>
        /// The skill-bar slot or the bag's consumable used by hand that waits in the order: a busy character (BusyUnits) keeps
        /// it waiting; once it is free, its skill (an item's use skill) is used at the place the player pointed at (an aimed
        /// skill: SkillBlob.IsAimed; with nobody needed there), on the living enemy or ally the player named
        /// (SkillBlob.TakesNamedUnit), on the dead member it named, or, for a skill that goes at once, on the target
        /// HandUseTarget picks. Whoever the player named is binding; a use that names nothing for a skill that needs it never
        /// waits here (HandUseRefusal.IsUnaimed). While the one or the point (NeedsPoint) it named is out of reach, or its line
        /// or a charge's way to it blocked, the character walks there (TryWalkToUse), unless an order came after the use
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
            // With a move or follow order still running it goes on holding: a heal on a retreat doesn't send it back to the enemies.
            if (order.UseItemId.IsNone && order.Kind == ManualOrderKind.None)
            {
                context.EndHold(character);
            }

            context.Act(character, skill.Id, target, order.UseItemId, aim);
            return true;
        }

        /// <summary>
        /// Walks toward the one or the point the player named until the skill reaches it, or to the place it reaches it from on this
        /// side of whatever stands between (Stands), as an attack order does; the walk ends a move or approach order. False with the reason when the
        /// character would walk for nothing: the one named would not take the buff, or no path leads there and there is no such place.
        /// That no path leads there is known at once from the map's connected regions; where they say nothing (a search out of its
        /// budget) the second failed search in a row says it, since the target may move and the first may have been bad luck. A point on
        /// a blocked cell that is not low, or off the map, is no way at once too: nobody looks for a place. Units don't count for a
        /// path, so one that stands in the way fails none. No path is NoWayThere, but for a charge in range whose way is blocked
        /// NoClearWay; with nothing but places others don't leave it is NoRoomThere in the end.
        /// </summary>
        /// <param name="start">Why it can't be used from here: out of range, or its line or way blocked.</param>
        private bool TryWalkToUse(Entity character, ManualOrder order, SkillUseResult start, Entity target, in SkillAim aim, ref SkillBlob skill, int level, in NavGridView map, ref DecisionContext context, out FixedString128Bytes reason)
        {
            reason = default;
            if (!aim.IsPlace && context.Hits.IsBuffRefused(character, target, ref skill, level, context.EffectRules, context.Content))
            {
                reason = HandUseRefusal.StrongerEffect;
                return false;
            }

            order.IsWayBlocked = start == SkillUseResult.NoClearLine;
            var body = context.Body(character);
            var targetBody = aim.IsPlace ? new UnitBody(aim.Place, 0f) : BodyOf(target, ref skill, ref context);
            var reach = context.ReachOf(character, ref skill, level);

            var cell = map.ToCell(targetBody.Position);
            bool isPlaceBlocked = aim.IsPlace && !map.IsWalkable(cell) && !map.IsLow(cell);
            float2 stand = default;
            bool hasStand = !isPlaceBlocked && context.Stands.TryFind(character, target, targetBody, reach, map, context.Line, false, out stand);
            if (hasStand && context.Stands.HasWaitedForRoom(character))
            {
                reason = HandUseRefusal.NoRoomThere;
                return false;
            }

            bool isNowhere = isPlaceBlocked || (!hasStand && context.Stands.HasNoWay(body.Position, targetBody.Position, map));
            // A search counts only once this walk began: the last one may have been for an order.
            bool hasJustFailed = order.IsWalkingToUse && context.HasWalkJustFailed(character, out _);
            bool hasFailedBefore = order.UseWalk == UseWalk.SearchFailed;
            if (isNowhere || (hasJustFailed && hasFailedBefore))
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
            if (order.Kind is ManualOrderKind.Move or ManualOrderKind.Approach)
            {
                order.Kind = ManualOrderKind.None;
                order.Position = default;
                order.Target = default;
            }

            context.ManualOrders[character] = order;
            // Nobody pays for this walk from the chase of the auto-attack, so it ends it.
            context.Memory.Forget(character);
            if (hasStand)
            {
                context.Move(character, stand, 0f);
            }
            else
            {
                context.Stands.Approach(character, targetBody, aim.IsPlace ? reach.FromCenterOf(body) : reach, context.Line, true);
            }

            return true;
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
            return context.Hits.CollectStartTargets(character, target, aim, ref skill, level, context.Content, context.Combat, context.EffectRules, context.Line, context.Sensor, ref context.HitTargets);
        }

        /// <summary>The same for the one the player named: the swing start asks only for its side, but by hand a heal stays in the group.</summary>
        private SkillUseResult CheckNamed(Entity character, Entity unit, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return skill.TakesNamedAlly && !IsInGroupOf(character, unit, ref context)
                ? SkillUseResult.InvalidTarget
                : CheckStart(character, unit, default, ref skill, level, ref context);
        }

        /// <summary>The same for a point: the swing start asks only for the clear line a skill may need there, the range counts here.</summary>
        private SkillUseResult CheckPoint(Entity character, in SkillAim aim, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return context.ReachOf(character, ref skill, level).IsPointInRange(context.Body(character), aim.Place)
                ? CheckStart(character, Entity.Null, aim, ref skill, level, ref context)
                : SkillUseResult.OutOfRange;
        }

        /// <summary>
        /// The words for what SkillHits.CollectStartTargets refuses: an ally that knows a skill which skips those who do, a blocked
        /// line or way, an enemy too close, an exclusive buff, and whom or the point the player named (<paramref name="isNamed"/>)
        /// out of range, no enemy or ally here, or a member that can't be raised any more. Any other refusal is left to the swing
        /// start. Nobody walks for an enemy too close. The blocked line or way is named instead of it when there is one between them
        /// too (<paramref name="isWayBlocked"/>), since stepping back would not help, and when the walk that was to clear it ended
        /// there: a player who never saw the enemy near would read "Too close." as a mistake.
        /// </summary>
        private bool IsStartRefused(SkillUseResult start, bool isNamed, bool isWayBlocked, ref SkillBlob skill, out FixedString128Bytes reason)
        {
            switch (start)
            {
                case SkillUseResult.TargetKnowsSkill:
                    reason = HandUseRefusal.KnowsSkill;
                    return true;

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

        /// <summary>What stops a shot or any other line, and what stops a charge, whose user's whole body needs the way.</summary>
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
        private void WalkToPlace(Entity character, float2 position, ref DecisionContext context)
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
        /// Walks to the place beside the NPC until the character is near enough to talk (TalkRule), or to the passage until it is at
        /// it (PassageRule), which it may be at once. A walk that ends too far away, since no way leads nearer, ends the order
        /// without either.
        /// </summary>
        private void WalkUpTo(Entity character, in ManualOrder order, ref DecisionContext context)
        {
            var group = context.GroupMembers[character].Group;
            if (context.CanTalkTo(character, order.Target))
            {
                context.Arrivals.AddTalk(character, context.PersistentIds[character].Value, group == context.ObservedGroup, order.Target);
            }
            else if (context.IsAtPassage(character, order.Target))
            {
                ref var content = ref context.Content.Value;
                bool isWayHome = content.Locations[content.FindLocation(context.Passages[order.Target].Target)].IsHub;
                context.Arrivals.AddPassage(group, order.Target, isWayHome);
            }
            else
            {
                WalkToPlace(character, order.Position, ref context);
                return;
            }

            context.EndOrder(character);
            context.MoveIntents.SetComponentEnabled(character, false);
        }

        /// <summary>
        /// Whether the character walks after the ally (DecisionContext.KeepTo). It stands while near it (IsNearEnough), or while
        /// no way leads there.
        /// </summary>
        private bool TryFollowAlly(Entity character, Entity ally, in NavGridView map, NativeArray<Entity> enemies, ref SkillBlob basicAttack, ref DecisionContext context)
        {
            // Only a walk of the last tick may be over: KeepTo starts none this near, and a first tick would look stuck.
            if (context.MoveIntents.IsComponentEnabled(character) && IsNearEnough(character, ally, map, enemies, ref basicAttack, ref context))
            {
                context.MoveIntents.SetComponentEnabled(character, false);
            }

            var reachable = context.CanWalkTo(character, ally, map) ? ally : Entity.Null;
            if (!context.KeepTo(character, reachable, context.Rules.FollowDistance, context.Rules.FollowStopDistance))
            {
                return false;
            }

            // It leaves whom it attacked from the spot, and the group with it.
            context.Stands.Forget(character);
            context.SetAutoTarget(character, Entity.Null);
            return true;
        }

        /// <summary>
        /// Near the ally, a walk to it is over before the character is as near as it may get: it can hit an enemy from here, or
        /// bodies hold it off. Without this it would shove for good, and never hit back. A failed search ends the walk by itself.
        /// </summary>
        private bool IsNearEnough(Entity character, Entity ally, in NavGridView map, NativeArray<Entity> enemies, ref SkillBlob basicAttack, ref DecisionContext context)
        {
            if (context.Body(character).EdgeDistanceTo(context.Body(ally)) > context.Rules.FollowDistance)
            {
                return false;
            }

            return (!context.Paths[character].IsHeld && IsStandingStill(character, ref context))
                || (context.AutoAttacks[character].IsOn
                    && _targets.FindCoveredTarget(character, context.ManualOrders[character].AutoTarget, map, enemies, context.ReachOf(character, ref basicAttack, 1), ref context) != Entity.Null);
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
            return !context.Paths[character].IsHeld
                && (distance <= context.ReachDistance || (distance <= body.Radius && IsStandingStill(character, ref context)));
        }

        /// <summary>The body hardly moved in the last step.</summary>
        private bool IsStandingStill(Entity character, ref DecisionContext context)
        {
            return math.length(context.Velocities[character].Linear) < context.ReachDistance;
        }

        /// <summary>
        /// A living member of the character's group here, and in the last tick too: a Rejoin may raise one before anybody sees it
        /// dead.
        /// </summary>
        private bool IsAllyHere(Entity character, Entity ally, ref DecisionContext context)
        {
            return new LivingUnits(context.Teams, context.Dead, context.Entities).IsStillAliveInLocationOf(ally, character, context.Tick - 1, context.Fallen)
                && IsInGroupOf(character, ally, ref context);
        }

        private bool IsLivingEnemyHere(Entity character, Entity target, ref DecisionContext context)
        {
            // A recalled or destroyed target is no living unit any more.
            return new LivingUnits(context.Teams, context.Dead, context.Entities).IsAliveIn(target, context.LocationIndex)
                && context.Teams[target].Value != context.Teams[character].Value;
        }
    }
}
