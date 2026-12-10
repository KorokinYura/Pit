using System.Collections.Generic;
using Pit.Sim.Roster;

namespace Pit.Save.Records
{
    public sealed class GroupRecord
    {
        public ulong Id;
        /// <summary>A save without it loads the default name.</summary>
        public string Name = string.Empty;
        /// <summary>The members' PersistentIds in the group's order.</summary>
        public List<ulong> Members = new List<ulong>();
        /// <summary>The content id of the location the group is in; 0 = the hub.</summary>
        public int LocationId;
        /// <summary>The group's autobattle target mode; a save without it reads as Defend.</summary>
        public GroupTargetMode TargetMode;
    }
}
