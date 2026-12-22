using System.Collections.Generic;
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
    /// Buys a deal's recent sales back into the shared stash, all lines or none, for the sum of the gold they paid, taken
    /// once, instance and all, and removes them from the buyback list. A line names its entry by sale id, so earlier sales
    /// and buybacks that shift the list never redirect it. Refused with one reason, the first that fails: an empty list, a
    /// sale listed twice, a sale no longer in the list (bought back or pushed out), too little gold, an item
    /// missing from content, no room in the stash for every sale (the stash is restored). Each deal's answer goes to ShopDealAnswers.Buyback.
    /// Deals are applied in the order of their lines' sale ids, each seeing what the earlier ones of the tick took.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RaiseSkillLevelSystem))]
    public partial struct BuybackItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<BuybackRequest, BuybackRequestLine>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PlayerWallet>();
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<BuybackList>();
            state.RequireForUpdate<ShopDealAnswers>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            var shop = new Shop
            {
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
                Buyback = SystemAPI.GetSingletonBuffer<BuybackEntry>(),
                Inventories = inventories,
                Containers = new ItemContainers(
                    inventories,
                    SystemAPI.GetBufferLookup<EquipmentSlot>(true),
                    SystemAPI.GetComponentLookup<SharedStash>(true),
                    SystemAPI.GetComponentLookup<GroupMember>(true),
                    SystemAPI.GetComponentLookup<Group>(true)),
                Stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory },
            };
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            ref var answers = ref SystemAPI.GetSingletonRW<ShopDealAnswers>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            // In an order that depends only on their content, never on entity indices (guidelines 4.2).
            var deals = new DealLines<BuybackRequest, BuybackRequestLine>(_requests, SystemAPI.GetBufferLookup<BuybackRequestLine>(true), Allocator.Temp);
            deals.Sort(new DealOrder { Lines = deals.Lines.AsArray() });
            for (int i = 0; i < deals.Deals.Length; i++)
            {
                var deal = deals.Deals[i];
                if (shop.TryBuyBack(deals.LinesOf(deal), ref wallet, out var reason))
                {
                    answers.Buyback.Done(deal.Request.DealId);
                }
                else
                {
                    answers.Buyback.Refuse(deal.Request.DealId, reason);
                    rejections.Reject(reason);
                }
            }

            deals.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>By the lines' sale ids in turn (a list that is the start of another first), the deal id last.</summary>
        private struct DealOrder : IComparer<Deal<BuybackRequest>>
        {
            public NativeArray<BuybackRequestLine> Lines;

            public int Compare(Deal<BuybackRequest> x, Deal<BuybackRequest> y)
            {
                int order = 0;
                for (int i = 0; order == 0 && i < x.Length && i < y.Length; i++)
                {
                    order = Lines[x.Start + i].SaleId.CompareTo(Lines[y.Start + i].SaleId);
                }

                if (order == 0)
                {
                    order = x.Length.CompareTo(y.Length);
                }

                return order != 0 ? order : x.Request.DealId.CompareTo(y.Request.DealId);
            }
        }

        /// <summary>What a buyback deal checks and changes.</summary>
        private struct Shop
        {
            public BlobAssetReference<ContentBlob> Content;
            public DynamicBuffer<BuybackEntry> Buyback;
            public BufferLookup<InventorySlot> Inventories;
            public ItemContainers Containers;
            public ItemContainerRef Stash;

            public bool TryBuyBack(NativeArray<BuybackRequestLine> lines, ref PlayerWallet wallet, out FixedString128Bytes reason)
            {
                if (!TryPrice(lines, out long total, out reason))
                {
                    return false;
                }

                if (wallet.Gold < total)
                {
                    reason = ShopRefusals.NoGold;
                    return false;
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    if (Content.Value.FindItem(Buyback[IndexOf(lines[i].SaleId)].ItemId) < 0)
                    {
                        reason = ShopRefusals.NotBoughtBack;
                        return false;
                    }
                }

                // The stash is taken for writing only now, so a refused deal leaves its change version as it was. Back up
                // and restore (guidelines 4.2): every sale is placed, and the stash goes back when one doesn't fit.
                var slots = Inventories[Stash.Owner];
                var backup = slots.ToNativeArray(Allocator.Temp);
                var stash = Containers.GetInventory(Stash, Content);
                bool placed = true;
                for (int i = 0; i < lines.Length && placed; i++)
                {
                    var entry = Buyback[IndexOf(lines[i].SaleId)];
                    placed = stash.TryPlace(new ItemStack { ItemId = entry.ItemId, Count = entry.Count, Instance = entry.Instance });
                }

                if (!placed)
                {
                    slots.CopyFrom(backup);
                }

                backup.Dispose();
                if (!placed)
                {
                    reason = ShopRefusals.NoRoom;
                    return false;
                }

                wallet.Gold -= total;
                for (int i = 0; i < lines.Length; i++)
                {
                    Buyback.RemoveAt(IndexOf(lines[i].SaleId));
                }

                return true;
            }

            /// <summary>The deal's total, the sum of its sales' prices, once every line names a sale still listed, once.</summary>
            private bool TryPrice(NativeArray<BuybackRequestLine> lines, out long total, out FixedString128Bytes reason)
            {
                total = 0;
                reason = default;
                if (lines.Length == 0)
                {
                    reason = ShopRefusals.Empty;
                    return false;
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    for (int j = i + 1; j < lines.Length; j++)
                    {
                        if (lines[i].SaleId == lines[j].SaleId)
                        {
                            reason = ShopRefusals.SaleTwice;
                            return false;
                        }
                    }
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    int index = IndexOf(lines[i].SaleId);
                    if (index < 0)
                    {
                        reason = ShopRefusals.SaleGone;
                        return false;
                    }

                    total += Buyback[index].Price;
                }

                return true;
            }

            private int IndexOf(ulong saleId)
            {
                for (int i = 0; i < Buyback.Length; i++)
                {
                    if (Buyback[i].SaleId == saleId)
                    {
                        return i;
                    }
                }

                return -1;
            }
        }
    }
}
