using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Breaks items that can be enhanced into EconomyRules.CalculateCrystalYield(Price) crystals for the stash; the
    /// enhancement level adds nothing, so safe enhancement followed by dismantling never makes crystals cheaper. A
    /// container outside the hub, an empty or locked slot, an item that can't be enhanced, a yield of 0 or a crystal item
    /// missing from the content is rejected.
    /// The item's instance is destroyed; a dismantled equipped item flags its owner's permanent stats. Requests are
    /// applied in an order derived from their content.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(AttachItemInstanceSystem))]
    public partial struct DismantleItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<DismantleItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<SharedStash>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; stat and AI jobs read inventories and equipment.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true));
            var statsChanged = SystemAPI.GetComponentLookup<PermanentStatsChanged>();
            var stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory };
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var container = request.Container;
                if (!containers.Exists(container) || !containers.IsInHub(container))
                {
                    rejections.Reject("Items can only be dismantled in the hub.");
                    continue;
                }

                var stack = containers.Get(container, request.Slot);
                if (stack.IsEmpty || stack.IsLocked)
                {
                    rejections.Reject("Only a filled, unlocked slot can be dismantled.");
                    continue;
                }

                int itemIndex = content.Value.FindItem(stack.ItemId);
                // Without a crystal item the stash couldn't take the yield, and the item would be lost for nothing.
                int crystals = itemIndex < 0 || content.Value.Items[itemIndex].MaxEnhancementLevel <= 0 || content.Value.FindItem(economy.CrystalItemId) < 0
                    ? 0
                    : economy.CalculateCrystalYield(content.Value.Items[itemIndex].Price);
                if (crystals <= 0)
                {
                    rejections.Reject("This item can't be dismantled.");
                    continue;
                }

                containers.Set(container, request.Slot, default);
                if (stack.Instance != Entity.Null)
                {
                    commands.DestroyEntity(stack.Instance);
                }

                crystals = containers.GetInventory(stash, content).TryAdd(economy.CrystalItemId, crystals);
                if (container.Kind == ContainerKind.Equipment && statsChanged.HasComponent(container.Owner))
                {
                    statsChanged.SetComponentEnabled(container.Owner, true);
                }

                var message = commands.CreateEntity();
                commands.AddComponent(message, new ItemDismantledEvent { ItemId = stack.ItemId, CrystalItemId = economy.CrystalItemId, CrystalCount = crystals });
                commands.AddComponent<SimEvent>(message);
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<DismantleItemRequest>(Allocator.Temp);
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
            public DismantleItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = OwnerId.CompareTo(other.OwnerId);
                if (order == 0)
                {
                    order = ((int)Request.Container.Kind).CompareTo((int)other.Request.Container.Kind);
                }

                return order != 0 ? order : Request.Slot.CompareTo(other.Request.Slot);
            }
        }
    }
}
