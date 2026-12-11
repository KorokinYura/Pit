using System.Collections.Generic;
using System.Linq;
using Pit.Commands;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>An <see cref="IGroupCommandSender"/> that only writes down what it was asked to send, in order.</summary>
    public sealed class RecordingGroupSender : IGroupCommandSender
    {
        public List<(Entity Group, Entity[] Members)> Reorders { get; } = new List<(Entity Group, Entity[] Members)>();

        public List<(Entity Character, Entity ToGroup)> Moves { get; } = new List<(Entity Character, Entity ToGroup)>();

        public List<(Entity Group, string Name)> Renames { get; } = new List<(Entity Group, string Name)>();

        public void ReorderGroup(Entity group, IReadOnlyList<Entity> members)
        {
            Reorders.Add((group, members.ToArray()));
        }

        public void MoveMember(Entity character, Entity toGroup)
        {
            Moves.Add((character, toGroup));
        }

        public void RenameGroup(Entity group, string name)
        {
            Renames.Add((group, name));
        }
    }
}
