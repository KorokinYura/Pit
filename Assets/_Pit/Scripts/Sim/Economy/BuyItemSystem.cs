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
    /// Buys items from a shop into an inventory in the hub (a character's or the stash) for EconomyRules.CalculateBuyPrice. An
    /// unknown shop, an item it doesn't sell, a bad count, a target outside the hub, dead or not an inventory, too little gold
    /// or room is rejected with gold and containers untouched. Requests are applied in an order derived from their content.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SellItemSystem))]
    public partial struct BuyItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<BuyItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<PlayerWallet>();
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
                SystemAPI.GetComponentLookup<Group>(true));
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                int shopIndex = content.Value.FindShop(request.ShopId);
                int itemIndex = content.Value.FindItem(request.ItemId);
                if (shopIndex < 0 || itemIndex < 0 || !content.Value.Shops[shopIndex].Sells(request.ItemId))
                {
                    rejections.Reject("The shop doesn't sell this item.");
                    continue;
                }

                if (request.Count < 1)
                {
                    rejections.Reject("Invalid item count.");
                    continue;
                }

                var target = request.Target;
                if (target.Kind != ContainerKind.Inventory || !containers.Exists(target) || !containers.TakesHubActions(target, fallen))
                {
                    rejections.Reject("Items can only be bought into an inventory in the hub.");
                    continue;
                }

                long cost = economy.CalculateBuyPrice(content.Value.Items[itemIndex].Price, request.Count);
                if (wallet.Gold < cost)
                {
                    rejections.Reject("Not enough gold.");
                    continue;
                }

                var inventory = containers.GetInventory(target, content);
                if (inventory.CalculateCapacity(request.ItemId) < request.Count)
                {
                    rejections.Reject("Not enough room.");
                    continue;
                }

                wallet.Gold -= cost;
                inventory.TryAdd(request.ItemId, request.Count);
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<BuyItemRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    OwnerId = persistentIds.HasComponent(request.Target.Owner) ? persistentIds[request.Target.Owner].Value : 0,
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
            public BuyItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = OwnerId.CompareTo(other.OwnerId);
                if (order == 0)
                {
                    order = ((int)Request.Target.Kind).CompareTo((int)other.Request.Target.Kind);
                }

                if (order == 0)
                {
                    order = Request.ShopId.Value.CompareTo(other.Request.ShopId.Value);
                }

                if (order == 0)
                {
                    order = Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
                }

                return order != 0 ? order : Request.Count.CompareTo(other.Request.Count);
            }
        }
    }
}
