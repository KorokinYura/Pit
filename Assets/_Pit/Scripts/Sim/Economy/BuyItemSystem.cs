using System.Collections.Generic;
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
    /// Buys a deal's goods from a shop into an inventory in the hub (a character's or the stash), all lines or none, for
    /// the sum of EconomyRules.CalculateBuyPrice per line, taken once. Refused with one reason, the first that fails: an
    /// empty list, a good the shop doesn't sell, a count below 1, a target that is not a living owner's inventory in the
    /// hub, too little gold, too little room (every line is added, and the target's slots are restored when one didn't
    /// fit). Each deal's answer goes to ShopDealAnswers.Buy. Deals are applied in an order derived from their content, each
    /// seeing what the earlier ones of the tick took.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SellItemSystem))]
    public partial struct BuyItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<BuyRequest, BuyRequestLine>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<PlayerWallet>();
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
                Economy = SystemAPI.GetSingleton<EconomyRules>(),
                Inventories = inventories,
                Containers = new ItemContainers(
                    inventories,
                    SystemAPI.GetBufferLookup<EquipmentSlot>(true),
                    SystemAPI.GetComponentLookup<SharedStash>(true),
                    SystemAPI.GetComponentLookup<GroupMember>(true),
                    SystemAPI.GetComponentLookup<Group>(true)),
                Fallen = SystemAPI.GetComponentLookup<Fallen>(true),
            };
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            ref var answers = ref SystemAPI.GetSingletonRW<ShopDealAnswers>().ValueRW;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            // In an order that depends only on their content, never on entity indices (guidelines 4.2).
            var deals = new DealLines<BuyRequest, BuyRequestLine>(_requests, SystemAPI.GetBufferLookup<BuyRequestLine>(true), Allocator.Temp);
            deals.Sort(new DealOrder { Lines = deals.Lines.AsArray(), PersistentIds = SystemAPI.GetComponentLookup<PersistentId>(true) });
            for (int i = 0; i < deals.Deals.Length; i++)
            {
                var deal = deals.Deals[i];
                if (shop.TryBuy(deal.Request, deals.LinesOf(deal), ref wallet, out var reason))
                {
                    answers.Buy.Done(deal.Request.DealId);
                }
                else
                {
                    answers.Buy.Refuse(deal.Request.DealId, reason);
                    rejections.Reject(reason);
                }
            }

            deals.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// By the target owner's PersistentId, the target kind, the shop, then the lines in turn (item, count; a list that is
        /// the start of another first), the deal id last.
        /// </summary>
        private struct DealOrder : IComparer<Deal<BuyRequest>>
        {
            public NativeArray<BuyRequestLine> Lines;
            [ReadOnly] public ComponentLookup<PersistentId> PersistentIds;

            public int Compare(Deal<BuyRequest> x, Deal<BuyRequest> y)
            {
                int order = OwnerId(x).CompareTo(OwnerId(y));
                if (order == 0)
                {
                    order = ((int)x.Request.Target.Kind).CompareTo((int)y.Request.Target.Kind);
                }

                if (order == 0)
                {
                    order = x.Request.ShopId.Value.CompareTo(y.Request.ShopId.Value);
                }

                for (int i = 0; order == 0 && i < x.Length && i < y.Length; i++)
                {
                    var a = Lines[x.Start + i];
                    var b = Lines[y.Start + i];
                    order = a.ItemId.Value.CompareTo(b.ItemId.Value);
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

            /// <summary>The target owner's PersistentId; 0 for the stash, which has none.</summary>
            private ulong OwnerId(in Deal<BuyRequest> deal)
            {
                var owner = deal.Request.Target.Owner;
                return PersistentIds.HasComponent(owner) ? PersistentIds[owner].Value : 0;
            }
        }

        /// <summary>What a buy deal checks and changes.</summary>
        private struct Shop
        {
            public BlobAssetReference<ContentBlob> Content;
            public EconomyRules Economy;
            public BufferLookup<InventorySlot> Inventories;
            public ItemContainers Containers;
            public ComponentLookup<Fallen> Fallen;

            public bool TryBuy(in BuyRequest request, NativeArray<BuyRequestLine> lines, ref PlayerWallet wallet, out FixedString128Bytes reason)
            {
                if (!TryPrice(request, lines, out long total, out reason))
                {
                    return false;
                }

                var target = request.Target;
                if (target.Kind != ContainerKind.Inventory || !Containers.Exists(target) || !Containers.TakesHubActions(target, Fallen))
                {
                    reason = ShopRefusals.NotIntoHubInventory;
                    return false;
                }

                if (wallet.Gold < total)
                {
                    reason = ShopRefusals.NoGold;
                    return false;
                }

                // The target is taken for writing only now, so a refused deal leaves its change version as it was. Back up
                // and restore (guidelines 4.2): every line is added, and the slots go back when one didn't fit.
                var slots = Inventories[target.Owner];
                var backup = slots.ToNativeArray(Allocator.Temp);
                var inventory = Containers.GetInventory(target, Content);
                bool fits = true;
                for (int i = 0; i < lines.Length && fits; i++)
                {
                    fits = inventory.TryAdd(lines[i].ItemId, lines[i].Count) == lines[i].Count;
                }

                if (!fits)
                {
                    slots.CopyFrom(backup);
                }

                backup.Dispose();
                if (!fits)
                {
                    reason = ShopRefusals.NoRoom;
                    return false;
                }

                wallet.Gold -= total;
                return true;
            }

            /// <summary>The deal's total, the sum of its lines' prices, once every line names a good of the shop and a count.</summary>
            private bool TryPrice(in BuyRequest request, NativeArray<BuyRequestLine> lines, out long total, out FixedString128Bytes reason)
            {
                total = 0;
                reason = default;
                if (lines.Length == 0)
                {
                    reason = ShopRefusals.Empty;
                    return false;
                }

                int shopIndex = Content.Value.FindShop(request.ShopId);
                for (int i = 0; i < lines.Length; i++)
                {
                    var itemId = lines[i].ItemId;
                    if (shopIndex < 0 || Content.Value.FindItem(itemId) < 0 || !Content.Value.Shops[shopIndex].Sells(itemId))
                    {
                        reason = ShopRefusals.NotSoldHere;
                        return false;
                    }
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Count < 1)
                    {
                        reason = ShopRefusals.InvalidCount;
                        return false;
                    }

                    total += Economy.CalculateBuyPrice(Content.Value.Items[Content.Value.FindItem(lines[i].ItemId)].Price, lines[i].Count);
                }

                return true;
            }
        }
    }
}
