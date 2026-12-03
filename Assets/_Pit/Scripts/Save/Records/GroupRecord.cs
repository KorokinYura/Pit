using System.Collections.Generic;

namespace Pit.Save.Records
{
    public sealed class GroupRecord
    {
        public ulong Id;
        /// <summary>The members' PersistentIds in the group's order.</summary>
        public List<ulong> Members = new List<ulong>();
        /// <summary>The content id of the location the group is in; 0 = the hub.</summary>
        public int LocationId;
    }
}
