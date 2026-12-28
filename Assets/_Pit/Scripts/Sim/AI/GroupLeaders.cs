using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The leader of every group in one location for this tick, as <see cref="LeaderChoice"/> picks it: filled at the
    /// start of each location's decisions (a member that fell earlier in the tick is no unit any more, so the next one
    /// leads from the same tick) and by RejoinArrivalSystem; keeps no state between ticks. While the location decides it also
    /// holds what its groups' members share: the leader's target (leaders decide first) and the enemies the group's
    /// members picked so far or are sure to kill with their shots in flight (spread).
    /// </summary>
    public struct GroupLeaders
    {
        private NativeHashMap<Entity, GroupTurn> _turns;
        /// <summary>Group → its members' claims this tick; looked up by key, never iterated for order.</summary>
        private NativeParallelMultiHashMap<Entity, SpreadClaim> _claims;

        public GroupLeaders(int capacity, Allocator allocator)
        {
            _turns = new NativeHashMap<Entity, GroupTurn>(capacity, allocator);
            _claims = new NativeParallelMultiHashMap<Entity, SpreadClaim>(capacity * 4, allocator);
        }

        /// <summary>Takes this location's groups (those whose Group.Location is <paramref name="location"/>), dropping the last location's.</summary>
        public void Fill(Entity location, int locationIndex, NativeArray<Entity> groups, ComponentLookup<Group> groupData, BufferLookup<GroupMemberEntry> entries, in LivingUnits living, ComponentLookup<Rejoining> rejoining)
        {
            _turns.Clear();
            _claims.Clear();
            for (int g = 0; g < groups.Length; g++)
            {
                var group = groups[g];
                if (groupData[group].Location != location)
                {
                    continue;
                }

                var choice = new LeaderChoice();
                var members = entries[group];
                for (int i = 0; i < members.Length && !choice.IsSettled; i++)
                {
                    var character = members[i].Character;
                    bool isAliveThere = living.IsAliveIn(character, locationIndex);
                    choice.Take(character, isAliveThere, isAliveThere && rejoining.IsComponentEnabled(character));
                }

                if (choice.Leader != Entity.Null)
                {
                    _turns[group] = new GroupTurn { Leader = choice.Leader };
                }
            }
        }

        /// <summary>The group's leader in this location; Entity.Null when no member is alive here.</summary>
        public Entity LeaderOf(Entity group)
        {
            return _turns.TryGetValue(group, out var turn) ? turn.Leader : Entity.Null;
        }

        public bool IsLeader(Entity character, Entity group)
        {
            return character != Entity.Null && LeaderOf(group) == character;
        }

        /// <summary>The target the group's leader picked or was ordered to attack this tick; Entity.Null before it decided or without one.</summary>
        public Entity LeaderTargetOf(Entity group)
        {
            return _turns.TryGetValue(group, out var turn) ? turn.LeaderTarget : Entity.Null;
        }

        /// <summary>Keeps the leader's target for its group's members; a group without a leader here keeps nothing.</summary>
        public void SetLeaderTarget(Entity group, Entity target)
        {
            if (_turns.TryGetValue(group, out var turn))
            {
                turn.LeaderTarget = target;
                _turns[group] = turn;
            }
        }

        /// <summary>Marks the enemy as one a member of the group attacks this tick, or whose shots will kill it.</summary>
        public void Claim(Entity group, Entity enemy, SpreadClaimKind kind)
        {
            _claims.Add(group, new SpreadClaim { Enemy = enemy, Kind = kind });
        }

        /// <summary>The strongest claim of the group's members on the enemy.</summary>
        public SpreadClaimKind ClaimOn(Entity group, Entity enemy)
        {
            var strongest = SpreadClaimKind.None;
            if (!_claims.TryGetFirstValue(group, out var claim, out var iterator))
            {
                return strongest;
            }

            do
            {
                if (claim.Enemy == enemy && claim.Kind > strongest)
                {
                    strongest = claim.Kind;
                }
            }
            while (_claims.TryGetNextValue(out claim, ref iterator));

            return strongest;
        }

        public void Dispose()
        {
            _turns.Dispose();
            _claims.Dispose();
        }
    }

    /// <summary>What keeps an enemy from the other members of a spread group; the greater, the later it is picked.</summary>
    public enum SpreadClaimKind : byte
    {
        None = 0,
        /// <summary>A member attacks it.</summary>
        Attacked = 10,
        /// <summary>A member's shots in flight are sure to kill it (SureKills).</summary>
        SureKill = 20,
    }

    public struct SpreadClaim
    {
        public Entity Enemy;
        public SpreadClaimKind Kind;
    }

    /// <summary>What a group's members share while they decide in one tick.</summary>
    public struct GroupTurn
    {
        public Entity Leader;
        /// <summary>The leader's target this tick (focus); Entity.Null until the leader decided, and without one.</summary>
        public Entity LeaderTarget;
    }
}
