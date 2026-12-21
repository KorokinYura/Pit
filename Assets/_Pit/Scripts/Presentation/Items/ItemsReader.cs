using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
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
        private readonly EntityQuery _content;

        /// <param name="content">The <see cref="ContentDatabase"/> query, its window factory's.</param>
        public ItemsReader(World world, RosterReader roster, EntityQuery content, Entity character)
        {
            _entityManager = world.EntityManager;
            _roster = roster;
            _content = content;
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
            bool isChanged = ReadOwner(items) | ReadBag(items) | ReadEquipment(items, out var mainHand) | ReadHands(items, mainHand) | ReadSets(items);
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
            return items.SetOwner(character, roster.IsInHub(_character), appearance);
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

        /// <param name="mainHand">The main hand's item; None when it is empty.</param>
        private bool ReadEquipment(ItemsSnapshot items, out ContentId mainHand)
        {
            var slots = _entityManager.GetBuffer<EquipmentSlot>(_character, true);
            mainHand = slots[default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand)].ItemId;
            bool isChanged = false;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                isChanged |= items.SetEquipmentSlot(i, slot, Read(slot.ItemId, slot.IsEmpty ? 0 : 1, slot.Instance, slot.IsLocked));
            }

            return isChanged;
        }

        /// <summary>The hand rules' facts the window draws with, from EquipmentFit (no copy of the rule here).</summary>
        private bool ReadHands(ItemsSnapshot items, ContentId mainHand)
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated || !_entityManager.HasBuffer<KnownSkill>(_character))
            {
                return false;
            }

            var fit = default(EquipmentFit);
            ref var blob = ref content.Blob.Value;
            int mainHandItem = mainHand.IsNone ? -1 : blob.FindItem(mainHand);
            bool isOffHandBlocked = mainHandItem >= 0 && fit.BlocksOffHand(blob.Items[mainHandItem].Equipment);
            bool mayDualWield = fit.AllowsDualWield(ref blob, _entityManager.GetBuffer<KnownSkill>(_character, true));
            return items.SetHands(mayDualWield, isOffHandBlocked);
        }

        /// <summary>The set pieces worn, asked of SetPieces (no count of them here).</summary>
        private bool ReadSets(ItemsSnapshot items)
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated)
            {
                return false;
            }

            return items.SetSets(new WornSets(_entityManager.GetBuffer<EquipmentSlot>(_character, true), ref content.Blob.Value));
        }

        private SlotItem Read(ContentId id, int count, Entity instance, bool isLocked)
        {
            int level = _entityManager.HasComponent<Enhancement>(instance) ? _entityManager.GetComponentData<Enhancement>(instance).Level : 0;
            return new SlotItem(id, count, instance, level, isLocked);
        }
    }
}
