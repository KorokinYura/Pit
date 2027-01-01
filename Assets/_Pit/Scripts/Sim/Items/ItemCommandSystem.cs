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
    /// (EquipmentFit.AreHandsValid: a two-handed weapon next to an off-hand item, or a weapon in the off hand, without
    /// the known skill that allows it), is rejected and leaves every container as it was. Changed equipment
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
            var seenInventories = SystemAPI.GetBufferLookup<InventorySlot>(true);
            var seenEquipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>();
            var stashes = SystemAPI.GetComponentLookup<SharedStash>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var mover = new ItemMover
            {
                Seen = new ItemContainers(seenInventories, seenEquipment, stashes, members, groups),
                Containers = new ItemContainers(inventories, equipment, stashes, members, groups),
                Fallen = SystemAPI.GetComponentLookup<Fallen>(true),
                Living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager),
                Transforms = SystemAPI.GetComponentLookup<LocalTransform>(true),
                Radii = SystemAPI.GetComponentLookup<BodyRadius>(true),
                HandOverRule = new HandOverRule(SystemAPI.GetSingleton<SimConfig>()),
                SeenInventories = seenInventories,
                SeenEquipment = seenEquipment,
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

        /// <summary>
        /// Applies one move; on failure after a write both containers are restored from a backup taken before any change.
        /// Everything is read through the read-only lookups, so a move refused before its first write leaves the
        /// containers' change versions as they were (requests.md).
        /// </summary>
        private struct ItemMover
        {
            private const string NoRoomForDisplaced = "No room for the replaced items.";

            /// <summary>The containers read-only, for every read.</summary>
            public ItemContainers Seen;
            /// <summary>The containers read-write, only through Write and Edit.</summary>
            public ItemContainers Containers;
            public ComponentLookup<Fallen> Fallen;
            public LivingUnits Living;
            public ComponentLookup<LocalTransform> Transforms;
            public ComponentLookup<BodyRadius> Radii;
            public HandOverRule HandOverRule;
            public BufferLookup<InventorySlot> SeenInventories;
            public BufferLookup<EquipmentSlot> SeenEquipment;
            public BufferLookup<InventorySlot> Inventories;
            public BufferLookup<EquipmentSlot> Equipment;
            public ComponentLookup<PermanentStatsChanged> StatsChanged;
            public BufferLookup<KnownSkill> KnownSkills;
            public BlobAssetReference<ContentBlob> Content;
            private bool _isWritten;

            public bool TryMove(in MoveItemRequest request, out FixedString128Bytes reason)
            {
                reason = default;
                _isWritten = false;
                var from = request.From;
                var to = request.To;
                if (!Seen.Exists(from) || !Seen.Exists(to))
                {
                    reason = ItemRefusals.NoContainer;
                    return false;
                }

                if (Seen.IsFallen(from.Owner, Fallen) || Seen.IsFallen(to.Owner, Fallen))
                {
                    reason = ItemRefusals.DeadCharacter;
                    return false;
                }

                var stack = Seen.Get(from, request.FromSlot);
                if (request.FromSlot >= Seen.SlotCount(from) || stack.IsEmpty)
                {
                    reason = "Nothing to move in that slot.";
                    return false;
                }

                if (stack.ItemId != request.ItemId)
                {
                    reason = ItemRefusals.ItemGone;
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

                if (from.Owner != to.Owner && !Seen.IsInHub(to) && !MayHandOver(from, to, out reason))
                {
                    return false;
                }

                if (from.Equals(to) && (request.ToSlot == -1 || request.ToSlot == request.FromSlot))
                {
                    return true;
                }

                var fromBackup = Backup(from);
                var toBackup = Backup(to);
                bool isMoved = TryApply(request, stack, count, out reason);

                // Displaced items return to the source by slot fit alone, which can't see the other hand.
                if (isMoved && (!AreHandsValid(from, mayDualWieldAnyway: true) || !AreHandsValid(to, mayDualWieldAnyway: true)))
                {
                    reason = "A two-handed weapon needs a free off hand.";
                    isMoved = false;
                }
                else if (isMoved && (!AreHandsValid(from) || !AreHandsValid(to)))
                {
                    reason = ItemRefusals.OffHandWeapon;
                    isMoved = false;
                }

                if (isMoved)
                {
                    FlagStatsChanged(from);
                    FlagStatsChanged(to);
                }
                else if (_isWritten)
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
                if (Seen.IsStash(from))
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
            /// Puts the whole stack into an equipment slot. Displaced: the slot's item, and the other hand's when the two
            /// can't stand together (MayStandBeside). The first displaced item takes the source slot if it fits there; the
            /// rest go anywhere into the source container, which belongs to the same character.
            /// </summary>
            private bool TryEquip(in ItemContainerRef from, int fromSlot, in ItemStack stack, in ItemContainerRef to, int toSlot, out FixedString128Bytes reason)
            {
                reason = default;
                if (!Seen.Accepts(to, toSlot, stack, Content))
                {
                    reason = "The item does not fit that slot.";
                    return false;
                }

                var kind = SeenEquipment[to.Owner][toSlot].Kind;
                var rights = RightsOf(to.Owner);
                var displacedSlots = new FixedList32Bytes<int>();
                if (!Seen.Get(to, toSlot).IsEmpty)
                {
                    displacedSlots.Add(toSlot);
                }

                int otherHand = FindOtherHand(to, kind);
                bool isOwnSlot = from.Equals(to) && otherHand == fromSlot;
                if (otherHand >= 0 && !isOwnSlot && !MayStandBeside(to, otherHand, kind, stack.ItemId, rights))
                {
                    displacedSlots.Add(otherHand);
                }

                var displaced = new FixedList128Bytes<ItemStack>();
                for (int i = 0; i < displacedSlots.Length; i++)
                {
                    displaced.Add(Seen.Get(to, displacedSlots[i]));
                }

                if (!HasRoomFor(from, fromSlot, displaced))
                {
                    reason = NoRoomForDisplaced;
                    return false;
                }

                if (kind == EquipmentSlotKind.OffHand && !default(EquipmentFit).AreHandsValid(EquipmentType.None, WeaponType.None, TypeOf(stack.ItemId), rights))
                {
                    reason = ItemRefusals.OffHandWeapon;
                    return false;
                }

                for (int i = 0; i < displacedSlots.Length; i++)
                {
                    Write(to, displacedSlots[i], default);
                }

                Write(to, toSlot, stack);
                int first = 0;
                if (displaced.Length > 0 && Seen.Accepts(from, fromSlot, displaced[0], Content))
                {
                    Write(from, fromSlot, displaced[0]);
                    first = 1;
                }
                else
                {
                    Write(from, fromSlot, default);
                }

                for (int i = first; i < displaced.Length; i++)
                {
                    // HasRoomFor has asked for this room, so only a slip there comes here; the move is then undone.
                    if (!TryPlaceAnywhere(from, displaced[i]))
                    {
                        reason = NoRoomForDisplaced;
                        return false;
                    }
                }

                return true;
            }

            /// <summary>The off hand for the main hand, the main hand for the off hand, and -1 for any other slot.</summary>
            private int FindOtherHand(in ItemContainerRef container, EquipmentSlotKind kind)
            {
                return kind switch
                {
                    EquipmentSlotKind.MainHand => FindSlot(container, EquipmentSlotKind.OffHand),
                    EquipmentSlotKind.OffHand => FindSlot(container, EquipmentSlotKind.MainHand),
                    _ => -1,
                };
            }

            /// <summary>
            /// Whether what the other hand holds stays there when the item comes into the hand of <paramref name="kind"/>. A
            /// weapon in the off hand without the right to dual wield isn't asked here: it displaces nothing, it is refused.
            /// </summary>
            private bool MayStandBeside(in ItemContainerRef container, int otherHand, EquipmentSlotKind kind, ContentId itemId, HandRights rights)
            {
                rights.DualWield = true;
                var heldId = Seen.Get(container, otherHand).ItemId;
                var (main, off) = kind == EquipmentSlotKind.MainHand ? (itemId, heldId) : (heldId, itemId);
                return default(EquipmentFit).AreHandsValid(TypeOf(main), WeaponOf(main), TypeOf(off), rights);
            }

            /// <summary>
            /// Whether the source takes everything displaced, as TryEquip puts it there: the first into the moved item's own
            /// slot if it fits there, each other one into a free slot.
            /// </summary>
            private bool HasRoomFor(in ItemContainerRef from, int fromSlot, in FixedList128Bytes<ItemStack> displaced)
            {
                int first = displaced.Length > 0 && Seen.Accepts(from, fromSlot, displaced[0], Content) ? 1 : 0;
                if (from.Kind == ContainerKind.Inventory && Seen.GetInventory(from, Content).CountFree() < displaced.Length - first)
                {
                    return false;
                }

                for (int i = first; i < displaced.Length; i++)
                {
                    // From one worn slot to another at most one item is displaced, so no two look for the same free slot.
                    bool isTaken = from.Kind == ContainerKind.Inventory
                        ? Seen.GetInventory(from, Content).CanAcceptAny(displaced[i].ItemId)
                        : FindFreeSlot(from, displaced[i]) >= 0;
                    if (!isTaken)
                    {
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
                if (toSlot >= Seen.SlotCount(to) && Seen.IsFullStash(to))
                {
                    reason = ItemRefusals.StashFull;
                    return false;
                }

                if (toSlot >= Seen.SlotCount(to) || !Seen.Accepts(to, toSlot, moving, Content))
                {
                    reason = "The item does not fit that slot.";
                    return false;
                }

                var target = Seen.Get(to, toSlot);
                if (target.IsEmpty)
                {
                    // A write to a named slot doesn't keep to the stash's limit by itself. A whole stack moved inside the
                    // stash adds none.
                    bool isNewStack = !from.Equals(to) || count < stack.Count;
                    if (isNewStack && Seen.IsFullStash(to))
                    {
                        reason = ItemRefusals.StashFull;
                        return false;
                    }

                    Write(to, toSlot, moving);
                    TakeFrom(from, request.FromSlot, stack, count);
                    return true;
                }

                if (target.ItemId == stack.ItemId && target.Instance == Entity.Null && stack.Instance == Entity.Null && MaxStackOf(stack.ItemId) > 1)
                {
                    int added = math.max(0, math.min(count, MaxStackOf(stack.ItemId) - target.Count));
                    if (added > 0)
                    {
                        target.Count += added;
                        Write(to, toSlot, target);
                    }

                    // Inside one container the rest stays put; from another one it goes into the target's free room.
                    if (!from.Equals(to) && added < count)
                    {
                        if (added == 0 && !Seen.GetInventory(to, Content).CanAcceptAny(stack.ItemId))
                        {
                            reason = NoRoomReason(to, stack.ItemId);
                            return false;
                        }

                        added += Edit(to).TryAdd(stack.ItemId, count - added, stack.IsLocked);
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

                Write(to, toSlot, stack);
                Write(from, request.FromSlot, target);
                return true;
            }

            /// <summary>Moves into any room of an inventory: stackables partly if needed, others whole into an empty slot.</summary>
            private bool TryStoreAnywhere(in ItemContainerRef from, int fromSlot, in ItemStack stack, int count, in ItemContainerRef to, out FixedString128Bytes reason)
            {
                reason = default;
                bool isWhole = stack.Instance != Entity.Null || MaxStackOf(stack.ItemId) == 1;
                if (isWhole && count != stack.Count)
                {
                    reason = "Invalid item count.";
                    return false;
                }

                int added = 0;
                if (Seen.GetInventory(to, Content).CanAcceptAny(stack.ItemId))
                {
                    var inventory = Edit(to);
                    if (!isWhole)
                    {
                        added = inventory.TryAdd(stack.ItemId, count, stack.IsLocked);
                    }
                    else if (inventory.TryPlace(stack))
                    {
                        added = count;
                    }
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
                if (Seen.IsStash(to) && MaxStackOf(itemId) > 0)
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
                    && TypeOf(Seen.Get(container, mainHand).ItemId) == EquipmentType.TwoHandedWeapon)
                {
                    return mainHand;
                }

                var fit = default(EquipmentFit);
                bool mayTakeOffHand = fit.AreHandsValid(EquipmentType.None, WeaponType.None, type, RightsOf(container.Owner));
                int offHand = mayTakeOffHand ? -1 : FindSlot(container, EquipmentSlotKind.OffHand);
                int fitting = -1;
                int count = Seen.SlotCount(container);
                for (int slot = 0; slot < count; slot++)
                {
                    if (!Seen.Accepts(container, slot, stack, Content) || slot == offHand)
                    {
                        continue;
                    }

                    if (Seen.Get(container, slot).IsEmpty)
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
                    return Edit(container).TryPlace(stack);
                }

                int slot = FindFreeSlot(container, stack);
                if (slot < 0)
                {
                    return false;
                }

                Write(container, slot, stack);
                return true;
            }

            /// <summary>The first empty slot that accepts the stack, or -1.</summary>
            private int FindFreeSlot(in ItemContainerRef container, in ItemStack stack)
            {
                int count = Seen.SlotCount(container);
                for (int slot = 0; slot < count; slot++)
                {
                    if (Seen.Get(container, slot).IsEmpty && Seen.Accepts(container, slot, stack, Content))
                    {
                        return slot;
                    }
                }

                return -1;
            }

            private void TakeFrom(in ItemContainerRef container, int slot, in ItemStack stack, int count)
            {
                var rest = stack;
                rest.Count -= count;
                Write(container, slot, rest.Count > 0 ? rest : default);
            }

            private int FindSlot(in ItemContainerRef container, EquipmentSlotKind kind)
            {
                var slots = SeenEquipment[container.Owner];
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

            private WeaponType WeaponOf(ContentId itemId)
            {
                int index = Content.Value.FindItem(itemId);
                return index < 0 ? WeaponType.None : Content.Value.Items[index].Weapon;
            }

            private int MaxStackOf(ContentId itemId)
            {
                int index = Content.Value.FindItem(itemId);
                return index < 0 ? 0 : Content.Value.Items[index].MaxStack;
            }

            /// <summary>The hands of an equipment container as EquipmentFit.AreHandsValid has them; any other container has none.</summary>
            /// <param name="mayDualWieldAnyway">Leaves out the right to dual wield, which has a refusal of its own.</param>
            private bool AreHandsValid(in ItemContainerRef container, bool mayDualWieldAnyway = false)
            {
                if (container.Kind != ContainerKind.Equipment)
                {
                    return true;
                }

                int mainHand = FindSlot(container, EquipmentSlotKind.MainHand);
                int offHand = FindSlot(container, EquipmentSlotKind.OffHand);
                if (mainHand < 0 || offHand < 0)
                {
                    return true;
                }

                var rights = RightsOf(container.Owner);
                rights.DualWield |= mayDualWieldAnyway;
                var mainId = Seen.Get(container, mainHand).ItemId;
                return default(EquipmentFit).AreHandsValid(TypeOf(mainId), WeaponOf(mainId), TypeOf(Seen.Get(container, offHand).ItemId), rights);
            }

            /// <summary>What a character's known skills allow its hands.</summary>
            private HandRights RightsOf(Entity character)
            {
                return KnownSkills.TryGetBuffer(character, out var known) ? default(EquipmentFit).RightsOf(ref Content.Value, known) : default;
            }

            private void Write(in ItemContainerRef container, int slot, in ItemStack stack)
            {
                _isWritten = true;
                Containers.Set(container, slot, stack);
            }

            /// <summary>An editor for adding to an inventory; asking for it counts as a write, since it moves the change version.</summary>
            private InventoryEditor Edit(in ItemContainerRef container)
            {
                _isWritten = true;
                return Containers.GetInventory(container, Content);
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
                    backup.Equipment = SeenEquipment[container.Owner].ToNativeArray(Allocator.Temp);
                }
                else
                {
                    backup.Inventory = SeenInventories[container.Owner].ToNativeArray(Allocator.Temp);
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
