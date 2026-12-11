using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// Reads one character's items for a window, as long as that is open: read-only, with no allocation once warm. A
    /// character that is gone keeps its last snapshot.
    /// </summary>
    public sealed class ItemsReader
    {
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly Entity _character;

        public ItemsReader(World world, RosterReader roster, Entity character)
        {
            _entityManager = world.EntityManager;
            _roster = roster;
            _character = character;
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<ItemsSnapshot> Snapshot { get; } = new ObservableData<ItemsSnapshot>(new ItemsSnapshot());

        /// <summary>Call after <see cref="RosterReader.Read"/> of the same frame.</summary>
        public void Read()
        {
            if (!_entityManager.HasBuffer<InventorySlot>(_character) || !_entityManager.HasBuffer<EquipmentSlot>(_character))
            {
                return;
            }

            var items = Snapshot.Value;
            // No short circuit: each is read.
            bool isChanged = ReadOwner(items) | ReadBag(items) | ReadEquipment(items) | items.SetGold(_roster.Snapshot.Value.Gold);
            if (isChanged)
            {
                Snapshot.Set(items);
            }
        }

        private bool ReadOwner(ItemsSnapshot items)
        {
            var roster = _roster.Snapshot.Value;
            if (!roster.TryFindCharacter(_character, out var character))
            {
                return false;
            }

            Appearance? appearance = _entityManager.HasComponent<Appearance>(_character) ? _entityManager.GetComponentData<Appearance>(_character) : null;
            bool isInHub = !roster.TryFindMember(_character, out var group, out _) || group.IsInHub;
            return items.SetOwner(character, isInHub, appearance);
        }

        private bool ReadBag(ItemsSnapshot items)
        {
            var slots = _entityManager.GetBuffer<InventorySlot>(_character, true);
            bool isChanged = items.EndBagAt(slots.Length);
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                isChanged |= items.SetBagSlot(i, Read(slot.ItemId, slot.Count, slot.Instance, slot.IsLocked));
            }

            return isChanged;
        }

        private bool ReadEquipment(ItemsSnapshot items)
        {
            var slots = _entityManager.GetBuffer<EquipmentSlot>(_character, true);
            bool isChanged = false;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                isChanged |= items.SetEquipmentSlot(i, slot, Read(slot.ItemId, slot.IsEmpty ? 0 : 1, slot.Instance, false));
            }

            return isChanged;
        }

        private SlotItem Read(ContentId id, int count, Entity instance, bool isLocked)
        {
            int level = _entityManager.HasComponent<Enhancement>(instance) ? _entityManager.GetComponentData<Enhancement>(instance).Level : 0;
            return new SlotItem(id, count, instance, level, isLocked);
        }
    }
}
