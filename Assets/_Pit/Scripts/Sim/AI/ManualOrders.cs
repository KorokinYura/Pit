using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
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
                    // No order: never move, but hit an enemy that is already in reach.
                    context.MoveIntents.SetComponentEnabled(character, false);
                    var cooldowns = new SkillCooldownEditor(context.Cooldowns[character]);
                    if (cooldowns.IsReady(basicAttack.Id, context.Tick)
                        && context.Sensor.TryFindNearest(context.Body(character), basicAttack.Range, CollisionLayers.Enemy, character, out var enemy))
                    {
                        context.Act(character, basicAttack.Id, enemy);
                    }

                    return;
            }
        }

        /// <summary>
        /// The skill-bar slot used by hand that waits in the order: once the character is not swinging, its skill (an item's
        /// use skill) is used on the target HandUseTarget picks, an item on the character itself; true when it is used in
        /// this tick. With none of the item left, the skill not ready, or no target by then, it is refused with the reason.
        /// Either way it waits no more; the order beside it stays.
        /// </summary>
        private bool TryHandUse(Entity character, in ManualOrder order, Entity attackTarget, ref DecisionContext context)
        {
            if (!order.HasUse || context.Swings.IsComponentEnabled(character))
            {
                return false;
            }

            bool usesItem = !order.UseItemId.IsNone;
            int skillIndex = context.Content.Value.FindSkill(context.Content.Value.UsedSkill(order.UseSkillId, order.UseItemId));
            if (skillIndex < 0)
            {
                // Removed from content since the slot was filled.
                context.RefuseUse(character, "This slot can't be used.");
                return false;
            }

            ref var skill = ref context.Content.Value.Skills[skillIndex];
            if (usesItem && !context.HasItem(character, order.UseItemId))
            {
                context.RefuseUse(character, "None left.");
                return false;
            }

            if (!new SkillCooldownEditor(context.Cooldowns[character]).IsReady(skill.Id, context.Tick))
            {
                context.RefuseUse(character, "Not ready yet.");
                return false;
            }

            var target = usesItem ? character : context.HandTargets.Pick(character, context.LocationIndex, attackTarget, ref skill);
            if (target == Entity.Null)
            {
                context.RefuseUse(character, "No target in range.");
                return false;
            }

            if (order.Kind == ManualOrderKind.None)
            {
                // No order: never move, whatever walk was left from autobattle.
                context.MoveIntents.SetComponentEnabled(character, false);
            }

            context.ClearUse(character);
            context.Act(character, skill.Id, target, order.UseItemId);
            return true;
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
