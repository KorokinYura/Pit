using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The leader of every group in one location for this tick: its first member, in the group's order, that is alive
    /// there and not on its way back after a Rejoin (Rejoining), or, when every living member is on its way, the first
    /// living one. The one place this rule lives: filled at the start of each location's decisions (a member that fell
    /// earlier in the tick is no unit any more, so the next one leads from the same tick) and by RejoinArrivalSystem;
    /// keeps no state between ticks. While the location decides it also
    /// holds what its groups' members share: the leader's target (leaders decide first) and the enemies the group's
    /// members picked so far (spread).
    /// </summary>
    public struct GroupLeaders
    {
        private NativeHashMap<Entity, GroupTurn> _turns;
        /// <summary>Group → the enemies its members picked this tick; looked up by key, never iterated for order.</summary>
        private NativeParallelMultiHashMap<Entity, Entity> _claims;

        public GroupLeaders(int capacity, Allocator allocator)
        {
            _turns = new NativeHashMap<Entity, GroupTurn>(capacity, allocator);
            _claims = new NativeParallelMultiHashMap<Entity, Entity>(capacity * 4, allocator);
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

                var leader = Entity.Null;
                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    var character = members[i].Character;
                    if (!living.IsAliveIn(character, locationIndex))
                    {
                        continue;
                    }

                    if (!rejoining.IsComponentEnabled(character))
                    {
                        leader = character;
                        break;
                    }

                    if (leader == Entity.Null)
                    {
                        leader = character;
                    }
                }

                if (leader != Entity.Null)
                {
                    _turns[group] = new GroupTurn { Leader = leader };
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

        /// <summary>Marks the enemy as picked by a member of the group this tick.</summary>
        public void Claim(Entity group, Entity enemy)
        {
            _claims.Add(group, enemy);
        }

        public bool IsClaimed(Entity group, Entity enemy)
        {
            if (!_claims.TryGetFirstValue(group, out var claimed, out var iterator))
            {
                return false;
            }

            do
            {
                if (claimed == enemy)
                {
                    return true;
                }
            }
            while (_claims.TryGetNextValue(out claimed, ref iterator));

            return false;
        }

        public void Dispose()
        {
            _turns.Dispose();
            _claims.Dispose();
        }
    }

    /// <summary>What a group's members share while they decide in one tick.</summary>
    public struct GroupTurn
    {
        public Entity Leader;
        /// <summary>The leader's target this tick (focus); Entity.Null until the leader decided, and without one.</summary>
        public Entity LeaderTarget;
    }
}
