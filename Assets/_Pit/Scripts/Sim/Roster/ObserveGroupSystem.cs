using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Switches which group the player watches; Entity.Null is the hub view, refused while the hub isn't open. Several requests in one tick follow
    /// <see cref="ObserveRequestOrder"/> (also used by the save writer): the last valid one in group PersistentId order
    /// stays observed.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RejoinGroupSystem))]
    public partial struct ObserveGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<ObserveGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ObservedGroup>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocations>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            bool isHubOpen = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true)).IsHubOpen(ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var observed = SystemAPI.GetSingletonRW<ObservedGroup>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<ObserveGroupRequest>(Allocator.Temp);
            var groupIds = new NativeArray<ulong>(requests.Length, Allocator.Temp);
            var isGroup = new NativeArray<bool>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var group = requests[i].Group;
                groupIds[i] = persistentIds.HasComponent(group) ? persistentIds[group].Value : 0;
                isGroup[i] = groups.HasComponent(group);
            }

            var watched = new ObserveRequestOrder().Apply(observed.ValueRO.Group, requests, groupIds, isGroup, isHubOpen, out int rejected, out int refusedHubViews);
            if (watched != observed.ValueRO.Group)
            {
                observed.ValueRW.Group = watched;
            }

            for (int i = 0; i < rejected; i++)
            {
                rejections.Reject("Group does not exist.");
            }

            for (int i = 0; i < refusedHubViews; i++)
            {
                rejections.Reject(LocationRefusals.HubClosed);
            }

            requests.Dispose();
            groupIds.Dispose();
            isGroup.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
