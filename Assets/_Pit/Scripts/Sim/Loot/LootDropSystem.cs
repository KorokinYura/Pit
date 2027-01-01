using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Discovery;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Loot
{
    /// <summary>
    /// Drops the loot of enemies that died this tick: each entry of the enemy's loot table rolls its chance and, when it
    /// hits, becomes one ground item of a random count; then each of its rolls has one chance for its whole list and, when it
    /// hits, drops one piece of one of its items (<see cref="DeathDrops"/> says where). Deaths are handled by victim
    /// PersistentId, so the rolls are deterministic. What a credited death (KillCredit) drops is discovered: its FoundDrop and
    /// FoundItem are recorded, picked up or not, where the world has those lists.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(KillRewardSystem))]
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
            var credit = new KillCredit(enemies, SystemAPI.GetComponentLookup<GroupMember>(true), SystemAPI.GetBufferLookup<GroupMemberEntry>(true));
            bool hasDiscoveries = SystemAPI.TryGetSingletonEntity<Discoveries>(out var discoveries);
            var foundItems = new FoundItemEditor(discoveries, SystemAPI.GetBufferLookup<FoundItem>(true), SystemAPI.GetBufferLookup<FoundItem>());
            var foundDrops = new FoundDropEditor(discoveries, SystemAPI.GetBufferLookup<FoundDrop>(true), SystemAPI.GetBufferLookup<FoundDrop>(), foundItems);

            var deaths = new UnitDiedEventOrder(SystemAPI.GetComponentLookup<PersistentId>(true)).ToOrderedArray(_deaths, Allocator.Temp);
            for (int i = 0; i < deaths.Length; i++)
            {
                var death = deaths[i];
                if (!enemies.HasComponent(death.Victim))
                {
                    continue;
                }

                var enemyId = enemies[death.Victim].DefinitionId;
                int enemyIndex = content.Value.FindEnemy(enemyId);
                int tableIndex = enemyIndex < 0 ? -1 : content.Value.FindLootTable(content.Value.Enemies[enemyIndex].LootTableId);
                if (tableIndex < 0)
                {
                    continue;
                }

                var location = locations[registry.GetLocation(death.LocationIndex)];
                var map = new NavGridView(content, location.ContentIndex, location.Origin);
                var drops = new DeathDrops(death, map, config.LootScatter, tick + (uint)config.GroundItemDespawnTicks, groundItems);
                bool isDiscovered = hasDiscoveries && credit.IsCredited(death);
                ref var entries = ref content.Value.LootTables[tableIndex].Entries;
                for (int e = 0; e < entries.Length; e++)
                {
                    var entry = entries[e];
                    if (!random.RollPermille(entry.ChancePermille))
                    {
                        continue;
                    }

                    int count = random.Value.NextInt(entry.Min, entry.Max + 1);
                    drops.Drop(entry.ItemId, count, ref random, ref persistentIds);
                    if (isDiscovered)
                    {
                        foundDrops.Add(enemyId, entry.ItemId);
                    }
                }

                ref var rolls = ref content.Value.LootTables[tableIndex].Rolls;
                for (int r = 0; r < rolls.Length; r++)
                {
                    ref var roll = ref rolls[r];
                    if (!random.RollPerMillion(roll.ChancePerMillion))
                    {
                        continue;
                    }

                    // Draws for a list of one item too, as an entry does for a count that can't vary.
                    int item = random.Value.NextInt(roll.ItemIds.Length);
                    drops.Drop(roll.ItemIds[item], 1, ref random, ref persistentIds);
                    if (isDiscovered)
                    {
                        foundDrops.Add(enemyId, roll.ItemIds[item]);
                    }
                }
            }

            deaths.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
