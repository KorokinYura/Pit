using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Records, into a command buffer, fallen members coming back to life in their group's location: each becomes a unit
    /// placed in formation around the entry point with full health, as a sent group arrives (EntryFormation), its body is
    /// gone (FallenMembers.Raise) and it starts on its way back to its group (Rejoining). Who is raised is the caller's
    /// choice: RejoinGroupSystem takes those past the delay, the test tool HealGroupSystem every fallen member.
    /// </summary>
    public struct RejoinRaise
    {
        private EntityCommandBuffer _commands;
        private EntryFormation _formation;
        private FallenMembers _fallenMembers;

        public RejoinRaise(EntityCommandBuffer commands, EntryFormation formation, FallenMembers fallenMembers)
        {
            _commands = commands;
            _formation = formation;
            _fallenMembers = fallenMembers;
        }

        /// <summary>Raises the fallen members, in order on the formation spots; every one of them must be fallen.</summary>
        public void Raise(NativeArray<Entity> members, in Location location)
        {
            _formation.Place(members, location);
            for (int i = 0; i < members.Length; i++)
            {
                _fallenMembers.Raise(members[i]);
                _commands.SetComponentEnabled<Rejoining>(members[i], true);
            }
        }
    }
}
