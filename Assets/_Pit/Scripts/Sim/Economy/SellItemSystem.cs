using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// Sells items from a slot of an inventory, equipment or the stash in the hub for EconomyRules.CalculateSellPrice.
    /// An empty or locked slot, an item that can't be sold or a count above the stack is rejected. Selling from
    /// equipment flags the owner's permanent stats. Requests are applied in an order derived from their content.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(UnloadInventorySystem))]
    public partial struct SellItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SellItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<PlayerWallet>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; stat and AI jobs read inventories and equipment.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            var statsChanged = SystemAPI.GetComponentLookup<PermanentStatsChanged>();
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true));
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var source = request.Source;
                if (!containers.Exists(source) || !containers.IsInHub(source))
                {
                    rejections.Reject("Items can only be sold in the hub.");
                    continue;
                }

                var stack = containers.Get(source, request.Slot);
                if (stack.IsEmpty || stack.IsLocked)
                {
                    rejections.Reject("Only a filled, unlocked slot can be sold.");
                    continue;
                }

                int itemIndex = content.Value.FindItem(stack.ItemId);
                if (itemIndex < 0 || !content.Value.Items[itemIndex].IsSellable)
                {
                    rejections.Reject("This item can't be sold.");
                    continue;
                }

                int count = request.Count == 0 ? stack.Count : request.Count;
                if (count < 1 || count > stack.Count)
                {
                    rejections.Reject("Invalid item count.");
                    continue;
                }

                stack.Count -= count;
                containers.Set(source, request.Slot, stack.Count > 0 ? stack : default);
                wallet.Gold += economy.CalculateSellPrice(content.Value.Items[itemIndex].Price, count);
                if (source.Kind == ContainerKind.Equipment && statsChanged.HasComponent(source.Owner))
                {
                    statsChanged.SetComponentEnabled(source.Owner, true);
                }
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SellItemRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    OwnerId = persistentIds.HasComponent(request.Source.Owner) ? persistentIds[request.Source.Owner].Value : 0,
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
            public SellItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = OwnerId.CompareTo(other.OwnerId);
                if (order == 0)
                {
                    order = ((int)Request.Source.Kind).CompareTo((int)other.Request.Source.Kind);
                }

                if (order == 0)
                {
                    order = Request.Slot.CompareTo(other.Request.Slot);
                }

                return order != 0 ? order : Request.Count.CompareTo(other.Request.Count);
            }
        }
    }
}
