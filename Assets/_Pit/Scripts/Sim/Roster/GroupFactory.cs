using Pit.Sim.Core;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>Records, into a command buffer, a group in the hub: the one list of a group's components.</summary>
    public struct GroupFactory
    {
        private EntityCommandBuffer _commands;

        public GroupFactory(EntityCommandBuffer commands)
        {
            _commands = commands;
        }

        /// <summary>A group without members yet; <see cref="Add"/> puts them in, the leader first.</summary>
        public Entity Create(ulong persistentId, in FixedString32Bytes name, GroupTargetMode mode)
        {
            var group = _commands.CreateEntity();
            _commands.AddComponent(group, new PersistentId { Value = persistentId });
            _commands.AddComponent(group, new Group { Location = Entity.Null });
            _commands.AddComponent(group, new GroupTactics { Mode = mode });
            _commands.AddComponent(group, new GroupName { Value = name });
            _commands.AddBuffer<GroupMemberEntry>(group);
            return group;
        }

        public void Add(Entity group, Entity character)
        {
            _commands.AppendToBuffer(group, new GroupMemberEntry { Character = character });
            _commands.SetComponent(character, new GroupMember { Group = group });
        }
    }
}
