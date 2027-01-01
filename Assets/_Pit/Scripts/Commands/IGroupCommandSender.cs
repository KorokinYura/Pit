using System.Collections.Generic;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>Commands on a group's members and name; invalid ones come back as CommandRejectedEvents.</summary>
    public interface IGroupCommandSender
    {
        /// <summary>Anywhere; <paramref name="members"/> are exactly the group's members in their new order, the first one leading.</summary>
        void ReorderGroup(Entity group, IReadOnlyList<Entity> members);

        /// <summary>For a character in the hub; the group may be out in a location, and Entity.Null is the pool.</summary>
        void MoveMember(Entity character, Entity toGroup);

        /// <summary>Anywhere; a name too long for the simulation is cut at a whole character.</summary>
        void RenameGroup(Entity group, string name);
    }
}
