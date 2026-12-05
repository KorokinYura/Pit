using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Whether a death counts as a kill for the player: the victim is an enemy and the killer is a character in a group
    /// that is not fallen. A killer that died in the same tick still counts (it falls only after rewards); one that died
    /// earlier, whose damage over time made the kill, is fallen and gives nothing.
    /// </summary>
    public readonly struct KillCredit
    {
        private readonly ComponentLookup<EnemyUnit> _enemies;
        private readonly ComponentLookup<GroupMember> _groupMembers;
        private readonly BufferLookup<GroupMemberEntry> _groupEntries;
        private readonly ComponentLookup<Fallen> _fallen;

        public KillCredit(ComponentLookup<EnemyUnit> enemies, ComponentLookup<GroupMember> groupMembers, BufferLookup<GroupMemberEntry> groupEntries, ComponentLookup<Fallen> fallen)
        {
            _enemies = enemies;
            _groupMembers = groupMembers;
            _groupEntries = groupEntries;
            _fallen = fallen;
        }

        public bool IsCredited(in UnitDiedEvent death)
        {
            return _enemies.HasComponent(death.Victim)
                && _groupMembers.HasComponent(death.Killer)
                && _groupEntries.HasBuffer(_groupMembers[death.Killer].Group)
                && !_fallen.IsComponentEnabled(death.Killer);
        }
    }
}
