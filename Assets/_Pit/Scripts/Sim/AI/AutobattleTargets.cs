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
    /// dropped for a while (DropUnreachable). With nobody to pick it goes on after the one it remembers (TryFindRemembered).
    /// The attack reach it asks for is the one the character fights at: its basic attack's, or its looped attack skills' while it
    /// holds the basic attack back.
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
        /// The enemy the character goes round something after (ChaseMemory), asked only when FindReachableTarget found nobody. Its own
        /// search distance doesn't limit it, but a member's leash to its <paramref name="leader"/> does, a dropped one doesn't
        /// count, and it must be reachable, as any other (TargetReach, asked last: it may cast a ray).
        /// </summary>
        public bool TryFindRemembered(Entity character, Entity leader, in NavGridView map, in SkillReach attackReach, ref DecisionContext context, out Entity target)
        {
            var body = context.Body(character);
            if (!context.Memory.TryRecall(character, body, out target))
            {
                return false;
            }

            if (!LeashOf(character, leader, ref context).IsBeyond(context.Body(target))
                && !context.IsDropped(context.DroppedTargets[character].Entries, target))
            {
                var reach = new TargetReach(map, body, attackReach, context.Line, context.Transforms, context.Radii);
                if (reach.CanReach(new TargetCandidate { Enemy = new SensedUnit { Unit = target } }))
                {
                    return true;
                }
            }

            target = Entity.Null;
            return false;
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
            var dropped = context.DroppedTargets[character].Entries;
            context.NearestEnemyDistance = float.MaxValue;
            var leash = LeashOf(character, leader, ref context);
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyBody = context.Body(enemies[i]);
                float distance = body.EdgeDistanceTo(enemyBody);
                context.NearestEnemyDistance = math.min(context.NearestEnemyDistance, distance);
                bool isOnlyFromHere = distance > searchRadius || leash.IsBeyond(enemyBody) || context.IsDropped(dropped, enemies[i]);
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

        private Leash LeashOf(Entity character, Entity leader, ref DecisionContext context)
        {
            return leader == Entity.Null
                ? default
                : new Leash(context.Body(leader), context.SearchRadii[character].Value + context.Rules.RegroupDistance);
        }

        /// <summary>
        /// Unreachable target: when the character's path search of the previous tick failed (PathState.SearchTick, so a
        /// failure counts once), the living enemy of the location the attack reach does not cover (out of range, or a shot's
        /// line blocked) nearest the point it searched for, within RetargetDistance of it (ties by PersistentId), joins the
        /// character's DroppedTarget until UnreachableRetryTicks have passed (DecisionContext.Drop). Runs before the
        /// candidates are collected, so the new drop and an entry it replaced count already in this decision, and no spread claim or focus
        /// target names a dropped enemy.
        /// </summary>
        private void DropUnreachable(Entity character, in UnitBody body, NativeArray<Entity> enemies, in SkillReach attackReach, ref DecisionContext context)
        {
            if (!context.HasWalkJustFailed(character, out var searchedFor))
            {
                return;
            }

            var nearest = Entity.Null;
            ulong nearestId = ulong.MaxValue;
            float nearestDistance = context.RetargetDistance;
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyBody = context.Body(enemies[i]);
                float distance = math.distance(enemyBody.Position, searchedFor);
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

            if (nearest != Entity.Null)
            {
                context.Drop(character, nearest);
            }
        }

        /// <summary>How far from its leader's body a member goes for an enemy (edge distance); the default holds nobody back.</summary>
        private readonly struct Leash
        {
            private readonly bool _hasLeader;
            private readonly UnitBody _leader;
            private readonly float _length;

            public Leash(in UnitBody leader, float length)
            {
                _hasLeader = true;
                _leader = leader;
                _length = length;
            }

            public bool IsBeyond(in UnitBody enemy)
            {
                return _hasLeader && _leader.EdgeDistanceTo(enemy) > _length;
            }
        }
    }
}
