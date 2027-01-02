using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Removes dead enemies once rewards and loot are handed out, and starts their spawn slot's respawn timer (the
    /// zone's RespawnTicks; 0, in a boss location: it waits for ever; an enemy not created by a spawn zone has no slot).
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(LootDropSystem))]
    public partial struct EnemyDeathSystem : ISystem
    {
        private EntityQuery _deadEnemies;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deadEnemies = SystemAPI.QueryBuilder().WithAll<EnemyUnit, Dead, LocationId>().Build();
            state.RequireForUpdate(_deadEnemies);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LocationRegistry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var spawnSlots = SystemAPI.GetBufferLookup<SpawnSlotState>();
            var commands = new EntityCommandBuffer(Allocator.Temp);

            var enemies = _deadEnemies.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemy = enemies[i];
                commands.DestroyEntity(enemy);
                int slotIndex = SystemAPI.GetComponent<EnemyUnit>(enemy).SpawnSlotIndex;
                if (slotIndex < 0)
                {
                    continue;
                }

                var locationEntity = registry.GetLocation(state.EntityManager.GetSharedComponent<LocationId>(enemy).Index);
                var slots = spawnSlots[locationEntity];
                var slot = slots[slotIndex];
                ref var zone = ref content.Value.Locations[locations[locationEntity].ContentIndex].SpawnZones[slot.Zone];
                slot.AliveEnemy = Entity.Null;
                slot.RespawnTick = zone.RespawnTicks > 0 ? tick + (uint)zone.RespawnTicks : SpawnSlotState.Never;
                slots[slotIndex] = slot;
            }

            enemies.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
