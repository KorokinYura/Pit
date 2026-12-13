using System.Collections.Generic;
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
    /// Sells a deal's stash slots (Yura: items are sold only from the stash, never from a character's inventory or
    /// equipment), all lines or none, each for EconomyRules.CalculateSellPrice of its count. Refused with one reason, the
    /// first that fails: an empty list, a slot listed twice, a slot that no longer holds the line's item and instance or
    /// is locked, an item that can't be sold, a count below 1 or above the slot's. Each line becomes one buyback entry, in
    /// the list's order, with a new sale id, the gold it paid and, when the whole stack goes, its instance; after all deals
    /// of the tick, entries beyond EconomyRules.BuybackCapacity drop out oldest first and take their instances with them.
    /// Each deal's answer goes to ShopDealAnswers.Sell. Deals are applied in an order derived from their lines (slot, item,
    /// count), each seeing what the earlier ones of the tick left in the stash.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SwapSkillBarSlotsSystem))]
    public partial struct SellItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SellRequest, SellRequestLine>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EconomyRules>();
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
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);
            var stashes = SystemAPI.GetComponentLookup<SharedStash>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var shop = new Shop
            {
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
                Economy = economy,
                // The checks read the stash read-only, so a refused deal leaves its change version as it was.
                Seen = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(true), equipment, stashes, members, groups),
                Containers = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(), equipment, stashes, members, groups),
                Stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory },
                Buyback = SystemAPI.GetSingletonBuffer<BuybackEntry>(),
            };
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            ref var buybackList = ref SystemAPI.GetSingletonRW<BuybackList>().ValueRW;
            ref var answers = ref SystemAPI.GetSingletonRW<ShopDealAnswers>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            // In an order that depends only on their content, never on entity indices (guidelines 4.2).
            var deals = new DealLines<SellRequest, SellRequestLine>(_requests, SystemAPI.GetBufferLookup<SellRequestLine>(true), Allocator.Temp);
            deals.Sort(new DealOrder { Lines = deals.Lines.AsArray() });
            for (int i = 0; i < deals.Deals.Length; i++)
            {
                var deal = deals.Deals[i];
                var dealLines = deals.LinesOf(deal);
                if (shop.CanSell(dealLines, out var reason))
                {
                    shop.Sell(dealLines, ref wallet, ref buybackList);
                    answers.Sell.Done(deal.Request.DealId);
                }
                else
                {
                    answers.Sell.Refuse(deal.Request.DealId, reason);
                    rejections.Reject(reason);
                }
            }

            DropOldest(shop.Buyback, economy.BuybackCapacity, commands);

            deals.Dispose();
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

        /// <summary>By the lines in turn (slot, item, count; a list that is the start of another first), the deal id last.</summary>
        private struct DealOrder : IComparer<Deal<SellRequest>>
        {
            public NativeArray<SellRequestLine> Lines;

            public int Compare(Deal<SellRequest> x, Deal<SellRequest> y)
            {
                int order = 0;
                for (int i = 0; order == 0 && i < x.Length && i < y.Length; i++)
                {
                    var a = Lines[x.Start + i];
                    var b = Lines[y.Start + i];
                    order = a.Slot.CompareTo(b.Slot);
                    if (order == 0)
                    {
                        order = a.ItemId.Value.CompareTo(b.ItemId.Value);
                    }

                    if (order == 0)
                    {
                        order = a.Count.CompareTo(b.Count);
                    }
                }

                if (order == 0)
                {
                    order = x.Length.CompareTo(y.Length);
                }

                return order != 0 ? order : x.Request.DealId.CompareTo(y.Request.DealId);
            }
        }

        /// <summary>What a sell deal checks and changes.</summary>
        private struct Shop
        {
            public BlobAssetReference<ContentBlob> Content;
            public EconomyRules Economy;
            /// <summary>The containers read-only, for the checks.</summary>
            public ItemContainers Seen;
            public ItemContainers Containers;
            public ItemContainerRef Stash;
            public DynamicBuffer<BuybackEntry> Buyback;

            public bool CanSell(NativeArray<SellRequestLine> lines, out FixedString128Bytes reason)
            {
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
                        if (lines[i].Slot == lines[j].Slot)
                        {
                            reason = ShopRefusals.SlotTwice;
                            return false;
                        }
                    }
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    var slot = Seen.Get(Stash, line.Slot);
                    if (slot.IsEmpty || slot.IsLocked || slot.ItemId != line.ItemId || slot.Instance != line.Instance)
                    {
                        reason = ShopRefusals.SlotChanged;
                        return false;
                    }
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    int itemIndex = Content.Value.FindItem(lines[i].ItemId);
                    if (itemIndex < 0 || !Content.Value.Items[itemIndex].IsSellable)
                    {
                        reason = ShopRefusals.NotSellable;
                        return false;
                    }
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (line.Count < 1 || line.Count > Seen.Get(Stash, line.Slot).Count)
                    {
                        reason = ShopRefusals.InvalidCount;
                        return false;
                    }
                }

                return true;
            }

            /// <summary>Takes every line, in the list's order, after <see cref="CanSell"/> passed.</summary>
            public void Sell(NativeArray<SellRequestLine> lines, ref PlayerWallet wallet, ref BuybackList buybackList)
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    var slot = Containers.Get(Stash, line.Slot);
                    slot.Count -= line.Count;
                    Containers.Set(Stash, line.Slot, slot.Count > 0 ? slot : default);
                    long price = Economy.CalculateSellPrice(Content.Value.Items[Content.Value.FindItem(line.ItemId)].Price, line.Count);
                    wallet.Gold += price;
                    Buyback.Add(new BuybackEntry { SaleId = ++buybackList.LastSaleId, ItemId = line.ItemId, Count = line.Count, Instance = slot.Count == 0 ? slot.Instance : Entity.Null, Price = price });
                }
            }
        }
    }
}
