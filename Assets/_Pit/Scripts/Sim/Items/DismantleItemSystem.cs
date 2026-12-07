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
    /// Breaks items from a slot of the shared stash (Yura: items are dismantled only from the stash, never from a
    /// character) into EconomyRules.CalculateDismantleYield(Price, MaxEnhancementLevel) crystals for the stash; the enhancement level adds
    /// nothing, so safe enhancement followed by dismantling never makes crystals cheaper. An empty or locked slot, a slot
    /// that no longer holds the item the request names, an item that can't be enhanced, a yield of 0 or a crystal item
    /// missing from the content is rejected. The item's instance is destroyed. Requests are applied in slot order, then
    /// item.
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
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(true),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true),
                SystemAPI.GetComponentLookup<Fallen>(true));
            var stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory };
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var stack = containers.Get(stash, request.Slot);
                if (stack.IsEmpty || stack.IsLocked || stack.ItemId != request.ItemId)
                {
                    rejections.Reject("Only the expected item in an unlocked stash slot can be dismantled.");
                    continue;
                }

                // Without a crystal item the stash couldn't take the yield, and the item would be lost for nothing.
                int itemIndex = content.Value.FindItem(stack.ItemId);
                int crystals = itemIndex < 0 || content.Value.FindItem(economy.CrystalItemId) < 0
                    ? 0
                    : economy.CalculateDismantleYield(content.Value.Items[itemIndex].Price, content.Value.Items[itemIndex].MaxEnhancementLevel);
                if (crystals <= 0)
                {
                    rejections.Reject("This item can't be dismantled.");
                    continue;
                }

                containers.Set(stash, request.Slot, default);
                if (stack.Instance != Entity.Null)
                {
                    commands.DestroyEntity(stack.Instance);
                }

                crystals = containers.GetInventory(stash, content).TryAdd(economy.CrystalItemId, crystals);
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
        private NativeArray<OrderedRequest> OrderRequests()
        {
            var requests = _requests.ToComponentDataArray<DismantleItemRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                ordered[i] = new OrderedRequest { Request = requests[i] };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public DismantleItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = Request.Slot.CompareTo(other.Request.Slot);
                return order != 0 ? order : Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
            }
        }
    }
}
