using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Fills free spawn slots whose respawn tick has come: creates the slot's zone enemy at the center of a random cell of
    /// the zone (SimRandom; a cell no living enemy of the zone holds while one is free, see RollCell; world = origin +
    /// local), which is also its home, and records it and its cell on the slot. A slot whose enemy no longer exists counts as free. A
    /// frozen location's slots wait for its thaw (FreezeLocationsSystem), however long due. Locations in registry
    /// order, slots in buffer order (zones in content order, a zone's slots side by side), so the rolls are deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup), OrderFirst = true)]
    public partial struct EnemySpawnSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<StatRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            ref var persistentIds = ref SystemAPI.GetSingletonRW<PersistentIdAllocator>().ValueRW;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var spawnSlots = SystemAPI.GetBufferLookup<SpawnSlotState>(true);
            var frozen = SystemAPI.GetComponentLookup<Frozen>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);
            var statRules = SystemAPI.GetSingleton<StatRules>();
            // (zone, cell) pairs that a living enemy holds as its home; built only for locations with a due slot.
            var held = default(NativeHashSet<int3>);

            for (int index = 0; index < registry.Count; index++)
            {
                var locationEntity = registry.GetLocation(index);
                if (frozen.IsComponentEnabled(locationEntity))
                {
                    continue;
                }

                var location = locations[locationEntity];
                var slots = spawnSlots[locationEntity];
                if (!HasDueSpawn(ref state, slots, tick))
                {
                    continue;
                }

                ref var zones = ref content.Value.Locations[location.ContentIndex].SpawnZones;
                if (!held.IsCreated)
                {
                    held = new NativeHashSet<int3>(slots.Length, Allocator.Temp);
                }

                held.Clear();
                for (int s = 0; s < slots.Length; s++)
                {
                    if (state.EntityManager.Exists(slots[s].AliveEnemy))
                    {
                        held.TryAdd(new int3(slots[s].Zone, slots[s].Cell));
                    }
                }

                // Rewritten through the command buffer so AliveEnemy can hold the enemies created in it.
                var newSlots = commands.SetBuffer<SpawnSlotState>(locationEntity);
                for (int s = 0; s < slots.Length; s++)
                {
                    var slot = slots[s];
                    if (IsDue(ref state, slot, tick))
                    {
                        ref var zone = ref zones[slot.Zone];
                        ref var enemy = ref content.Value.Enemies[content.Value.FindEnemy(zone.EnemyId)];
                        var collider = colliders.GetUnitSphere(enemy.BodyRadius, TeamKind.Enemies, passesUnits: enemy.IsDummy);
                        slot.Cell = RollCell(ref zone, slot.Zone, held, ref random);
                        held.TryAdd(new int3(slot.Zone, slot.Cell));
                        var cellCenter = (float2)slot.Cell + 0.5f;
                        slot.AliveEnemy = units.CreateEnemy(ref enemy, statRules, location.Index, s, location.Origin + cellCenter, persistentIds.Allocate(), collider);
                    }

                    newSlots.Add(slot);
                }
            }

            if (held.IsCreated)
            {
                held.Dispose();
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// A random cell of the zone, uniform over the cells that no living enemy of the zone holds (in baked order), or
        /// over all its cells when none is free. A single candidate (the last free cell, a one-cell zone) draws nothing.
        /// </summary>
        private int2 RollCell(ref SpawnZoneBlob zone, int zoneIndex, in NativeHashSet<int3> held, ref SimRandom random)
        {
            ref var cells = ref zone.Cells;
            int free = 0;
            for (int c = 0; c < cells.Length; c++)
            {
                free += held.Contains(new int3(zoneIndex, cells[c])) ? 0 : 1;
            }

            if (free == 0)
            {
                return cells.Length == 1 ? cells[0] : cells[random.Value.NextInt(0, cells.Length)];
            }

            int pick = free == 1 ? 0 : random.Value.NextInt(0, free);
            for (int c = 0; c < cells.Length; c++)
            {
                if (held.Contains(new int3(zoneIndex, cells[c])))
                {
                    continue;
                }

                if (pick == 0)
                {
                    return cells[c];
                }

                pick--;
            }

            return cells[0];
        }

        private bool HasDueSpawn(ref SystemState state, DynamicBuffer<SpawnSlotState> slots, uint tick)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (IsDue(ref state, slots[i], tick))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsDue(ref SystemState state, in SpawnSlotState slot, uint tick)
        {
            return tick >= slot.RespawnTick && !state.EntityManager.Exists(slot.AliveEnemy);
        }
    }
}
