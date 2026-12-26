using Pit.Sim.Combat;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Picks the enemy a character attacks by itself, by its group's target mode (Pick) or without one (PickNearest), from its
    /// candidates (sorted by edge distance, ties by PersistentId) that it can reach (TargetReach). Entity.Null when none can be reached.
    /// </summary>
    public struct TargetPick
    {
        /// <summary>This tick's enemy targets: enemies decide before characters.</summary>
        [ReadOnly] private ComponentLookup<EnemyTarget> _enemyTargets;
        [ReadOnly] private ComponentLookup<GroupMember> _groupMembers;

        public TargetPick(ComponentLookup<EnemyTarget> enemyTargets, ComponentLookup<GroupMember> groupMembers)
        {
            _enemyTargets = enemyTargets;
            _groupMembers = groupMembers;
        }

        /// <summary>
        /// Defend: the nearest enemy attacking a member of the group (its EnemyTarget is that member), else the nearest.
        /// Focus: the leader's target while it is a reachable candidate and the character keeps to that leader
        /// (<paramref name="keepsToLeader"/>), else as defend. Spread: the nearest enemy no earlier member of the group
        /// picked this tick (or a manual member of it is ordered to attack), else the nearest; the pick is claimed for the
        /// group.
        /// </summary>
        public Entity Pick(GroupTargetMode mode, Entity group, bool keepsToLeader, NativeList<TargetCandidate> candidates, in TargetReach reach, ref GroupLeaders leaders)
        {
            switch (mode)
            {
                case GroupTargetMode.Focus:
                    var leaderTarget = keepsToLeader ? leaders.LeaderTargetOf(group) : Entity.Null;
                    return IsReachableCandidate(candidates, leaderTarget, reach) ? leaderTarget : Defend(group, candidates, reach);

                case GroupTargetMode.Spread:
                    return Spread(group, candidates, reach, ref leaders);

                default:
                    return Defend(group, candidates, reach);
            }
        }

        /// <summary>The held one while it is a reachable candidate, else the nearest.</summary>
        public Entity PickNearest(Entity held, NativeList<TargetCandidate> candidates, in TargetReach reach)
        {
            if (IsReachableCandidate(candidates, held, reach))
            {
                return held;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (reach.CanReach(candidates[i]))
                {
                    return candidates[i].Enemy.Unit;
                }
            }

            return Entity.Null;
        }

        private Entity Defend(Entity group, NativeList<TargetCandidate> candidates, in TargetReach reach)
        {
            var nearest = Entity.Null;
            for (int i = 0; i < candidates.Length; i++)
            {
                // Once the nearest is known, only an attacker can still win, so reach is checked for nothing else.
                bool isAttacker = IsAttackingGroup(candidates[i].Enemy.Unit, group);
                if ((!isAttacker && nearest != Entity.Null) || !reach.CanReach(candidates[i]))
                {
                    continue;
                }

                if (isAttacker)
                {
                    return candidates[i].Enemy.Unit;
                }

                nearest = candidates[i].Enemy.Unit;
            }

            return nearest;
        }

        private Entity Spread(Entity group, NativeList<TargetCandidate> candidates, in TargetReach reach, ref GroupLeaders leaders)
        {
            var nearest = Entity.Null;
            for (int i = 0; i < candidates.Length; i++)
            {
                var enemy = candidates[i].Enemy.Unit;
                bool isClaimed = leaders.IsClaimed(group, enemy);
                if ((isClaimed && nearest != Entity.Null) || !reach.CanReach(candidates[i]))
                {
                    continue;
                }

                if (!isClaimed)
                {
                    leaders.Claim(group, enemy);
                    return enemy;
                }

                nearest = enemy;
            }

            // Every reachable candidate is taken already: the nearest one.
            return nearest;
        }

        private bool IsAttackingGroup(Entity enemy, Entity group)
        {
            var target = _enemyTargets[enemy].Value;
            return target != Entity.Null && _groupMembers.HasComponent(target) && _groupMembers[target].Group == group;
        }

        private bool IsReachableCandidate(NativeList<TargetCandidate> candidates, Entity enemy, in TargetReach reach)
        {
            if (enemy == Entity.Null)
            {
                return false;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i].Enemy.Unit == enemy)
                {
                    return reach.CanReach(candidates[i]);
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Whether a character can reach a candidate: its cell can be walked to, or the attack reach covers it from where the
    /// character stands. The cells come first: a shot's line costs a ray, and the pick asks this only as far as it needs.
    /// </summary>
    public readonly struct TargetReach
    {
        private readonly NavGridView _map;
        private readonly int2 _startCell;
        private readonly UnitBody _body;
        private readonly SkillReach _attackReach;
        private readonly ShotLine _line;
        [ReadOnly] private readonly ComponentLookup<LocalTransform> _transforms;
        [ReadOnly] private readonly ComponentLookup<BodyRadius> _radii;

        public TargetReach(in NavGridView map, in UnitBody body, in SkillReach attackReach, in ShotLine line, ComponentLookup<LocalTransform> transforms, ComponentLookup<BodyRadius> radii)
        {
            _map = map;
            _startCell = map.ToCell(body.Position);
            _body = body;
            _attackReach = attackReach;
            _line = line;
            _transforms = transforms;
            _radii = radii;
        }

        public bool CanReach(in TargetCandidate candidate)
        {
            var enemy = new UnitBody(_transforms[candidate.Enemy.Unit].Position.xy, _radii[candidate.Enemy.Unit].Value);
            return (!candidate.OnlyFromHere && _map.AreConnected(_startCell, _map.ToCell(enemy.Position)))
                || _attackReach.Covers(_body, enemy, _line);
        }
    }
}
