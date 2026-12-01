using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Loot
{
    /// <summary>
    /// Drops the loot of enemies that died this tick: each entry of the enemy's loot table rolls its chance and, when it
    /// hits, becomes one ground item of a random count, scattered around the victim (on the victim's spot when the
    /// scatter would land where the victim's region doesn't reach). Deaths are handled by victim PersistentId, so the
    /// rolls are deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup), OrderFirst = true)]
    public partial struct LootDropSystem : ISystem
    {
        private EntityQuery _deaths;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deaths = SystemAPI.QueryBuilder().WithAll<UnitDiedEvent>().Build();
            state.RequireForUpdate(_deaths);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<LocationRegistry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var config = SystemAPI.GetSingleton<SimConfig>();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            ref var persistentIds = ref SystemAPI.GetSingletonRW<PersistentIdAllocator>().ValueRW;
            var enemies = SystemAPI.GetComponentLookup<EnemyUnit>(true);
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var groundItems = new GroundItemFactory(commands);

            var deaths = OrderDeaths(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < deaths.Length; i++)
            {
                var death = deaths[i].Event;
                if (!enemies.HasComponent(death.Victim))
                {
                    continue;
                }

                int enemyIndex = content.Value.FindEnemy(enemies[death.Victim].DefinitionId);
                int tableIndex = enemyIndex < 0 ? -1 : content.Value.FindLootTable(content.Value.Enemies[enemyIndex].LootTableId);
                if (tableIndex < 0)
                {
                    continue;
                }

                var location = locations[registry.GetLocation(death.LocationIndex)];
                var map = new NavGridView(content, location.ContentIndex, location.Origin);
                ref var entries = ref content.Value.LootTables[tableIndex].Entries;
                for (int e = 0; e < entries.Length; e++)
                {
                    var entry = entries[e];
                    if (!random.RollPermille(entry.ChancePermille))
                    {
                        continue;
                    }

                    int count = random.Value.NextInt(entry.Min, entry.Max + 1);
                    var position = death.Position + random.Value.NextFloat2(-config.LootScatter, config.LootScatter);
                    if (!map.AreConnected(map.ToCell(death.Position), map.ToCell(position)))
                    {
                        position = death.Position;
                    }

                    groundItems.Create(entry.ItemId, count, death.LocationIndex, position, persistentIds.Allocate(), tick + (uint)config.GroundItemDespawnTicks);
                }
            }

            deaths.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private NativeArray<OrderedDeath> OrderDeaths(ComponentLookup<PersistentId> persistentIds)
        {
            var events = _deaths.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            var ordered = new NativeArray<OrderedDeath>(events.Length, Allocator.Temp);
            for (int i = 0; i < events.Length; i++)
            {
                var victim = events[i].Victim;
                ordered[i] = new OrderedDeath
                {
                    VictimId = persistentIds.HasComponent(victim) ? persistentIds[victim].Value : 0,
                    Event = events[i],
                };
            }

            events.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedDeath : IComparable<OrderedDeath>
        {
            public ulong VictimId;
            public UnitDiedEvent Event;

            public int CompareTo(OrderedDeath other)
            {
                return VictimId.CompareTo(other.VictimId);
            }
        }
    }
}
