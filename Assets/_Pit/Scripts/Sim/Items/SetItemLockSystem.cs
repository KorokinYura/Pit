using System;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Sets or clears the lock of a filled inventory slot (a character's or the stash), anywhere; a lock on equipment, an
    /// empty slot, a slot holding another item than the request names or a missing container is rejected. Requests are
    /// applied in an order derived from their content.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ItemCommandSystem))]
    public partial struct SetItemLockSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetItemLockRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true),
                SystemAPI.GetComponentLookup<Fallen>(true));
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var container = request.Container;
                var stack = container.Kind == ContainerKind.Inventory && containers.Exists(container)
                    ? containers.Get(container, request.Slot)
                    : default;
                if (stack.IsEmpty)
                {
                    rejections.Reject("Only a filled inventory slot can be locked or unlocked.");
                    continue;
                }

                if (stack.ItemId != request.ItemId)
                {
                    rejections.Reject("The slot no longer holds that item.");
                    continue;
                }

                stack.IsLocked = request.IsLocked;
                containers.Set(container, request.Slot, stack);
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Requests in an order that depends only on their content, never on entity indices (guidelines 4.2); a lock and an
        /// unlock of one slot in the same tick end locked, whatever order they were sent in.
        /// </summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SetItemLockRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    OwnerId = persistentIds.HasComponent(request.Container.Owner) ? persistentIds[request.Container.Owner].Value : 0,
                    Request = request,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong OwnerId;
            public SetItemLockRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = OwnerId.CompareTo(other.OwnerId);
                if (order == 0)
                {
                    order = ((int)Request.Container.Kind).CompareTo((int)other.Request.Container.Kind);
                }

                if (order == 0)
                {
                    order = Request.Slot.CompareTo(other.Request.Slot);
                }

                if (order == 0)
                {
                    order = Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
                }

                return order != 0 ? order : Request.IsLocked.CompareTo(other.Request.IsLocked);
            }
        }
    }
}
