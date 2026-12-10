using System.Collections.Generic;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Commands
{
    public sealed class GroupCommandSender : IGroupCommandSender
    {
        private readonly SimRequestWriter _writer;

        public GroupCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void ReorderGroup(Entity group, IReadOnlyList<Entity> members)
        {
            var listed = new List<ReorderGroupRequestMember>(members.Count);
            foreach (var member in members)
            {
                listed.Add(new ReorderGroupRequestMember { Character = member });
            }

            _writer.Write(new ReorderGroupRequest { Group = group }, listed);
        }

        public void MoveMember(Entity character, Entity toGroup)
        {
            _writer.Write(new MoveMemberRequest { Character = character, ToGroup = toGroup });
        }

        public void RenameGroup(Entity group, string name)
        {
            var groupName = new FixedString32Bytes();
            groupName.CopyFromTruncated(name);
            _writer.Write(new RenameGroupRequest { Group = group, Name = groupName });
        }
    }
}
