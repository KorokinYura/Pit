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
        /// claimed this tick (or a manual member of it is ordered to attack), else the nearest claimed one that no member's shots
        /// in flight are sure to kill, else the nearest; whether the pick is claimed too
        /// is the caller's to say (GroupLeaders.Claim).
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

        /// <summary>
        /// Whom the attack covers from here comes first, so nobody is passed unhurt: the held one, else the nearest. With nobody
        /// covered the held one while it can be walked to, else the nearest that can.
        /// </summary>
        public Entity PickNearest(Entity held, NativeList<TargetCandidate> candidates, in TargetReach reach)
        {
            int heldIndex = IndexOf(candidates, held);
            if (heldIndex >= 0 && reach.CoversFromHere(candidates[heldIndex]))
            {
                return held;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (i != heldIndex && reach.CoversFromHere(candidates[i]))
                {
                    return candidates[i].Enemy.Unit;
                }
            }

            if (heldIndex >= 0 && reach.CanWalkTo(candidates[heldIndex]))
            {
                return held;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (reach.CanWalkTo(candidates[i]))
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
            var picked = Entity.Null;
            var pickedClaim = SpreadClaimKind.None;
            for (int i = 0; i < candidates.Length; i++)
            {
                var enemy = candidates[i].Enemy.Unit;
                var claim = leaders.ClaimOn(group, enemy);
                // Once one is known, only a weaker claim can still win, so reach is checked for nothing else.
                if ((picked != Entity.Null && claim >= pickedClaim) || !reach.CanReach(candidates[i]))
                {
                    continue;
                }

                if (claim == SpreadClaimKind.None)
                {
                    return enemy;
                }

                (picked, pickedClaim) = (enemy, claim);
            }

            // Every reachable candidate is taken already.
            return picked;
        }

        /// <summary>Whether the enemy's target is a member of the group.</summary>
        public bool IsAttackingGroup(Entity enemy, Entity group)
        {
            var target = _enemyTargets[enemy].Value;
            return target != Entity.Null && _groupMembers.HasComponent(target) && _groupMembers[target].Group == group;
        }

        private bool IsReachableCandidate(NativeList<TargetCandidate> candidates, Entity enemy, in TargetReach reach)
        {
            int index = IndexOf(candidates, enemy);
            return index >= 0 && reach.CanReach(candidates[index]);
        }

        /// <summary>-1 for none, as for Entity.Null.</summary>
        private int IndexOf(NativeList<TargetCandidate> candidates, Entity enemy)
        {
            for (int i = 0; i < candidates.Length && enemy != Entity.Null; i++)
            {
                if (candidates[i].Enemy.Unit == enemy)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>
    /// Whether a character can reach a candidate: its cell can be walked to, or the attack reach covers it from where the
    /// character stands. CanReach asks the cells first: a line costs a ray. PickNearest needs to know whom the attack covers,
    /// so it asks for the lines first. Either asks only as far as it needs.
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
            return CanWalkTo(candidate) || CoversFromHere(candidate);
        }

        public bool CanWalkTo(in TargetCandidate candidate)
        {
            return !candidate.OnlyFromHere && _map.AreConnected(_startCell, _map.ToCell(BodyOf(candidate).Position));
        }

        /// <summary>In range this costs a ray when the reach needs a line.</summary>
        public bool CoversFromHere(in TargetCandidate candidate)
        {
            return _attackReach.Covers(_body, BodyOf(candidate), _line);
        }

        private UnitBody BodyOf(in TargetCandidate candidate)
        {
            return new UnitBody(_transforms[candidate.Enemy.Unit].Position.xy, _radii[candidate.Enemy.Unit].Value);
        }
    }
}
