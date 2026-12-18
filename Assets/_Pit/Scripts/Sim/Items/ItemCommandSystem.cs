using System;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Moves items between inventories, equipment and the stash. An item may enter another owner's container while that
    /// container is in the hub (the stash always is); out in a location it may enter only another character's inventory,
    /// from a living character's inventory or equipment near it there (HandOverRule, read in the tick the move is applied),
    /// never from the stash. Moving into an inventory slot fills it or merges the same
    /// stackable item; onto another item it swaps inside one container, while from another container (also from
    /// equipment) the item, or what doesn't merge, just goes into the target inventory's free room. A move that would fill
    /// more of the stash's slots than it may (InventoryEditor's limit) is refused, also onto a named empty slot or as a
    /// split inside it. Only a character's own inventory or equipment
    /// can equip it: the whole stack moves and displaces what the slot holds (and the other hand when two-handed rules
    /// demand it) back into the source container. A move that can't be completed, or that would break the hands
    /// (EquipmentFit.AreHandsValid: a two-handed weapon next to an off-hand item, or a weapon in the off hand of a
    /// character that knows no dual-wield skill), is rejected and leaves every container as it was. Changed equipment
    /// flags the owner's permanent stats. A fallen character takes no orders: any move from or to its containers is
    /// rejected (only the unload, UnloadInventorySystem, moves its items).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ManualCommandSystem))]
    public partial struct ItemCommandSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<MoveItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<SimConfig>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; stat and AI jobs read inventories and equipment.
            state.CompleteDependency();
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>();
            var mover = new ItemMover
            {
                Containers = new ItemContainers(
                    inventories,
                    equipment,
                    SystemAPI.GetComponentLookup<SharedStash>(true),
                    SystemAPI.GetComponentLookup<GroupMember>(true),
                    SystemAPI.GetComponentLookup<Group>(true)),
                Fallen = SystemAPI.GetComponentLookup<Fallen>(true),
                Living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager),
                Transforms = SystemAPI.GetComponentLookup<LocalTransform>(true),
                Radii = SystemAPI.GetComponentLookup<BodyRadius>(true),
                HandOverRule = new HandOverRule(SystemAPI.GetSingleton<SimConfig>()),
                Inventories = inventories,
                Equipment = equipment,
                StatsChanged = SystemAPI.GetComponentLookup<PermanentStatsChanged>(),
                KnownSkills = SystemAPI.GetBufferLookup<KnownSkill>(true),
                Content = SystemAPI.GetSingleton<ContentDatabase>().Blob,
            };
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                if (!mover.TryMove(requests[i].Request, out var reason))
                {
                    rejections.Reject(reason);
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
            var requests = _requests.ToComponentDataArray<MoveItemRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    FromOwnerId = persistentIds.HasComponent(request.From.Owner) ? persistentIds[request.From.Owner].Value : 0,
                    ToOwnerId = persistentIds.HasComponent(request.To.Owner) ? persistentIds[request.To.Owner].Value : 0,
                    Request = request,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong FromOwnerId;
            public ulong ToOwnerId;
            public MoveItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = FromOwnerId.CompareTo(other.FromOwnerId);
                if (order == 0)
                {
                    order = ((int)Request.From.Kind).CompareTo((int)other.Request.From.Kind);
                }

                if (order == 0)
                {
                    order = Request.FromSlot.CompareTo(other.Request.FromSlot);
                }

                if (order == 0)
                {
                    order = ToOwnerId.CompareTo(other.ToOwnerId);
                }

                if (order == 0)
                {
                    order = ((int)Request.To.Kind).CompareTo((int)other.Request.To.Kind);
                }

                if (order == 0)
                {
                    order = Request.ToSlot.CompareTo(other.Request.ToSlot);
                }

                if (order == 0)
                {
                    order = Request.Count.CompareTo(other.Request.Count);
                }

                return order != 0 ? order : Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
            }
        }

        /// <summary>Applies one move; on failure both containers are restored from a backup taken before any change.</summary>
        private struct ItemMover
        {
            public ItemContainers Containers;
            public ComponentLookup<Fallen> Fallen;
            public LivingUnits Living;
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public HandOverRule HandOverRule;
            public BufferLookup<InventorySlot> Inventories;
            public BufferLookup<EquipmentSlot> Equipment;
            public ComponentLookup<PermanentStatsChanged> StatsChanged;
            public BufferLookup<KnownSkill> KnownSkills;
            public BlobAssetReference<ContentBlob> Content;

            public bool TryMove(in MoveItemRequest request, out FixedString128Bytes reason)
            {
                reason = default;
                var from = request.From;
                var to = request.To;
                if (!Containers.Exists(from) || !Containers.Exists(to))
                {
                    reason = "Item container does not exist.";
                    return false;
                }

                if (Containers.IsFallen(from.Owner, Fallen) || Containers.IsFallen(to.Owner, Fallen))
                {
                    reason = ItemRefusals.DeadCharacter;
                    return false;
                }

                var stack = Containers.Get(from, request.FromSlot);
                if (request.FromSlot >= Containers.SlotCount(from) || stack.IsEmpty)
                {
                    reason = "Nothing to move in that slot.";
                    return false;
                }

                if (stack.ItemId != request.ItemId)
                {
                    reason = "The slot no longer holds that item.";
                    return false;
                }

                int count = request.Count == 0 ? stack.Count : request.Count;
                if (count < 1 || count > stack.Count)
                {
                    reason = "Invalid item count.";
                    return false;
                }

                if (request.ToSlot < -1)
                {
                    reason = "The item does not fit that slot.";
                    return false;
                }

                if (from.Owner != to.Owner && !Containers.IsInHub(to) && !MayHandOver(from, to, out reason))
                {
                    return false;
                }

                if (from.Equals(to) && (request.ToSlot == -1 || request.ToSlot == request.FromSlot))
                {
                    return true;
                }

                var fromBackup = Backup(from);
                var toBackup = Backup(to);
                bool isToStash = Containers.IsStash(to);
                var stash = isToStash ? Containers.GetInventory(to, Content) : default;
                bool isMoved = TryApply(request, stack, count, out reason);
                // Writes to a named slot don't keep to the stash's limit by themselves.
                if (isMoved && isToStash && stash.IsOverLimit)
                {
                    reason = ItemRefusals.StashFull;
                    isMoved = false;
                }

                // Displaced items return to the source by slot fit alone, which can't see the other hand.
                if (isMoved && (!AreHandsValid(from, true) || !AreHandsValid(to, true)))
                {
                    reason = "A two-handed weapon needs a free off hand.";
                    isMoved = false;
                }
                else if (isMoved && (!IsOffHandAllowed(from) || !IsOffHandAllowed(to)))
                {
                    reason = ItemRefusals.OffHandWeapon;
                    isMoved = false;
                }

                if (isMoved)
                {
                    FlagStatsChanged(from);
                    FlagStatsChanged(to);
                }
                else
                {
                    Restore(toBackup);
                    Restore(fromBackup);
                }

                fromBackup.Dispose();
                toBackup.Dispose();
                return isMoved;
            }

            /// <summary>Out in a location: never from the stash, else as HandOverRule says for the bodies as they stand now.</summary>
            private bool MayHandOver(in ItemContainerRef from, in ItemContainerRef to, out FixedString128Bytes reason)
            {
                reason = ItemRefusals.NotHere;
                if (Containers.IsStash(from))
                {
                    return false;
                }

                // A giver that is no unit (a character in the hub) is not alive there.
                bool isTogether = Living.IsAliveInLocationOf(from.Owner, to.Owner) && Living.IsAliveInLocationOf(to.Owner, from.Owner);
                var giver = isTogether ? Body(from.Owner) : default;
                var taker = isTogether ? Body(to.Owner) : default;
                var handOver = HandOverRule.Check(from.Kind, to.Kind, isTogether, giver, taker);
                if (handOver == HandOver.Allowed)
                {
                    reason = default;
                    return true;
                }

                if (handOver == HandOver.TooFar)
                {
                    reason = ItemRefusals.TooFar;
                }

                return false;
            }

            private UnitBody Body(Entity unit)
            {
                return new UnitBody(Transforms[unit].Position.xy, Radii[unit].Value);
            }

            private bool TryApply(in MoveItemRequest request, in ItemStack stack, int count, out FixedString128Bytes reason)
            {
                reason = default;
                if (request.To.Kind == ContainerKind.Equipment)
                {
                    if (request.From.Owner != request.To.Owner)
                    {
                        reason = "Only the character's own items can be equipped.";
                        return false;
                    }

                    int slot = request.ToSlot >= 0 ? request.ToSlot : FindEquipmentSlot(request.To, stack);
                    if (slot < 0)
                    {
                        reason = "No equipment slot fits the item.";
                        return false;
                    }

                    return TryEquip(request.From, request.FromSlot, stack, request.To, slot, out reason);
                }

                return request.ToSlot < 0
                    ? TryStoreAnywhere(request.From, request.FromSlot, stack, count, request.To, out reason)
                    : TryStore(request, stack, count, out reason);
            }

            /// <summary>
            /// Puts the whole stack into an equipment slot. Displaced: the slot's item, the off-hand item for a two-handed
            /// weapon in the main hand, and a two-handed main-hand weapon for anything in the off hand. The first displaced
            /// item takes the source slot if it fits there; the rest go anywhere into the source container, which belongs
            /// to the same character.
            /// </summary>
            private bool TryEquip(in ItemContainerRef from, int fromSlot, in ItemStack stack, in ItemContainerRef to, int toSlot, out FixedString128Bytes reason)
            {
                reason = default;
                if (!Containers.Accepts(to, toSlot, stack, Content))
                {
                    reason = "The item does not fit that slot.";
                    return false;
                }

                bool isSameContainer = from.Equals(to);
                var displacedSlots = new FixedList32Bytes<int>();
                if (!Containers.Get(to, toSlot).IsEmpty)
                {
                    displacedSlots.Add(toSlot);
                }

                var kind = Equipment[to.Owner][toSlot].Kind;
                if (kind == EquipmentSlotKind.MainHand && TypeOf(stack.ItemId) == EquipmentType.TwoHandedWeapon)
                {
                    AddDisplaced(ref displacedSlots, to, FindSlot(to, EquipmentSlotKind.OffHand), isSameContainer ? fromSlot : -1, false);
                }
                else if (kind == EquipmentSlotKind.OffHand)
                {
                    AddDisplaced(ref displacedSlots, to, FindSlot(to, EquipmentSlotKind.MainHand), isSameContainer ? fromSlot : -1, true);
                }

                var displaced = new FixedList128Bytes<ItemStack>();
                for (int i = 0; i < displacedSlots.Length; i++)
                {
                    displaced.Add(Containers.Get(to, displacedSlots[i]));
                    Containers.Set(to, displacedSlots[i], default);
                }

                Containers.Set(to, toSlot, stack);
                int first = 0;
                if (displaced.Length > 0 && Containers.Accepts(from, fromSlot, displaced[0], Content))
                {
                    Containers.Set(from, fromSlot, displaced[0]);
                    first = 1;
                }
                else
                {
                    Containers.Set(from, fromSlot, default);
                }

                for (int i = first; i < displaced.Length; i++)
                {
                    if (!TryPlaceAnywhere(from, displaced[i]))
                    {
                        reason = "No room for the replaced items.";
                        return false;
                    }
                }

                return true;
            }

            /// <summary>
            /// Moves into a chosen inventory slot: fill an empty one or merge the same stackable item. Onto another item it
            /// swaps inside one container; from another container the item goes into the target's free room instead.
            /// </summary>
            private bool TryStore(in MoveItemRequest request, in ItemStack stack, int count, out FixedString128Bytes reason)
            {
                reason = default;
                var from = request.From;
                var to = request.To;
                int toSlot = request.ToSlot;
                var moving = stack;
                moving.Count = count;
                if (toSlot >= Containers.SlotCount(to) && Containers.IsFullStash(to))
                {
                    reason = ItemRefusals.StashFull;
                    return false;
                }

                if (toSlot >= Containers.SlotCount(to) || !Containers.Accepts(to, toSlot, moving, Content))
                {
                    reason = "The item does not fit that slot.";
                    return false;
                }

                var target = Containers.Get(to, toSlot);
                if (target.IsEmpty)
                {
                    Containers.Set(to, toSlot, moving);
                    TakeFrom(from, request.FromSlot, stack, count);
                    return true;
                }

                if (target.ItemId == stack.ItemId && target.Instance == Entity.Null && stack.Instance == Entity.Null && MaxStackOf(stack.ItemId) > 1)
                {
                    int added = math.max(0, math.min(count, MaxStackOf(stack.ItemId) - target.Count));
                    if (added > 0)
                    {
                        target.Count += added;
                        Containers.Set(to, toSlot, target);
                    }

                    // Inside one container the rest stays put; from another one it goes into the target's free room.
                    if (!from.Equals(to) && added < count)
                    {
                        added += Containers.GetInventory(to, Content).TryAdd(stack.ItemId, count - added, stack.IsLocked);
                        if (added == 0)
                        {
                            reason = NoRoomReason(to, stack.ItemId);
                            return false;
                        }
                    }

                    if (added > 0)
                    {
                        TakeFrom(from, request.FromSlot, stack, added);
                    }

                    return true;
                }

                if (!from.Equals(to))
                {
                    return TryStoreAnywhere(from, request.FromSlot, stack, count, to, out reason);
                }

                if (count != stack.Count)
                {
                    reason = "Only a whole stack can be swapped.";
                    return false;
                }

                Containers.Set(to, toSlot, stack);
                Containers.Set(from, request.FromSlot, target);
                return true;
            }

            /// <summary>Moves into any room of an inventory: stackables partly if needed, others whole into an empty slot.</summary>
            private bool TryStoreAnywhere(in ItemContainerRef from, int fromSlot, in ItemStack stack, int count, in ItemContainerRef to, out FixedString128Bytes reason)
            {
                reason = default;
                int maxStack = MaxStackOf(stack.ItemId);
                var inventory = Containers.GetInventory(to, Content);
                int added;
                if (stack.Instance != Entity.Null || maxStack == 1)
                {
                    if (count != stack.Count)
                    {
                        reason = "Invalid item count.";
                        return false;
                    }

                    added = inventory.TryPlace(stack) ? count : 0;
                }
                else
                {
                    added = inventory.TryAdd(stack.ItemId, count, stack.IsLocked);
                }

                if (added == 0)
                {
                    reason = NoRoomReason(to, stack.ItemId);
                    return false;
                }

                TakeFrom(from, fromSlot, stack, added);
                return true;
            }

            /// <summary>Why nothing of an item went into an inventory; an item missing from content never fits, however much room there is.</summary>
            private FixedString128Bytes NoRoomReason(in ItemContainerRef to, ContentId itemId)
            {
                FixedString128Bytes reason = "No room for the item.";
                if (Containers.IsStash(to) && MaxStackOf(itemId) > 0)
                {
                    reason = ItemRefusals.StashFull;
                }

                return reason;
            }

            /// <summary>
            /// The main hand for a one-handed weapon while that hand holds a two-handed one; else the first empty slot the
            /// item fits, else the first slot it fits, else -1. The off hand is never picked for a one-handed weapon of a
            /// character that may not dual wield, so it takes the main hand.
            /// </summary>
            private int FindEquipmentSlot(in ItemContainerRef container, in ItemStack stack)
            {
                var type = TypeOf(stack.ItemId);
                int mainHand = FindSlot(container, EquipmentSlotKind.MainHand);
                if (mainHand >= 0
                    && type == EquipmentType.OneHandedWeapon
                    && TypeOf(Containers.Get(container, mainHand).ItemId) == EquipmentType.TwoHandedWeapon)
                {
                    return mainHand;
                }

                var fit = default(EquipmentFit);
                bool mayTakeOffHand = fit.AreHandsValid(EquipmentType.None, type, MayDualWield(container.Owner));
                int offHand = mayTakeOffHand ? -1 : FindSlot(container, EquipmentSlotKind.OffHand);
                int fitting = -1;
                int count = Containers.SlotCount(container);
                for (int slot = 0; slot < count; slot++)
                {
                    if (!Containers.Accepts(container, slot, stack, Content) || slot == offHand)
                    {
                        continue;
                    }

                    if (Containers.Get(container, slot).IsEmpty)
                    {
                        return slot;
                    }

                    if (fitting < 0)
                    {
                        fitting = slot;
                    }
                }

                return fitting;
            }

            private bool TryPlaceAnywhere(in ItemContainerRef container, in ItemStack stack)
            {
                if (container.Kind == ContainerKind.Inventory)
                {
                    return Containers.GetInventory(container, Content).TryPlace(stack);
                }

                int count = Containers.SlotCount(container);
                for (int slot = 0; slot < count; slot++)
                {
                    if (Containers.Get(container, slot).IsEmpty && Containers.Accepts(container, slot, stack, Content))
                    {
                        Containers.Set(container, slot, stack);
                        return true;
                    }
                }

                return false;
            }

            /// <summary>
            /// Adds a hand slot to the displaced ones when it holds an item (only a two-handed weapon when
            /// <paramref name="onlyTwoHanded"/>), unless it is the moving item's own slot.
            /// </summary>
            private void AddDisplaced(ref FixedList32Bytes<int> displacedSlots, in ItemContainerRef container, int slot, int movingSlot, bool onlyTwoHanded)
            {
                if (slot < 0 || slot == movingSlot)
                {
                    return;
                }

                var held = Containers.Get(container, slot);
                if (held.IsEmpty || (onlyTwoHanded && TypeOf(held.ItemId) != EquipmentType.TwoHandedWeapon))
                {
                    return;
                }

                displacedSlots.Add(slot);
            }

            private void TakeFrom(in ItemContainerRef container, int slot, in ItemStack stack, int count)
            {
                var rest = stack;
                rest.Count -= count;
                Containers.Set(container, slot, rest.Count > 0 ? rest : default);
            }

            private int FindSlot(in ItemContainerRef container, EquipmentSlotKind kind)
            {
                var slots = Equipment[container.Owner];
                for (int slot = 0; slot < slots.Length; slot++)
                {
                    if (slots[slot].Kind == kind)
                    {
                        return slot;
                    }
                }

                return -1;
            }

            private EquipmentType TypeOf(ContentId itemId)
            {
                int index = Content.Value.FindItem(itemId);
                return index < 0 ? EquipmentType.None : Content.Value.Items[index].Equipment;
            }

            private int MaxStackOf(ContentId itemId)
            {
                int index = Content.Value.FindItem(itemId);
                return index < 0 ? 0 : Content.Value.Items[index].MaxStack;
            }

            /// <summary>The hands of an equipment container as EquipmentFit.AreHandsValid has them; any other container has none.</summary>
            private bool AreHandsValid(in ItemContainerRef container, bool mayDualWield)
            {
                if (container.Kind != ContainerKind.Equipment)
                {
                    return true;
                }

                int mainHand = FindSlot(container, EquipmentSlotKind.MainHand);
                int offHand = FindSlot(container, EquipmentSlotKind.OffHand);
                return mainHand < 0 || offHand < 0
                    || default(EquipmentFit).AreHandsValid(TypeOf(Containers.Get(container, mainHand).ItemId), TypeOf(Containers.Get(container, offHand).ItemId), mayDualWield);
            }

            /// <summary>Whether an equipment container's off hand holds no one-handed weapon its character may not dual wield; any other container's does.</summary>
            private bool IsOffHandAllowed(in ItemContainerRef container)
            {
                return container.Kind != ContainerKind.Equipment || AreHandsValid(container, MayDualWield(container.Owner));
            }

            /// <summary>Whether a character knows a skill that lets a one-handed weapon into the off hand.</summary>
            private bool MayDualWield(Entity character)
            {
                return KnownSkills.TryGetBuffer(character, out var known) && default(EquipmentFit).AllowsDualWield(ref Content.Value, known);
            }

            private void FlagStatsChanged(in ItemContainerRef container)
            {
                if (container.Kind == ContainerKind.Equipment && StatsChanged.HasComponent(container.Owner))
                {
                    StatsChanged.SetComponentEnabled(container.Owner, true);
                }
            }

            private ContainerBackup Backup(in ItemContainerRef container)
            {
                var backup = new ContainerBackup { Container = container };
                if (container.Kind == ContainerKind.Equipment)
                {
                    backup.Equipment = Equipment[container.Owner].ToNativeArray(Allocator.Temp);
                }
                else
                {
                    backup.Inventory = Inventories[container.Owner].ToNativeArray(Allocator.Temp);
                }

                return backup;
            }

            private void Restore(in ContainerBackup backup)
            {
                if (backup.Container.Kind == ContainerKind.Equipment)
                {
                    Equipment[backup.Container.Owner].CopyFrom(backup.Equipment);
                }
                else
                {
                    Inventories[backup.Container.Owner].CopyFrom(backup.Inventory);
                }
            }
        }

        private struct ContainerBackup
        {
            public ItemContainerRef Container;
            public NativeArray<InventorySlot> Inventory;
            public NativeArray<EquipmentSlot> Equipment;

            public void Dispose()
            {
                if (Inventory.IsCreated)
                {
                    Inventory.Dispose();
                }

                if (Equipment.IsCreated)
                {
                    Equipment.Dispose();
                }
            }
        }
    }
}
