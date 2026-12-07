using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Whether a death counts as a kill for the player: the victim is an enemy and the killer is a character in a group,
    /// including a character that died in this same tick or is in the hub alive. A source that died earlier is never the
    /// killer: its own hits stopped when it died, and ForgetDeadSourcesSystem took it off its effects.
    /// </summary>
    public readonly struct KillCredit
    {
        private readonly ComponentLookup<EnemyUnit> _enemies;
        private readonly ComponentLookup<GroupMember> _groupMembers;
        private readonly BufferLookup<GroupMemberEntry> _groupEntries;

        public KillCredit(ComponentLookup<EnemyUnit> enemies, ComponentLookup<GroupMember> groupMembers, BufferLookup<GroupMemberEntry> groupEntries)
        {
            _enemies = enemies;
            _groupMembers = groupMembers;
            _groupEntries = groupEntries;
        }

        public bool IsCredited(in UnitDiedEvent death)
        {
            return _enemies.HasComponent(death.Victim)
                && _groupMembers.HasComponent(death.Killer)
                && _groupEntries.HasBuffer(_groupMembers[death.Killer].Group);
        }
    }
}
