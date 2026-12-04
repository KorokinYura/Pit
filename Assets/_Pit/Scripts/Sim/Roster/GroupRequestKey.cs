using System;
using Pit.Sim.Core;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sort key for requests that name a group: the group's PersistentId (0 for none or a group that no longer
    /// exists), then a request-specific <see cref="Detail"/>. Requests are handled in this order, never by entity
    /// index; two requests with equal keys say the same thing, so their relative order doesn't matter.
    /// </summary>
    public struct GroupRequestKey : IComparable<GroupRequestKey>
    {
        public ulong GroupId;
        public int Detail;
        /// <summary>Index of the request in the array the keys were built from.</summary>
        public int Index;

        public GroupRequestKey(Entity group, int detail, int index, ComponentLookup<PersistentId> persistentIds)
        {
            GroupId = persistentIds.HasComponent(group) ? persistentIds[group].Value : 0;
            Detail = detail;
            Index = index;
        }

        public int CompareTo(GroupRequestKey other)
        {
            int order = GroupId.CompareTo(other.GroupId);
            return order != 0 ? order : Detail.CompareTo(other.Detail);
        }
    }
}
