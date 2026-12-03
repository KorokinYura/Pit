using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// Buys recent sales back into the shared stash for the gold they paid, instance and all, and removes them from the
    /// buyback list. An index out of range, an entry that doesn't hold the expected item, an item missing from content or
    /// too little gold is rejected. Requests are applied from the highest index down, so removing an entry never shifts
    /// the index of a later request; equal indices by item id. Once an entry is bought, a later request for the same or a
    /// higher index is rejected: it would land on a newer entry the player never picked.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LearnSkillSystem))]
    public partial struct BuybackItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<BuybackItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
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
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            var buyback = SystemAPI.GetSingletonBuffer<BuybackEntry>();
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(true),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true));
            var stash = containers.GetInventory(new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory }, content);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            int bought = int.MaxValue;
            var requests = OrderRequests();
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (request.Index < 0 || request.Index >= buyback.Length || request.Index >= bought || buyback[request.Index].ItemId != request.ItemId)
                {
                    rejections.Reject("Only the expected item in the buyback list can be bought back.");
                    continue;
                }

                var entry = buyback[request.Index];
                if (wallet.Gold < entry.Price)
                {
                    rejections.Reject("Not enough gold.");
                    continue;
                }

                if (!stash.TryPlace(new ItemStack { ItemId = entry.ItemId, Count = entry.Count, Instance = entry.Instance }))
                {
                    rejections.Reject("This item can't be bought back.");
                    continue;
                }

                wallet.Gold -= entry.Price;
                buyback.RemoveAt(request.Index);
                bought = request.Index;
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests()
        {
            var requests = _requests.ToComponentDataArray<BuybackItemRequest>(Allocator.Temp);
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
            public BuybackItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = other.Request.Index.CompareTo(Request.Index);
                return order != 0 ? order : Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
            }
        }
    }
}
