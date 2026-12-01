using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Fills empty spawn points whose respawn tick has come: creates the point's enemy at the point (world = origin +
    /// local) and records it as the point's AliveEnemy. A point whose enemy no longer exists counts as empty.
    /// Locations in registry order, points in content order.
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
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            ref var persistentIds = ref SystemAPI.GetSingletonRW<PersistentIdAllocator>().ValueRW;
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var spawnStates = SystemAPI.GetBufferLookup<SpawnPointState>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);

            for (int index = 0; index < registry.Count; index++)
            {
                var locationEntity = registry.GetLocation(index);
                var location = locations[locationEntity];
                var states = spawnStates[locationEntity];
                if (!HasDueSpawn(ref state, states, tick))
                {
                    continue;
                }

                ref var points = ref content.Value.Locations[location.ContentIndex].SpawnPoints;

                // Rewritten through the command buffer so AliveEnemy can hold the enemies created in it.
                var newStates = commands.SetBuffer<SpawnPointState>(locationEntity);
                for (int point = 0; point < states.Length; point++)
                {
                    var pointState = states[point];
                    if (IsDue(ref state, pointState, tick))
                    {
                        ref var spawnPoint = ref points[point];
                        ref var enemy = ref content.Value.Enemies[content.Value.FindEnemy(spawnPoint.EnemyId)];
                        var collider = colliders.GetUnitSphere(enemy.BodyRadius, TeamKind.Enemies);
                        pointState.AliveEnemy = units.CreateEnemy(ref enemy, location.Index, point, location.Origin + spawnPoint.Position, persistentIds.Allocate(), collider);
                    }

                    newStates.Add(pointState);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private bool HasDueSpawn(ref SystemState state, DynamicBuffer<SpawnPointState> states, uint tick)
        {
            for (int i = 0; i < states.Length; i++)
            {
                if (IsDue(ref state, states[i], tick))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsDue(ref SystemState state, in SpawnPointState pointState, uint tick)
        {
            return tick >= pointState.RespawnTick && !state.EntityManager.Exists(pointState.AliveEnemy);
        }
    }
}
