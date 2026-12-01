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
    /// every enemy (location, health, position, effects, cooldowns), spawn point timers, every ground item, the random
    /// state and the id allocator; entities ordered by PersistentId. Positions are compared bit for bit.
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
            Add((ulong)sim.GetSingleton<SimRandom>().Value.state);
            Add(sim.GetSingleton<PersistentIdAllocator>().NextValue);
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

            foreach (var location in SortedByLocationIndex(sim))
            {
                foreach (var point in sim.EntityManager.GetBuffer<SpawnPointState>(location))
                {
                    Add((ulong)point.RespawnTick);
                    Add(point.AliveEnemy == Entity.Null ? 0 : 1);
                }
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

        /// <summary>
        /// Health, death, exact position, effects, cooldowns and manual order of a unit in a location; nothing for a
        /// character in the hub. Control mode is input, not outcome, so it is left out.
        /// </summary>
        private void AddUnitState(SimTestWorld sim, Entity unit)
        {
            var entities = sim.EntityManager;
            Add(entities.GetComponentData<PersistentId>(unit).Value);
            if (!entities.HasComponent<LocalTransform>(unit))
            {
                return;
            }

            Add(entities.GetComponentData<Health>(unit).Current);
            Add(entities.IsComponentEnabled<Dead>(unit) ? 1 : 0);
            AddPosition(entities.GetComponentData<LocalTransform>(unit).Position.xy);
            foreach (var effect in entities.GetBuffer<ActiveEffect>(unit))
            {
                Add(effect.EffectId.Value);
                Add(effect.RemainingTicks);
            }

            foreach (var cooldown in entities.GetBuffer<SkillCooldown>(unit))
            {
                Add(cooldown.SkillId.Value);
                Add((ulong)cooldown.ReadyTick);
            }

            if (entities.HasComponent<ManualOrder>(unit))
            {
                Add((int)entities.GetComponentData<ManualOrder>(unit).Kind);
            }
        }

        /// <summary>Bit-exact: the same build on the same machine must produce the very same floats.</summary>
        private void AddPosition(float2 position)
        {
            var bits = math.asuint(position);
            Add((ulong)bits.x);
            Add((ulong)bits.y);
        }

        private List<Entity> SortedByLocationIndex(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            var sorted = new List<Entity>(entities.ToArray());
            sorted.Sort((a, b) => sim.EntityManager.GetComponentData<Location>(a).Index.CompareTo(sim.EntityManager.GetComponentData<Location>(b).Index));
            return sorted;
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
