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
    /// One scroll enhancement attempt per request: a scroll of the item's rank and category, the item and the scroll in one
    /// place (both in the stash, or both one character's, its inventory and equipment, anywhere) and not a dead
    /// character's, both slots still holding what the request names (the item down to its instance, and the scroll), the
    /// item below its maximum level with a chance above 0. The scroll is used up and the roll follows
    /// EnhancementRules: success raises the level (a fresh item gets an instance at level 1, linked to its slot by
    /// AttachItemInstanceSystem); a failed stable scroll changes nothing else; a failed normal scroll destroys the item
    /// and puts its crystals into its character's inventory (stacking as any add), what doesn't fit and a stash item's
    /// into the stash. A scroll that can destroy the item is refused before the roll when the crystals would fit neither
    /// place, so they are never lost. A fresh item already enhanced earlier this tick is rejected, since its
    /// instance is still pending. Requests are applied in an order derived from their content.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(BuyItemSystem))]
    public partial struct EnhanceItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<EnhanceItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EnhancementRules>();
            state.RequireForUpdate<EconomyRules>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<SharedStash>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; stat and AI jobs read inventories and equipment.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var rules = SystemAPI.GetSingleton<EnhancementRules>();
            var economy = SystemAPI.GetSingleton<EconomyRules>();
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            ref var ids = ref SystemAPI.GetSingletonRW<PersistentIdAllocator>().ValueRW;
            var stashes = SystemAPI.GetComponentLookup<SharedStash>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            // The checks read the containers read-only, so a refused attempt leaves their change versions as they were.
            var seen = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(true), SystemAPI.GetBufferLookup<EquipmentSlot>(true), stashes, members, groups);
            var containers = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(), SystemAPI.GetBufferLookup<EquipmentSlot>(), stashes, members, groups);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var enhancements = SystemAPI.GetComponentLookup<Enhancement>();
            var statsChanged = SystemAPI.GetComponentLookup<PermanentStatsChanged>();
            var stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory };
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var instances = new ItemInstanceFactory(commands);
            var pending = new NativeList<PendingItemInstance>(Allocator.Temp);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var container = request.Container;
                var scrollContainer = request.ScrollContainer;
                if (!seen.Exists(container) || !seen.Exists(scrollContainer))
                {
                    rejections.Reject("Item container does not exist.");
                    continue;
                }

                if (seen.IsFallen(container.Owner, fallen) || seen.IsFallen(scrollContainer.Owner, fallen))
                {
                    rejections.Reject(ItemRefusals.DeadCharacter);
                    continue;
                }

                if (IsStashOutOfReach(seen, container, scrollContainer) || IsStashOutOfReach(seen, scrollContainer, container))
                {
                    rejections.Reject("The stash is only reachable in the hub.");
                    continue;
                }

                if (container.Owner != scrollContainer.Owner)
                {
                    rejections.Reject("The item and the scroll must be in one place.");
                    continue;
                }

                var stack = seen.Get(container, request.Slot);
                if (stack.IsEmpty)
                {
                    rejections.Reject("No item in this slot.");
                    continue;
                }

                var scroll = seen.Get(scrollContainer, request.ScrollSlot);
                if (stack.ItemId != request.ItemId || stack.Instance != request.Instance || scroll.ItemId != request.ScrollItemId)
                {
                    rejections.Reject("The slot no longer holds that item.");
                    continue;
                }

                int itemIndex = content.Value.FindItem(stack.ItemId);
                if (itemIndex < 0 || content.Value.Items[itemIndex].MaxEnhancementLevel <= 0)
                {
                    rejections.Reject("This item can't be enhanced.");
                    continue;
                }

                ref var item = ref content.Value.Items[itemIndex];
                if (stack.Instance == Entity.Null && IsPending(pending, container, request.Slot))
                {
                    rejections.Reject("This item is already being enhanced.");
                    continue;
                }

                int level = enhancements.TryGetComponent(stack.Instance, out var enhancement) ? enhancement.Level : 0;
                if (level >= item.MaxEnhancementLevel)
                {
                    rejections.Reject(ItemRefusals.MaxLevel);
                    continue;
                }

                // A certain failure would only burn the scroll (and the item, with a normal one).
                int chance = rules.CalculateSuccessChancePermille(level);
                if (chance <= 0)
                {
                    rejections.Reject(ItemRefusals.NoChance);
                    continue;
                }

                int scrollIndex = scroll.IsEmpty ? -1 : content.Value.FindItem(scroll.ItemId);
                if (scrollIndex < 0
                    || content.Value.Items[scrollIndex].Kind != ItemKind.Scroll
                    || !default(EquipmentFit).IsScrollFor(content.Value.Items[scrollIndex].Rank, content.Value.Items[scrollIndex].ScrollCategory, item.Rank, item.Equipment))
                {
                    rejections.Reject(ItemRefusals.WrongScroll);
                    continue;
                }

                var scrollType = content.Value.Items[scrollIndex].ScrollType;
                int crystals = economy.CalculateCrystalYield(item.Price);
                bool isBreakable = scrollType != ScrollType.Stable && chance < SimRandom.CertainPermille;
                if (isBreakable && crystals > CalculateCrystalRoom(seen, container, scroll.Count == 1, stash, economy.CrystalItemId, content))
                {
                    rejections.Reject(ItemRefusals.StashFull);
                    continue;
                }

                // A stash item's: made before the scroll and the item leave the stash, so their slots count as room also over
                // its capacity. A character's attempt takes the stash for writing only when crystals go there.
                bool isStashItem = seen.IsStash(container);
                var stashInventory = isStashItem ? containers.GetInventory(stash, content) : default;
                scroll.Count--;
                containers.Set(scrollContainer, request.ScrollSlot, scroll.Count > 0 ? scroll : default);

                var outcome = EnhanceOutcome.Succeeded;
                int bagCrystals = 0;
                int stashCrystals = 0;
                if (random.RollPermille(chance))
                {
                    level++;
                    if (stack.Instance == Entity.Null)
                    {
                        var instance = instances.Create(stack.ItemId, ids.Allocate(), level);
                        var link = new PendingItemInstance { Container = container, Slot = request.Slot };
                        commands.AddComponent(instance, link);
                        pending.Add(link);
                    }
                    else if (enhancements.HasComponent(stack.Instance))
                    {
                        enhancements[stack.Instance] = new Enhancement { Level = level };
                    }
                    else
                    {
                        commands.AddComponent(stack.Instance, new Enhancement { Level = level });
                    }
                }
                else if (scrollType == ScrollType.Stable)
                {
                    outcome = EnhanceOutcome.Failed;
                }
                else
                {
                    outcome = EnhanceOutcome.Destroyed;
                    containers.Set(container, request.Slot, default);
                    if (stack.Instance != Entity.Null)
                    {
                        commands.DestroyEntity(stack.Instance);
                    }

                    // A character's item breaks into its own bag, what doesn't fit into the stash; the stash's into the stash.
                    if (crystals > 0 && !isStashItem)
                    {
                        var bag = new ItemContainerRef { Owner = container.Owner, Kind = ContainerKind.Inventory };
                        bagCrystals = containers.GetInventory(bag, content).TryAdd(economy.CrystalItemId, crystals);
                    }

                    if (crystals > bagCrystals)
                    {
                        if (!isStashItem)
                        {
                            stashInventory = containers.GetInventory(stash, content);
                        }

                        stashCrystals = stashInventory.TryAdd(economy.CrystalItemId, crystals - bagCrystals);
                    }
                }

                if (outcome != EnhanceOutcome.Failed && container.Kind == ContainerKind.Equipment && statsChanged.HasComponent(container.Owner))
                {
                    statsChanged.SetComponentEnabled(container.Owner, true);
                }

                var message = commands.CreateEntity();
                commands.AddComponent(message, new ItemEnhancedEvent { Container = container, Slot = request.Slot, ItemId = stack.ItemId, Level = level, Outcome = outcome, BagCrystalCount = bagCrystals, StashCrystalCount = stashCrystals });
                commands.AddComponent<SimEvent>(message);
            }

            pending.Dispose();
            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// How many crystals of a broken item find room in its character's bag and the stash, or in the stash for a stash
        /// item, with the slots the item and a last scroll leave (both lie in that one place).
        /// </summary>
        private long CalculateCrystalRoom(in ItemContainers containers, in ItemContainerRef container, bool isLastScroll, in ItemContainerRef stash, ContentId crystalId, BlobAssetReference<ContentBlob> content)
        {
            int freedSlots = (container.Kind == ContainerKind.Inventory ? 1 : 0) + (isLastScroll ? 1 : 0);
            var stashInventory = containers.GetInventory(stash, content);
            if (containers.IsStash(container))
            {
                return stashInventory.CalculateCapacity(crystalId, freedSlots);
            }

            var bag = new ItemContainerRef { Owner = container.Owner, Kind = ContainerKind.Inventory };
            return (long)containers.GetInventory(bag, content).CalculateCapacity(crystalId, freedSlots) + stashInventory.CalculateCapacity(crystalId);
        }

        /// <summary>Whether the container is the stash and the other one's owner can't reach it.</summary>
        private bool IsStashOutOfReach(in ItemContainers containers, in ItemContainerRef container, in ItemContainerRef other)
        {
            return containers.IsStash(container) && !containers.IsReachable(container, other.Owner);
        }

        private bool IsPending(NativeList<PendingItemInstance> pending, in ItemContainerRef container, int slot)
        {
            for (int i = 0; i < pending.Length; i++)
            {
                if (pending[i].Container.Equals(container) && pending[i].Slot == slot)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<EnhanceItemRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    OwnerId = persistentIds.HasComponent(request.Container.Owner) ? persistentIds[request.Container.Owner].Value : 0,
                    ScrollOwnerId = persistentIds.HasComponent(request.ScrollContainer.Owner) ? persistentIds[request.ScrollContainer.Owner].Value : 0,
                    InstanceId = persistentIds.HasComponent(request.Instance) ? persistentIds[request.Instance].Value : 0,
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
            public ulong ScrollOwnerId;
            public ulong InstanceId;
            public EnhanceItemRequest Request;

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
                    order = ScrollOwnerId.CompareTo(other.ScrollOwnerId);
                }

                if (order == 0)
                {
                    order = ((int)Request.ScrollContainer.Kind).CompareTo((int)other.Request.ScrollContainer.Kind);
                }

                if (order == 0)
                {
                    order = Request.ScrollSlot.CompareTo(other.Request.ScrollSlot);
                }

                if (order == 0)
                {
                    order = Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
                }

                if (order == 0)
                {
                    order = InstanceId.CompareTo(other.InstanceId);
                }

                return order != 0 ? order : Request.ScrollItemId.Value.CompareTo(other.Request.ScrollItemId.Value);
            }
        }
    }
}
