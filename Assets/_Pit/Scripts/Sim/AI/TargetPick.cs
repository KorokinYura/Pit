using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Picks the enemy a character on autobattle attacks, by its group's target mode, from its candidates (sorted by edge
    /// distance, ties by PersistentId) that it can reach (TargetReach). Entity.Null when none can be reached.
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
        public Entity Pick(GroupTargetMode mode, Entity group, bool keepsToLeader, NativeList<SensedUnit> candidates, in TargetReach reach, ref GroupLeaders leaders)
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

        private Entity Defend(Entity group, NativeList<SensedUnit> candidates, in TargetReach reach)
        {
            var nearest = Entity.Null;
            for (int i = 0; i < candidates.Length; i++)
            {
                // Once the nearest is known, only an attacker can still win, so reach is checked for nothing else.
                bool isAttacker = IsAttackingGroup(candidates[i].Unit, group);
                if ((!isAttacker && nearest != Entity.Null) || !reach.CanReach(candidates[i]))
                {
                    continue;
                }

                if (isAttacker)
                {
                    return candidates[i].Unit;
                }

                nearest = candidates[i].Unit;
            }

            return nearest;
        }

        private Entity Spread(Entity group, NativeList<SensedUnit> candidates, in TargetReach reach, ref GroupLeaders leaders)
        {
            var nearest = Entity.Null;
            for (int i = 0; i < candidates.Length; i++)
            {
                var enemy = candidates[i].Unit;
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

        private bool IsReachableCandidate(NativeList<SensedUnit> candidates, Entity enemy, in TargetReach reach)
        {
            if (enemy == Entity.Null)
            {
                return false;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i].Unit == enemy)
                {
                    return reach.CanReach(candidates[i]);
                }
            }

            return false;
        }
    }

    /// <summary>Whether a character can reach a candidate: within its basic attack range, or its cell can be walked to.</summary>
    public struct TargetReach
    {
        private NavGridView _map;
        private int2 _startCell;
        private float _basicAttackRange;
        [ReadOnly] private ComponentLookup<LocalTransform> _transforms;

        public TargetReach(in NavGridView map, float2 position, float basicAttackRange, ComponentLookup<LocalTransform> transforms)
        {
            _map = map;
            _startCell = map.ToCell(position);
            _basicAttackRange = basicAttackRange;
            _transforms = transforms;
        }

        public bool CanReach(in SensedUnit candidate)
        {
            return candidate.Distance <= _basicAttackRange || _map.AreConnected(_startCell, _map.ToCell(_transforms[candidate.Unit].Position.xy));
        }
    }
}
