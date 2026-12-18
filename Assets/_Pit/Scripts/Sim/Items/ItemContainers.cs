using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Reads and writes item containers through one interface, whatever their kind. The shared stash grows: while
    /// fewer slots are filled than its capacity it reports one slot more than it holds (the next free one), a write to that
    /// slot appends, and trailing empty slots are trimmed after every write, so filled slots keep their indices. Only
    /// <see cref="GetInventory"/> keeps to the capacity; <see cref="GetUncappedInventory"/> and <see cref="Set"/> don't.
    /// </summary>
    public struct ItemContainers
    {
        private BufferLookup<InventorySlot> _inventories;
        private BufferLookup<EquipmentSlot> _equipment;
        private ComponentLookup<SharedStash> _stashes;
        private ComponentLookup<GroupMember> _groupMembers;
        private ComponentLookup<Group> _groups;

        public ItemContainers(BufferLookup<InventorySlot> inventories, BufferLookup<EquipmentSlot> equipment, ComponentLookup<SharedStash> stashes, ComponentLookup<GroupMember> groupMembers, ComponentLookup<Group> groups)
        {
            _inventories = inventories;
            _equipment = equipment;
            _stashes = stashes;
            _groupMembers = groupMembers;
            _groups = groups;
        }

        public bool Exists(in ItemContainerRef container)
        {
            return container.Kind == ContainerKind.Equipment ? _equipment.HasBuffer(container.Owner) : _inventories.HasBuffer(container.Owner);
        }

        public bool IsStash(in ItemContainerRef container)
        {
            return container.Kind == ContainerKind.Inventory && _stashes.HasComponent(container.Owner);
        }

        /// <summary>Whether the container is the stash with as many filled slots as its capacity, or more.</summary>
        public bool IsFullStash(in ItemContainerRef container)
        {
            if (!IsStash(container))
            {
                return false;
            }

            int capacity = _stashes[container.Owner].Capacity;
            var inventory = _inventories[container.Owner];
            // A stash shorter than its capacity has room whatever it holds.
            if (inventory.Length < capacity)
            {
                return false;
            }

            // Counting reads no content.
            return new InventoryEditor(inventory, default).CountFilled() >= capacity;
        }

        public int SlotCount(in ItemContainerRef container)
        {
            if (container.Kind == ContainerKind.Equipment)
            {
                return _equipment[container.Owner].Length;
            }

            int length = _inventories[container.Owner].Length;
            return IsStash(container) && !IsFullStash(container) ? length + 1 : length;
        }

        /// <summary>The slot's stack; empty for a slot out of range, such as the stash's next free slot.</summary>
        public ItemStack Get(in ItemContainerRef container, int slot)
        {
            if (container.Kind == ContainerKind.Equipment)
            {
                var equipment = _equipment[container.Owner];
                if (slot < 0 || slot >= equipment.Length || equipment[slot].IsEmpty)
                {
                    return default;
                }

                var worn = equipment[slot];
                return new ItemStack { ItemId = worn.ItemId, Count = 1, Instance = worn.Instance, IsLocked = worn.IsLocked };
            }

            var inventory = _inventories[container.Owner];
            if (slot < 0 || slot >= inventory.Length)
            {
                return default;
            }

            var held = inventory[slot];
            return new ItemStack { ItemId = held.ItemId, Count = held.Count, Instance = held.Instance, IsLocked = held.IsLocked };
        }

        /// <summary>Writes a stack (empty clears the slot). The slot must be below <see cref="SlotCount"/>.</summary>
        public void Set(in ItemContainerRef container, int slot, in ItemStack stack)
        {
            if (container.Kind == ContainerKind.Equipment)
            {
                var equipment = _equipment[container.Owner];
                equipment[slot] = stack.IsEmpty
                    ? new EquipmentSlot { Kind = equipment[slot].Kind }
                    : new EquipmentSlot { Kind = equipment[slot].Kind, ItemId = stack.ItemId, Instance = stack.Instance, IsLocked = stack.IsLocked };
                return;
            }

            var inventory = _inventories[container.Owner];
            bool isStash = IsStash(container);
            var written = stack.IsEmpty
                ? default
                : new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
            if (slot == inventory.Length && isStash)
            {
                inventory.Add(written);
            }
            else
            {
                inventory[slot] = written;
            }

            if (isStash)
            {
                TrimEmptyTail(inventory);
            }
        }

        /// <summary>An editor for an Inventory container, growing up to its capacity for the stash; its limit is taken now (InventoryEditor).</summary>
        public InventoryEditor GetInventory(in ItemContainerRef container, BlobAssetReference<ContentBlob> content)
        {
            var slots = _inventories[container.Owner];
            return IsStash(container)
                ? new InventoryEditor(slots, content, _stashes[container.Owner].Capacity)
                : new InventoryEditor(slots, content);
        }

        /// <summary>The same, but the stash grows past its capacity: only for what would be lost otherwise (a broken item's crystals).</summary>
        public InventoryEditor GetUncappedInventory(in ItemContainerRef container, BlobAssetReference<ContentBlob> content)
        {
            var slots = _inventories[container.Owner];
            return IsStash(container)
                ? new InventoryEditor(slots, content, int.MaxValue)
                : new InventoryEditor(slots, content);
        }

        /// <summary>
        /// Whether the slot may hold the stack: an empty stack always; an inventory slot any known item; an equipment
        /// slot only equipment that fits its kind.
        /// </summary>
        public bool Accepts(in ItemContainerRef container, int slot, in ItemStack stack, BlobAssetReference<ContentBlob> content)
        {
            if (stack.IsEmpty)
            {
                return true;
            }

            int itemIndex = content.Value.FindItem(stack.ItemId);
            if (itemIndex < 0)
            {
                return false;
            }

            if (container.Kind == ContainerKind.Inventory)
            {
                return true;
            }

            var equipment = _equipment[container.Owner];
            ref var item = ref content.Value.Items[itemIndex];
            return slot >= 0 && slot < equipment.Length
                && item.Kind == ItemKind.Equipment
                && default(EquipmentFit).Fits(item.Equipment, equipment[slot].Kind);
        }

        /// <summary>
        /// The stash always is; a character is while it is in no group or its group is in no location. A fallen member is
        /// not: it lies dead in its group's location (but for the tick after a load before its group's send; hub actions
        /// therefore ask TakesHubActions).
        /// </summary>
        public bool IsInHub(in ItemContainerRef container)
        {
            if (_stashes.HasComponent(container.Owner))
            {
                return true;
            }

            if (!_groupMembers.TryGetComponent(container.Owner, out var member))
            {
                return false;
            }

            return !_groups.TryGetComponent(member.Group, out var group) || group.Location == Entity.Null;
        }

        /// <summary>
        /// Whether the container's owner takes hub actions (buying into it): it is in the hub and not dead. A fallen member
        /// is in a hub group only right after a load, before its group's send lays its body at the entry; everywhere else
        /// IsInHub already refuses it.
        /// </summary>
        public bool TakesHubActions(in ItemContainerRef container, ComponentLookup<Fallen> fallen)
        {
            return IsInHub(container) && !IsFallen(container.Owner, fallen);
        }

        /// <summary>
        /// Whether a character's action (learning, enhancing) may take from the container: its own inventory and equipment
        /// anywhere, the stash while the character is in the hub, another owner's container never.
        /// </summary>
        public bool IsReachable(in ItemContainerRef container, Entity character)
        {
            return container.Owner == character
                || (IsStash(container) && IsInHub(new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory }));
        }

        /// <summary>Whether an owner is a fallen character (dead, lying in a location); anything else is not.</summary>
        public bool IsFallen(Entity owner, ComponentLookup<Fallen> fallen)
        {
            return fallen.HasComponent(owner) && fallen.IsComponentEnabled(owner);
        }

        private void TrimEmptyTail(DynamicBuffer<InventorySlot> inventory)
        {
            int length = inventory.Length;
            while (length > 0 && inventory[length - 1].IsEmpty)
            {
                length--;
            }

            inventory.ResizeUninitialized(length);
        }
    }
}
