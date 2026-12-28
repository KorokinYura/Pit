using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Disbands a group that is in the hub: members return to the pool, none of them fallen (a group loaded from a save
    /// may wait in the hub with fallen members for one tick before it goes back in), and the group is destroyed. Refused
    /// while the hub isn't open: a group is there only on its way into a location, and its members would be stuck.
    /// Requests are handled in group PersistentId order; a second request for a group disbanded this tick is rejected.
    /// Disbanding the watched group asks for the hub view with an ObserveGroupRequest (ObserveGroupSystem, later this
    /// tick, stays the only code that switches ObservedGroup), so ObservedGroup never names a destroyed group; an observe
    /// request for another group in the same tick still wins, as the hub view is applied first.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ReorderGroupSystem))]
    public partial struct DisbandGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<DisbandGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocations>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            bool isHubOpen = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true)).IsHubOpen(ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var observed = SystemAPI.TryGetSingleton<ObservedGroup>(out var observedGroup) ? observedGroup.Group : Entity.Null;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var fallenMembers = new FallenMembers(commands, fallen);

            var requests = _requests.ToComponentDataArray<DisbandGroupRequest>(Allocator.Temp);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, 0, i, persistentIds);
            }

            keys.Sort();
            // The lookups show the state before this tick's disbands play back.
            var disbanded = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            for (int k = 0; k < keys.Length; k++)
            {
                var group = requests[keys[k].Index].Group;
                if (!groups.HasComponent(group) || disbanded.Contains(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (groups[group].Location != Entity.Null)
                {
                    rejections.Reject("Recall the group before disbanding it.");
                    continue;
                }

                if (!isHubOpen)
                {
                    rejections.Reject(LocationRefusals.HubClosed);
                    continue;
                }

                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    commands.SetComponent(members[i].Character, new GroupMember { Group = Entity.Null });
                    if (fallen.IsComponentEnabled(members[i].Character))
                    {
                        fallenMembers.Raise(members[i].Character);
                    }
                }

                commands.DestroyEntity(group);
                disbanded.Add(group);
                if (group == observed)
                {
                    var observe = commands.CreateEntity();
                    commands.AddComponent(observe, new ObserveGroupRequest { Group = Entity.Null });
                }
            }

            requests.Dispose();
            keys.Dispose();
            disbanded.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
