using System;
using System.Diagnostics;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// The rule for several ObserveGroupRequests in one tick: they are applied in group PersistentId order (the hub view
    /// first, see <see cref="GroupRequestKey"/>), a request for something that is not a group or for the view of a closed hub
    /// is rejected, and the last valid one stays observed. ObserveGroupSystem applies it; SaveWriter uses it to write the group the pending requests
    /// will leave watched.
    /// </summary>
    public struct ObserveRequestOrder
    {
        /// <param name="observed">The group watched before the requests.</param>
        /// <param name="requests">The requests, in any order.</param>
        /// <param name="groupIds">Per request, its group's PersistentId; 0 for the hub view or an entity without one.</param>
        /// <param name="isGroup">Per request, whether its group entity is a live group.</param>
        /// <param name="isHubOpen">Whether the hub view may be asked for (OpenedLocationLookup.IsHubOpen).</param>
        /// <param name="rejected">How many requests named something that is not a group.</param>
        /// <param name="refusedHubViews">How many asked for the view of a closed hub.</param>
        /// <returns>The group watched after the requests; Entity.Null is the hub view.</returns>
        public Entity Apply(Entity observed, NativeArray<ObserveGroupRequest> requests, NativeArray<ulong> groupIds, NativeArray<bool> isGroup, bool isHubOpen, out int rejected, out int refusedHubViews)
        {
            CheckLengths(requests.Length, groupIds.Length, isGroup.Length);
            rejected = 0;
            refusedHubViews = 0;
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey { GroupId = groupIds[i], Index = i };
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                int index = keys[k].Index;
                var group = requests[index].Group;
                if (group != Entity.Null && !isGroup[index])
                {
                    rejected++;
                    continue;
                }

                if (group == Entity.Null && !isHubOpen)
                {
                    refusedHubViews++;
                    continue;
                }

                observed = group;
            }

            keys.Dispose();
            return observed;
        }

        /// <summary>The arrays are index-aligned; checked only where collection checks are on (editor, development).</summary>
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        private void CheckLengths(int requests, int groupIds, int isGroup)
        {
            if (groupIds != requests || isGroup != requests)
            {
                throw new ArgumentException("ObserveRequestOrder.Apply needs one group id and one group flag per request.");
            }
        }
    }
}
