using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// Reads the stash's filled slots for a window, as long as one is open: read-only, with no allocation once warm. The
    /// slots are read again only when the stash's slots or an item's enhancement may have changed (their chunks' change
    /// versions moved), so an unchanged stash of any size costs the same as an empty one.
    /// </summary>
    public sealed class StashReader
    {
        private readonly EntityManager _entityManager;
        private readonly StashSlotsVersion _slots;
        private readonly EntityQuery _enhanced;
        // What the snapshot was read at.
        private Entity _readStash;
        private uint _readSlots;
        private uint _readLevels;
        private int _readLevelOrder;
        // A read made while a version read was the world's current one may miss a later write in that same version.
        private bool _isSure;

        public StashReader(World world)
        {
            _entityManager = world.EntityManager;
            // Owned by the world and disposed with it.
            _slots = new StashSlotsVersion(_entityManager);
            _enhanced = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Enhancement>());
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<StashSnapshot> Snapshot { get; } = new ObservableData<StashSnapshot>(new StashSnapshot());

        /// <summary>The stash's own inventory container, read now without reading its slots; no owner before there is a stash.</summary>
        public ItemContainerRef FindStash()
        {
            return new ItemContainerRef { Owner = _slots.Find(), Kind = ContainerKind.Inventory };
        }

        /// <summary>Reads the stash if it may have changed since the last read; before there is a stash, nothing.</summary>
        public void Read()
        {
            if (!_slots.TryRead(out var stash, out uint slots))
            {
                return;
            }

            // A job's write moves the version when the job has run.
            _entityManager.CompleteDependencyBeforeRO<Enhancement>();
            uint levels = LevelsVersion();
            int levelOrder = _entityManager.GetComponentOrderVersion<Enhancement>();
            if (_isSure && stash == _readStash && slots == _readSlots && levels == _readLevels && levelOrder == _readLevelOrder)
            {
                return;
            }

            // A later write in the world's current version keeps that version: a read made at it is read again.
            _isSure = !_slots.IsCurrent(slots) && !_slots.IsCurrent(levels);
            _readStash = stash;
            _readSlots = slots;
            _readLevels = levels;
            _readLevelOrder = levelOrder;
            Fill(stash);
        }

        private void Fill(Entity stash)
        {
            var snapshot = Snapshot.Value;
            bool isChanged = snapshot.SetStash(stash, _entityManager.GetComponentData<SharedStash>(stash).Capacity);
            var buffer = _entityManager.GetBuffer<InventorySlot>(stash, true);
            int count = 0;
            for (int i = 0; i < buffer.Length; i++)
            {
                var slot = buffer[i];
                if (slot.IsEmpty)
                {
                    continue;
                }

                int level = slot.Instance != Entity.Null && _entityManager.HasComponent<Enhancement>(slot.Instance) ? _entityManager.GetComponentData<Enhancement>(slot.Instance).Level : 0;
                isChanged |= snapshot.Set(count++, i, new SlotItem(slot.ItemId, slot.Count, slot.Instance, level, slot.IsLocked));
            }

            isChanged |= snapshot.EndAt(count);
            if (isChanged)
            {
                Snapshot.Set(snapshot);
            }
        }

        /// <summary>The newest change version of the enhancement levels.</summary>
        private uint LevelsVersion()
        {
            var type = _entityManager.GetComponentTypeHandle<Enhancement>(true);
            uint newest = 0;
            using var chunks = _enhanced.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                uint version = chunk.GetChangeVersion(ref type);
                if (ChangeVersionUtility.DidChange(version, newest))
                {
                    newest = version;
                }
            }

            return newest;
        }
    }
}
