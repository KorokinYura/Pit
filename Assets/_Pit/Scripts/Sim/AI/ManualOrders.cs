using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// A manually controlled character of the observed group follows its ManualOrder, after a skill-bar slot used by hand
    /// that waits in it (TryHandUse). Orders ignore the character's SearchRadius.
    /// An attack order on an enemy that cannot be reached keeps trying until the target dies or leaves; a move order
    /// ends on arrival or when no path leads to the point.
    /// </summary>
    internal struct ManualOrders
    {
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

        public void FollowManualOrder(Entity character, ref SkillBlob basicAttack, ref DecisionContext context)
        {
            var order = context.ManualOrders[character];
            bool isAttacking = order.Kind == ManualOrderKind.Attack && IsLivingEnemyHere(character, order.Target, ref context);
            var group = context.GroupMembers[character].Group;
            if (isAttacking && context.Leaders.IsLeader(character, group))
            {
                // A watched manual leader's attack order is its group's focus target, also in a tick it uses a slot.
                context.Leaders.SetLeaderTarget(group, order.Target);
            }

            if (TryHandUse(character, order, isAttacking ? order.Target : Entity.Null, ref context))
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
                        var enemy = context.HandTargets.NearestEnemy(character, context.ReachOf(character, ref basicAttack), out bool isCovered);
                        if (isCovered)
                        {
                            context.Act(character, basicAttack.Id, enemy);
                        }
                    }

                    return;
            }
        }

        /// <summary>
        /// The skill-bar slot used by hand that waits in the order: once the character is not swinging, its skill (an item's
        /// use skill) is used at the place the player pointed at (an aimed skill: SkillBlob.IsAimed; cut to its reach from where
        /// the character stands now, with nobody needed there), on the living enemy or ally the player named (SkillBlob.TakesNamedUnit)
        /// or, with none named, on the target HandUseTarget picks, the character itself for every item but one that raises a dead
        /// member; RaiseTargets.PickByHand says whom that one and such a skill raise. Whoever the player clicked is binding: nobody
        /// else is taken instead. A unit only preferred (SkillAim.IsPreferred) that is lost by now counts as nobody named. True when
        /// it is used in this tick. With its skill gone, not usable by then (HandUseRefusal), no target, or refused by
        /// SkillHits.CollectStartTargets (IsStartRefused), as the swing start asks it in the same tick, it is refused with the
        /// reason. Either way it waits no more; the order beside it stays.
        /// </summary>
        private bool TryHandUse(Entity character, in ManualOrder order, Entity attackTarget, ref DecisionContext context)
        {
            if (!order.HasUse || context.Swings.IsComponentEnabled(character))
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
            var aim = default(SkillAim);
            var target = Entity.Null;
            int level = context.Levels.LevelOfUse(character, ref skill, order.UseItemId, ref context.Content.Value);
            bool isNamed = order.UseAim.Kind == AimKind.Unit && skill.TakesNamedUnit
                && !(order.UseAim.IsPreferred && IsLost(CheckNamed(character, order.UseAim.Unit, ref skill, level, ref context)));
            if (order.UseAim.IsPlace && skill.IsAimed)
            {
                aim.Kind = AimKind.Place;
                aim.Place = order.UseAim.Clamped(context.Body(character).Position, context.ReachOf(character, ref skill).Range);
            }
            else if (skill.Target == SkillTarget.FallenAlly)
            {
                target = default(RaiseTargets).PickByHand(character, order.UseAim, ref skill, ref context);
            }
            else if (isNamed)
            {
                // Whoever that is by now: what is wrong with it is said below.
                target = order.UseAim.Unit;
            }
            else
            {
                target = context.HandTargets.Pick(character, context.LocationIndex, attackTarget, ref skill);
            }

            if (target == Entity.Null && !aim.IsPlace && !isNamed)
            {
                if (skill.Target == SkillTarget.FallenAlly)
                {
                    RefuseRaise(character, order.UseAim, ref context);
                }
                else
                {
                    context.RefuseUse(character, "No target in range.");
                }

                return false;
            }

            var start = isNamed ? CheckNamed(character, target, ref skill, level, ref context) : CheckStart(character, target, aim, ref skill, level, ref context);
            if (IsStartRefused(start, isNamed, ref skill, out reason))
            {
                context.RefuseUse(character, reason);
                return false;
            }

            if (order.Kind == ManualOrderKind.None)
            {
                // No order: never move, whatever walk was left from autobattle.
                context.MoveIntents.SetComponentEnabled(character, false);
            }

            context.ClearUse(character);
            context.Act(character, skill.Id, target, order.UseItemId, aim);
            return true;
        }

        /// <summary>What the swing start would say to this use, in the same tick.</summary>
        private SkillUseResult CheckStart(Entity character, Entity target, in SkillAim aim, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return context.Hits.CollectStartTargets(character, target, aim, ref skill, level, context.Content, context.Combat, context.Line, context.Sensor, ref context.HitTargets);
        }

        /// <summary>The same for a unit the player named: the swing start asks only for its side, but by hand a heal stays in the group, as the usual pick does.</summary>
        private SkillUseResult CheckNamed(Entity character, Entity unit, ref SkillBlob skill, int level, ref DecisionContext context)
        {
            return skill.TakesNamedAlly && !IsInGroupOf(character, unit, ref context)
                ? SkillUseResult.InvalidTarget
                : CheckStart(character, unit, default, ref skill, level, ref context);
        }

        /// <summary>
        /// The skill can't reach whom the player named any more: dead, gone, too far or behind a wall. One that only wouldn't take
        /// a buff, holding a stronger one, is not lost, so nobody else gets the buff unasked.
        /// </summary>
        private bool IsLost(SkillUseResult start)
        {
            return start == SkillUseResult.InvalidTarget || start == SkillUseResult.OutOfRange || start == SkillUseResult.NoClearLine;
        }

        /// <summary>
        /// Refuses a use that raises nobody: the member the player named lies too far or can't be raised any more, or with none named
        /// nobody lies in range.
        /// </summary>
        private void RefuseRaise(Entity character, in SkillAim aim, ref DecisionContext context)
        {
            if (aim.Kind != AimKind.Unit)
            {
                context.RefuseUse(character, HandUseRefusal.NobodyToRaise);
            }
            else if (context.FallenReach.TryFindPlace(aim.Unit, context.LocationIndex, out _))
            {
                context.RefuseUse(character, HandUseRefusal.TooFarToRaise);
            }
            else
            {
                context.RefuseUse(character, HandUseRefusal.NoLongerRaisable);
            }
        }

        /// <summary>
        /// The words for what SkillHits.CollectStartTargets refuses: a blocked line, an exclusive buff, and whom the player named
        /// (<paramref name="isNamed"/>) out of range or no enemy or ally here. Any other refusal is left to the swing start.
        /// </summary>
        private bool IsStartRefused(SkillUseResult start, bool isNamed, ref SkillBlob skill, out FixedString128Bytes reason)
        {
            switch (start)
            {
                case SkillUseResult.NoClearLine:
                    reason = ShotLine.NotClear;
                    return true;

                case SkillUseResult.StrongerEffectActive:
                    reason = HandUseRefusal.StrongerEffect;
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

        private bool IsInGroupOf(Entity character, Entity other, ref DecisionContext context)
        {
            return context.GroupMembers.TryGetComponent(other, out var member) && member.Group == context.GroupMembers[character].Group;
        }

        /// <summary>Walks to the ordered point; the order ends on arrival, when stuck covering it, or when no path leads there.</summary>
        private void FollowMoveOrder(Entity character, float2 position, ref DecisionContext context)
        {
            // A body stuck while covering the point also counts: the exact spot may be too close to a wall to stand on.
            var path = context.Paths[character];
            var body = context.Body(character);
            float distance = math.distance(body.Position, position);
            bool isStuck = math.length(context.Velocities[character].Linear) < context.ReachDistance;
            bool arrived = distance <= context.ReachDistance || (distance <= body.Radius && isStuck);
            bool unreachable = path.PathFailed && math.distance(path.PlannedTarget, position) <= context.ReachDistance;
            if (arrived || unreachable)
            {
                context.EndOrder(character);
                context.MoveIntents.SetComponentEnabled(character, false);
                return;
            }

            context.Move(character, position, 0f);
        }

        private bool IsLivingEnemyHere(Entity character, Entity target, ref DecisionContext context)
        {
            // A recalled or destroyed target is no living unit any more.
            return new LivingUnits(context.Teams, context.Dead, context.Entities).IsAliveIn(target, context.LocationIndex)
                && context.Teams[target].Value != context.Teams[character].Value;
        }
    }
}
