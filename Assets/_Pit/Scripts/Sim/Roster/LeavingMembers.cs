using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Takes characters out of their groups, writing the members in place, so a later request of the tick sees who is left.
    /// A group left empty is destroyed at the command buffer's playback; a watched one leaves the player at the hub. What
    /// the character's own GroupMember says is the caller's. Built in OnUpdate from a read-write lookup.
    /// </summary>
    public struct LeavingMembers
    {
        private EntityCommandBuffer _commands;
        private BufferLookup<GroupMemberEntry> _entries;
        private readonly Entity _observed;

        /// <param name="observed">The watched group; Entity.Null for none.</param>
        public LeavingMembers(EntityCommandBuffer commands, BufferLookup<GroupMemberEntry> entries, Entity observed)
        {
            _commands = commands;
            _entries = entries;
            _observed = observed;
        }

        /// <summary>The character leaves the group, the others keeping their order. Returns whether that emptied the group.</summary>
        public bool Leave(Entity group, Entity character)
        {
            var members = _entries[group];
            for (int i = members.Length - 1; i >= 0; i--)
            {
                if (members[i].Character == character)
                {
                    members.RemoveAt(i);
                }
            }

            if (!members.IsEmpty)
            {
                return false;
            }

            _commands.DestroyEntity(group);
            if (group == _observed)
            {
                var observe = _commands.CreateEntity();
                _commands.AddComponent(observe, new ObserveGroupRequest { Group = Entity.Null });
            }

            return true;
        }
    }
}
