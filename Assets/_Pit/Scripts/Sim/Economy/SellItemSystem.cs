using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// Sells items from a slot of the shared stash (Yura: items are sold only from the stash, never from a character's
    /// inventory or equipment) for EconomyRules.CalculateSellPrice. An empty or locked slot, an item that can't be sold or
    /// a count above the stack is rejected, and so is a slot that no longer holds the item the request names. Each sale is
    /// appended to the buyback list with a new sale id, the gold it paid and, when the whole stack goes, its instance; entries beyond
    /// EconomyRules.BuybackCapacity drop out oldest first and take their instances with them. Requests are applied in slot
    /// order, then item, then count (a whole-stack sale first).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetSkillBarSlotSystem))]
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
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<BuybackList>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(true),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true),
                SystemAPI.GetComponentLookup<Fallen>(true));
            var buyback = SystemAPI.GetSingletonBuffer<BuybackEntry>();
            ref var buybackList = ref SystemAPI.GetSingletonRW<BuybackList>().ValueRW;
            var stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory };
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var slot = containers.Get(stash, request.Slot);
                if (slot.IsEmpty || slot.IsLocked || slot.ItemId != request.ItemId)
                {
                    rejections.Reject("Only the expected item in an unlocked stash slot can be sold.");
                    continue;
                }

                int itemIndex = content.Value.FindItem(slot.ItemId);
                if (itemIndex < 0 || !content.Value.Items[itemIndex].IsSellable)
                {
                    rejections.Reject("This item can't be sold.");
                    continue;
                }

                int count = request.Count == 0 ? slot.Count : request.Count;
                if (count < 1 || count > slot.Count)
                {
                    rejections.Reject("Invalid item count.");
                    continue;
                }

                slot.Count -= count;
                containers.Set(stash, request.Slot, slot.Count > 0 ? slot : default);
                long price = economy.CalculateSellPrice(content.Value.Items[itemIndex].Price, count);
                wallet.Gold += price;
                buyback.Add(new BuybackEntry { SaleId = ++buybackList.LastSaleId, ItemId = request.ItemId, Count = count, Instance = slot.Count == 0 ? slot.Instance : Entity.Null, Price = price });
            }

            DropOldest(buyback, economy.BuybackCapacity, commands);

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Keeps the newest <paramref name="capacity"/> entries; an upgraded item pushed out leaves the game with its
        /// upgrades.
        /// </summary>
        private void DropOldest(DynamicBuffer<BuybackEntry> buyback, int capacity, EntityCommandBuffer commands)
        {
            int excess = buyback.Length - math.max(0, capacity);
            for (int i = 0; i < excess; i++)
            {
                if (buyback[i].Instance != Entity.Null)
                {
                    commands.DestroyEntity(buyback[i].Instance);
                }
            }

            if (excess > 0)
            {
                buyback.RemoveRange(0, excess);
            }
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests()
        {
            var requests = _requests.ToComponentDataArray<SellItemRequest>(Allocator.Temp);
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
            public SellItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = Request.Slot.CompareTo(other.Request.Slot);
                if (order == 0)
                {
                    order = Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
                }

                return order != 0 ? order : Request.Count.CompareTo(other.Request.Count);
            }
        }
    }
}
