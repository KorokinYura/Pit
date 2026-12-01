using System.Collections.Generic;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Loot;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A 64-bit FNV-1a hash of the gameplay state: tick, gold, every character (level, xp, inventory, health, position) and
    /// every enemy (location, health, position) and every ground item, each ordered by PersistentId. Positions are
    /// rounded to 0.001.
    /// Two runs with equal hashes played out the same.
    /// </summary>
    public sealed class SimStateHasher
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        private ulong _hash;

        public ulong Hash(SimTestWorld sim)
        {
            _hash = OffsetBasis;
            Add((ulong)sim.CurrentTick);
            Add(sim.GetSingleton<PlayerWallet>().Gold);
            foreach (var character in SortedByPersistentId<Character>(sim))
            {
                var data = sim.EntityManager.GetComponentData<Character>(character);
                Add(data.Level);
                Add((ulong)data.Xp);
                foreach (var slot in sim.EntityManager.GetBuffer<InventorySlot>(character))
                {
                    Add(slot.ItemId.Value);
                    Add(slot.Count);
                }

                AddUnitState(sim, character);
            }

            foreach (var enemy in SortedByPersistentId<EnemyUnit>(sim))
            {
                Add(sim.EntityManager.GetSharedComponent<LocationId>(enemy).Index);
                AddUnitState(sim, enemy);
            }

            foreach (var entity in SortedByPersistentId<GroundItem>(sim))
            {
                var item = sim.EntityManager.GetComponentData<GroundItem>(entity);
                Add(sim.EntityManager.GetComponentData<PersistentId>(entity).Value);
                Add(sim.EntityManager.GetSharedComponent<LocationId>(entity).Index);
                Add(item.ItemId.Value);
                Add(item.Count);
                Add((ulong)item.DespawnTick);
                AddPosition(sim.EntityManager.GetComponentData<LocalTransform>(entity).Position.xy);
            }

            return _hash;
        }

        /// <summary>Health, death and position of a unit in a location; nothing for a character in the hub.</summary>
        private void AddUnitState(SimTestWorld sim, Entity unit)
        {
            var entities = sim.EntityManager;
            Add(sim.EntityManager.GetComponentData<PersistentId>(unit).Value);
            if (!entities.HasComponent<LocalTransform>(unit))
            {
                return;
            }

            Add(entities.GetComponentData<Health>(unit).Current);
            Add(entities.IsComponentEnabled<Dead>(unit) ? 1 : 0);
            AddPosition(entities.GetComponentData<LocalTransform>(unit).Position.xy);
        }

        private void AddPosition(float2 position)
        {
            var rounded = (int2)math.round(position * 1000f);
            Add(rounded.x);
            Add(rounded.y);
        }

        private List<Entity> SortedByPersistentId<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>(), ComponentType.ReadOnly<PersistentId>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            var sorted = new List<Entity>(entities.ToArray());
            sorted.Sort((a, b) => sim.EntityManager.GetComponentData<PersistentId>(a).Value.CompareTo(sim.EntityManager.GetComponentData<PersistentId>(b).Value));
            return sorted;
        }

        private void Add(long value)
        {
            Add((ulong)value);
        }

        private void Add(ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                _hash ^= (value >> (i * 8)) & 0xFF;
                _hash *= Prime;
            }
        }
    }
}
