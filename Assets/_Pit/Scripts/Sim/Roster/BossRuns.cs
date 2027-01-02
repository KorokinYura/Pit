using System;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// The one way into a boss location. Each has a location entity from the start, the instance of a run while its BossRun is
    /// enabled; another is made, at the registry's end, only for a group that comes while every one is taken, and stays. Built once
    /// in OnUpdate: what it begins plays back with the command buffer, so it remembers what the tick's entries before have taken.
    /// </summary>
    public struct BossRuns : IDisposable
    {
        private readonly EntityManager _entities;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly Entity _registryEntity;
        private readonly LocationLookup _registry;
        private readonly ComponentLookup<Location> _locations;
        private readonly ComponentLookup<BossRun> _runs;
        private readonly BossKeys _keys;
        private readonly uint _tick;
        private EntityCommandBuffer _commands;
        private LocationFactory _factory;
        private NativeHashSet<Entity> _taken;
        private int _madeCount;

        /// <param name="locations">Read-only.</param>
        /// <param name="runs">Read-only.</param>
        public BossRuns(EntityManager entities, EntityCommandBuffer commands, BlobAssetReference<ContentBlob> content, Entity registryEntity, LocationLookup registry, ComponentLookup<Location> locations, ComponentLookup<BossRun> runs, BossKeys keys, LocationFactory factory, uint tick)
        {
            _entities = entities;
            _commands = commands;
            _content = content;
            _registryEntity = registryEntity;
            _registry = registry;
            _locations = locations;
            _runs = runs;
            _keys = keys;
            _factory = factory;
            _tick = tick;
            _taken = new NativeHashSet<Entity>(1, Allocator.Temp);
            _madeCount = 0;
        }

        /// <summary>
        /// Takes one key of the group's and begins its run, in the first instance in registry order without one or in a new one; the
        /// enemies come in this tick. False without a key, and then nothing has changed. The caller puts the group there.
        /// </summary>
        /// <param name="returnIndex">BossRun.ReturnIndex.</param>
        /// <param name="entity">May be one that can't be read before the playback; <paramref name="location"/> is what it will hold.</param>
        public bool TryBegin(Entity group, int contentIndex, int returnIndex, out Entity entity, out Location location)
        {
            entity = Entity.Null;
            location = default;
            if (!TryTakeKey(group, _content.Value.Locations[contentIndex].KeyItemId))
            {
                return false;
            }

            if (!TryFindFree(contentIndex, out entity, out location))
            {
                entity = _factory.Create(contentIndex, _registry.Count + _madeCount, out location);
                _commands.AppendToBuffer(_registryEntity, new LocationEntry { Location = entity });
                _madeCount++;
            }

            _factory.SetSlotsDue(entity, contentIndex, _tick);
            _commands.SetComponent(entity, new BossRun { Group = group, ReturnIndex = returnIndex });
            _commands.SetComponentEnabled<BossRun>(entity, true);
            _commands.SetComponent(_registryEntity, new LastRunStart { Tick = _tick });
            return true;
        }

        public void Dispose()
        {
            _taken.Dispose();
        }

        /// <summary>In place, so the next entry of the tick finds it gone.</summary>
        private bool TryTakeKey(Entity group, ContentId key)
        {
            if (!_keys.TryFindOwner(group, key, out var owner))
            {
                return false;
            }

            // Removing reads no content. Only the stash grows, and its editor trims the empty tail.
            var slots = _entities.GetBuffer<InventorySlot>(owner);
            var inventory = _entities.HasComponent<SharedStash>(owner)
                ? new InventoryEditor(slots, default, _entities.GetComponentData<SharedStash>(owner).Capacity)
                : new InventoryEditor(slots, default);
            return inventory.TryRemove(key, 1) == 1;
        }

        private bool TryFindFree(int contentIndex, out Entity entity, out Location location)
        {
            for (int index = 0; index < _registry.Count; index++)
            {
                entity = _registry.GetLocation(index);
                location = _locations[entity];
                if (location.ContentIndex == contentIndex && !_runs.IsComponentEnabled(entity) && _taken.Add(entity))
                {
                    return true;
                }
            }

            entity = Entity.Null;
            location = default;
            return false;
        }
    }
}
