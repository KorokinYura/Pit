using Pit.Sim.Combat;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The enemies a character on autobattle may go for, and the one its group's target mode picks among them (TargetPick).
    /// It looks only within the character's own SearchRadius (edge distance from its body); in defend and focus a member
    /// also stays near its leader (DecisionRules.RegroupDistance, see CollectCandidates). An enemy its path to failed is
    /// dropped for a while (DropUnreachable). The attack reach it asks for is the one the character fights at: its basic attack's,
    /// or its looped attack skills' while it holds the basic attack back.
    /// </summary>
    internal struct AutobattleTargets
    {
        /// <summary>
        /// The enemy the group's target mode picks (TargetPick) among the candidates, sorted by edge distance (ties by
        /// PersistentId), whose cell can be walked to or that the attack reach covers from where it stands (TargetReach);
        /// Entity.Null when there is none.
        /// </summary>
        public Entity FindReachableTarget(Entity character, Entity group, GroupTargetMode mode, Entity leader, in NavGridView map, NativeArray<Entity> enemies, in SkillReach attackReach, ref DecisionContext context)
        {
            var body = context.Body(character);
            DropUnreachable(character, body, enemies, attackReach, ref context);
            CollectCandidates(character, body, enemies, attackReach, leader, ref context);
            context.Candidates.Sort();
            var reach = new TargetReach(map, body, attackReach, context.Line, context.Transforms, context.Radii);
            return context.Picks.Pick(mode, group, leader != Entity.Null, context.Candidates, reach, ref context.Leaders);
        }

        /// <summary>
        /// The candidates, unsorted: the living enemies of the location within the character's search radius (edge
        /// distance from its body), minus, with a <paramref name="leader"/> to keep to, those farther than the search
        /// radius + RegroupDistance from the leader's body, and minus its DroppedTarget until its RetryTick; one of those
        /// within the attack reach's range is still a candidate, but only to attack from here (TargetCandidate.OnlyFromHere). Reach,
        /// a shot's line included, is left to the pick (TargetReach), which checks it only as far as it walks the sorted
        /// list, so no ray is cast here. Also keeps the nearest distance to any living enemy of the location, the skipped
        /// ones included, for LootSafeRadius.
        /// </summary>
        private void CollectCandidates(Entity character, in UnitBody body, NativeArray<Entity> enemies, in SkillReach attackReach, Entity leader, ref DecisionContext context)
        {
            context.Candidates.Clear();
            float searchRadius = context.SearchRadii[character].Value;
            var dropped = context.DroppedTargets[character].Enemies;
            context.NearestEnemyDistance = float.MaxValue;
            bool keepsToLeader = leader != Entity.Null;
            var leaderBody = keepsToLeader ? context.Body(leader) : default;
            float leash = searchRadius + context.Rules.RegroupDistance;
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyBody = context.Body(enemies[i]);
                float distance = body.EdgeDistanceTo(enemyBody);
                context.NearestEnemyDistance = math.min(context.NearestEnemyDistance, distance);
                bool isOnlyFromHere = distance > searchRadius || (keepsToLeader && leaderBody.EdgeDistanceTo(enemyBody) > leash) || IsDropped(dropped, enemies[i], context.Tick);
                if (isOnlyFromHere && !attackReach.IsInRange(body, enemyBody))
                {
                    continue;
                }

                context.Candidates.Add(new TargetCandidate
                {
                    Enemy = new SensedUnit { Distance = distance, Id = context.PersistentIds[enemies[i]].Value, Unit = enemies[i] },
                    OnlyFromHere = isOnlyFromHere,
                });
            }
        }

        /// <summary>Whether the enemy is among the dropped ones and its RetryTick has not come yet.</summary>
        private bool IsDropped(in FixedList64Bytes<DroppedEnemy> dropped, Entity enemy, uint tick)
        {
            for (int i = 0; i < dropped.Length; i++)
            {
                if (dropped[i].Enemy == enemy && tick < dropped[i].RetryTick)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Unreachable target: when the character's path search of the previous tick failed (PathState.SearchTick, so a
        /// failure counts once), the living enemy of the location the attack reach does not cover (out of range, or a shot's
        /// line blocked) nearest the point it searched for, within RetargetDistance of it (ties by PersistentId), joins the
        /// character's DroppedTarget until UnreachableRetryTicks have passed (Remember); a drop that pushes out an entry
        /// still waiting sets DroppedTarget.HoldTick to the failed search's RepathTick. Runs before the candidates are
        /// collected, so the new drop and an entry it replaced count already in this decision, and no spread claim or focus
        /// target names a dropped enemy.
        /// </summary>
        private void DropUnreachable(Entity character, in UnitBody body, NativeArray<Entity> enemies, in SkillReach attackReach, ref DecisionContext context)
        {
            var path = context.Paths[character];
            if (!path.PathFailed || path.SearchTick + 1 != context.Tick)
            {
                return;
            }

            var nearest = Entity.Null;
            ulong nearestId = ulong.MaxValue;
            float nearestDistance = context.RetargetDistance;
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyBody = context.Body(enemies[i]);
                float distance = math.distance(enemyBody.Position, path.PlannedTarget);
                ulong id = context.PersistentIds[enemies[i]].Value;
                bool isNearer = nearest == Entity.Null
                    ? distance <= nearestDistance
                    : distance < nearestDistance || (distance == nearestDistance && id < nearestId);
                // Asked last, so a shot casts its ray only for an enemy that would be dropped.
                if (isNearer && !attackReach.Covers(body, enemyBody, context.Line))
                {
                    nearest = enemies[i];
                    nearestId = id;
                    nearestDistance = distance;
                }
            }

            if (nearest == Entity.Null)
            {
                return;
            }

            var dropped = context.DroppedTargets[character];
            bool isWaitingPushedOut = Remember(ref dropped.Enemies, new DroppedEnemy
            {
                Enemy = nearest,
                RetryTick = context.Tick + (uint)context.Rules.UnreachableRetryTicks,
            }, context.Tick);
            if (isWaitingPushedOut)
            {
                dropped.HoldTick = path.RepathTick;
            }

            context.DroppedTargets[character] = dropped;
        }

        /// <summary>
        /// Adds the drop, or renews the enemy's entry if it has one; when all DroppedTarget.Capacity entries are taken, it
        /// replaces the one with the smallest RetryTick (the oldest drop, or one whose wait is over; ties: the first).
        /// True when the replaced entry was still waiting for its RetryTick.
        /// </summary>
        private bool Remember(ref FixedList64Bytes<DroppedEnemy> dropped, DroppedEnemy drop, uint tick)
        {
            int slot = -1;
            for (int i = 0; i < dropped.Length; i++)
            {
                if (dropped[i].Enemy == drop.Enemy)
                {
                    dropped[i] = drop;
                    return false;
                }

                if (slot < 0 || dropped[i].RetryTick < dropped[slot].RetryTick)
                {
                    slot = i;
                }
            }

            if (dropped.Length < DroppedTarget.Capacity)
            {
                dropped.Add(drop);
                return false;
            }

            bool isWaiting = tick < dropped[slot].RetryTick;
            dropped[slot] = drop;
            return isWaiting;
        }
    }
}
