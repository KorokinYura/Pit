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
    /// The enemies a character may go for by itself, and the one picked among them (TargetPick): on autobattle by its group's
    /// target mode, within its own SearchRadius (edge distance from its body); under manual control the nearest
    /// (FindNearestTarget). In defend and focus a member also stays near its leader (DecisionRules.RegroupDistance, see
    /// CollectCandidates). One that its own shots in flight are sure to kill is none of them (SureKills). An enemy its
    /// path to failed is dropped for a while (DropUnreachable). With nobody to pick it goes on
    /// after the one it remembers (TryFindRemembered). The attack reach it asks for is the one the character fights at: its looped
    /// attack skills' while its auto-attack is off and it has any, else its basic attack's.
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
            var reach = SortCandidates(character, map, enemies, context.SearchRadii[character].Value, attackReach, leader, ref context);
            return context.Picks.Pick(mode, group, leader != Entity.Null, context.Candidates, reach, ref context.Leaders);
        }

        /// <summary>
        /// The same without a group's mode, a leader to keep to or the character's own search distance: of the candidates within
        /// <paramref name="radius"/>, or covered from here, <paramref name="held"/> or the nearest (TargetPick.PickNearest).
        /// </summary>
        public Entity FindNearestTarget(Entity character, Entity held, float radius, in NavGridView map, NativeArray<Entity> enemies, in SkillReach attackReach, ref DecisionContext context)
        {
            var reach = SortCandidates(character, map, enemies, radius, attackReach, Entity.Null, ref context);
            return context.Picks.PickNearest(held, context.Candidates, reach);
        }

        /// <summary>
        /// The same, but only among those the attack reach covers from where the character stands, so it walks to nobody.
        /// </summary>
        public Entity FindCoveredTarget(Entity character, Entity held, in NavGridView map, NativeArray<Entity> enemies, in SkillReach attackReach, ref DecisionContext context)
        {
            // With everybody beyond the radius there are only candidates to attack from here (TargetCandidate.OnlyFromHere).
            return FindNearestTarget(character, held, float.NegativeInfinity, map, enemies, attackReach, ref context);
        }

        /// <summary>
        /// The enemy the character goes round something after (ChaseMemory), asked only when the search above found nobody. The
        /// search distance doesn't limit it, but a member's leash to its <paramref name="leader"/> does, a dropped one doesn't
        /// count, nor one its own shots are sure to kill, and it must be reachable, as any other (TargetReach, asked last: it may
        /// cast a ray).
        /// </summary>
        public bool TryFindRemembered(Entity character, Entity leader, in NavGridView map, in SkillReach attackReach, ref DecisionContext context, out Entity target)
        {
            var body = context.Body(character);
            if (!context.Memory.TryRecall(character, body, out target))
            {
                return false;
            }

            if (!LeashOf(character, leader, ref context).IsBeyond(context.Body(target))
                && !context.IsDropped(context.DroppedTargets[character].Entries, target)
                && !context.SureKills.Of(character).Contains(target))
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
        /// Drops the one no way was found to, fills the candidates, nearest first, and gives what tells which of them can be
        /// reached.
        /// </summary>
        private TargetReach SortCandidates(Entity character, in NavGridView map, NativeArray<Entity> enemies, float searchRadius, in SkillReach attackReach, Entity leader, ref DecisionContext context)
        {
            var body = context.Body(character);
            DropUnreachable(character, body, enemies, attackReach, ref context);
            CollectCandidates(character, body, enemies, searchRadius, attackReach, leader, ref context);
            context.Candidates.Sort();
            return new TargetReach(map, body, attackReach, context.Line, context.Transforms, context.Radii);
        }

        /// <summary>
        /// The candidates, unsorted: the living enemies of the location within the search radius (edge
        /// distance from its body), minus those its own shots are sure to kill (SureKills), minus, with a
        /// <paramref name="leader"/> to keep to, those farther than the search
        /// radius + RegroupDistance from the leader's body, and minus its DroppedTarget until its RetryTick; one of those
        /// within the attack reach's range is still a candidate, but only to attack from here (TargetCandidate.OnlyFromHere). Reach,
        /// the line included, is left to the pick (TargetReach), which checks it only as far as it walks the sorted
        /// list, so no ray is cast here. Also keeps, over every living enemy of the location, the skipped ones included, the nearest
        /// distance and, for a character that may walk to a body or to loot, whether one within LootSafeRadius is a threat (IsThreatNear).
        /// </summary>
        private void CollectCandidates(Entity character, in UnitBody body, NativeArray<Entity> enemies, float searchRadius, in SkillReach attackReach, Entity leader, ref DecisionContext context)
        {
            context.Candidates.Clear();
            var dropped = context.DroppedTargets[character].Entries;
            context.NearestEnemyDistance = float.MaxValue;
            context.IsThreatNear = false;
            bool mindsThreats = (context.HasBodies || context.HasGroundItems) && !context.IsUnderOrders(character);
            var leash = LeashOf(character, leader, ref context);
            var sureKills = context.SureKills.Of(character);
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemyBody = context.Body(enemies[i]);
                float distance = body.EdgeDistanceTo(enemyBody);
                context.NearestEnemyDistance = math.min(context.NearestEnemyDistance, distance);
                // The first one found is enough, so in a fight hardly anybody's temper is looked up.
                if (mindsThreats && !context.IsThreatNear && distance <= context.LootSafeRadius)
                {
                    context.IsThreatNear = !context.Temper.IsCalmPassive(enemies[i]);
                }

                bool isOnlyFromHere = distance > searchRadius || leash.IsBeyond(enemyBody) || context.IsDropped(dropped, enemies[i]);
                if ((isOnlyFromHere && !attackReach.IsInRange(body, enemyBody)) || sureKills.Contains(enemies[i]))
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
        /// failure counts once), the living enemy of the location the attack reach does not cover (out of range, or its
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
                // Asked last, so a line costs its ray only for an enemy that would be dropped.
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
