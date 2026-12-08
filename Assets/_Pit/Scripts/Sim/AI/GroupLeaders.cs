using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The leader of every group in one location for this tick: its first member, in the group's order, that is alive
    /// there. Filled at the start of each location's decisions (a member that fell earlier in the tick is no unit any
    /// more, so the next one leads from the same tick); keeps no state between ticks.
    /// </summary>
    public struct GroupLeaders
    {
        private NativeHashMap<Entity, GroupTurn> _turns;

        public GroupLeaders(int capacity, Allocator allocator)
        {
            _turns = new NativeHashMap<Entity, GroupTurn>(capacity, allocator);
        }

        /// <summary>Takes this location's groups (those whose Group.Location is <paramref name="location"/>), dropping the last location's.</summary>
        public void Fill(Entity location, int locationIndex, NativeArray<Entity> groups, ComponentLookup<Group> groupData, BufferLookup<GroupMemberEntry> entries, in LivingUnits living)
        {
            _turns.Clear();
            for (int g = 0; g < groups.Length; g++)
            {
                var group = groups[g];
                if (groupData[group].Location != location)
                {
                    continue;
                }

                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    if (living.IsAliveIn(members[i].Character, locationIndex))
                    {
                        _turns[group] = new GroupTurn { Leader = members[i].Character };
                        break;
                    }
                }
            }
        }

        /// <summary>The group's leader in this location; Entity.Null when no member is alive here.</summary>
        public Entity LeaderOf(Entity group)
        {
            return _turns.TryGetValue(group, out var turn) ? turn.Leader : Entity.Null;
        }

        public void Dispose()
        {
            _turns.Dispose();
        }
    }

    /// <summary>What a group's members share while they decide in one tick.</summary>
    public struct GroupTurn
    {
        public Entity Leader;
    }
}
