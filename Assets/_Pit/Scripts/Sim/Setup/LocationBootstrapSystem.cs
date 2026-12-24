using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Setup
{
    /// <summary>
    /// Creates every location from content once: the location entity, its spawn slots (one per enemy of every zone), static wall bodies
    /// (one box per horizontal run of blocked cells of one kind, wall or deep water, plus four boundary walls;
    /// boxes of one size and layer share a collider), then the
    /// registry and the ObservedGroup singleton (hub view) and the PlayerWallet with the starting gold.
    /// Location i (in content definition order) gets registry index i and origin (i * LocationSpacing, 0).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SimClockSystem))]
    public partial struct LocationBootstrapSystem : ISystem
    {
        private EntityArchetype _wallArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<EconomyRules>();
            // A wall is created with its whole archetype (PhysicsWorldIndex keeps its default 0, LocationId gets its
            // value after): at most one chunk move per wall (setting its LocationId) instead of four archetype moves.
            Span<ComponentType> wallTypes = stackalloc ComponentType[4];
            wallTypes[0] = ComponentType.ReadWrite<LocalTransform>();
            wallTypes[1] = ComponentType.ReadWrite<PhysicsCollider>();
            wallTypes[2] = ComponentType.ReadWrite<PhysicsWorldIndex>();
            wallTypes[3] = ComponentType.ReadWrite<LocationId>();
            _wallArchetype = state.EntityManager.CreateArchetype(wallTypes);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (SystemAPI.HasSingleton<LocationRegistry>())
            {
                return;
            }

            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var spacing = SystemAPI.GetSingleton<SimConfig>().LocationSpacing;
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var commands = new EntityCommandBuffer(Allocator.Temp);

            var registry = commands.CreateEntity();
            commands.AddComponent<LocationRegistry>(registry);
            var registryEntries = commands.AddBuffer<LocationEntry>(registry);

            ref var order = ref content.Value.LocationOrder;
            for (int index = 0; index < order.Length; index++)
            {
                int contentIndex = order[index];
                ref var definition = ref content.Value.Locations[contentIndex];
                var origin = new float2(index * spacing, 0f);

                var location = commands.CreateEntity();
                commands.AddComponent(location, new Location
                {
                    DefinitionId = definition.Id,
                    Index = index,
                    ContentIndex = contentIndex,
                    Origin = origin,
                });
                commands.AddSharedComponent(location, new LocationId { Index = index });

                var slots = commands.AddBuffer<SpawnSlotState>(location);
                for (int zone = 0; zone < definition.SpawnZones.Length; zone++)
                {
                    for (int enemy = 0; enemy < definition.SpawnZones[zone].Count; enemy++)
                    {
                        slots.Add(new SpawnSlotState { Zone = zone, AliveEnemy = Entity.Null, RespawnTick = 1 });
                    }
                }

                CreateWalls(ref commands, ref colliders, ref definition, origin, index);
                registryEntries.Add(new LocationEntry { Location = location });
            }

            var observed = commands.CreateEntity();
            commands.AddComponent(observed, new ObservedGroup { Group = Entity.Null });

            var wallet = commands.CreateEntity();
            commands.AddComponent(wallet, new PlayerWallet { Gold = SystemAPI.GetSingleton<EconomyRules>().StartingGold });

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private void CreateWalls(ref EntityCommandBuffer commands, ref ColliderLibraryEditor colliders, ref LocationBlob definition, float2 origin, int index)
        {
            var size = definition.Size;
            for (int y = 0; y < size.y; y++)
            {
                int x = 0;
                while (x < size.x)
                {
                    if (definition.Walkable[y * size.x + x])
                    {
                        x++;
                        continue;
                    }

                    // A run never holds both kinds: a shot is stopped by the one and flies over the other.
                    int runStart = x;
                    bool isDeepWater = definition.IsDeepWater[y * size.x + x];
                    while (x < size.x && !definition.Walkable[y * size.x + x] && definition.IsDeepWater[y * size.x + x] == isDeepWater)
                    {
                        x++;
                    }

                    int runLength = x - runStart;
                    var center = new float2(runStart + runLength * 0.5f, y + 0.5f);
                    CreateWall(ref commands, ref colliders, origin + center, new float2(runLength, 1f), isDeepWater ? CollisionLayers.Water : CollisionLayers.Wall, index);
                }
            }

            // Boundary: one unit thick just outside the map; top and bottom also cover the corners.
            var half = (float2)size * 0.5f;
            CreateWall(ref commands, ref colliders, origin + new float2(half.x, -0.5f), new float2(size.x + 2f, 1f), CollisionLayers.Wall, index);
            CreateWall(ref commands, ref colliders, origin + new float2(half.x, size.y + 0.5f), new float2(size.x + 2f, 1f), CollisionLayers.Wall, index);
            CreateWall(ref commands, ref colliders, origin + new float2(-0.5f, half.y), new float2(1f, size.y), CollisionLayers.Wall, index);
            CreateWall(ref commands, ref colliders, origin + new float2(size.x + 0.5f, half.y), new float2(1f, size.y), CollisionLayers.Wall, index);
        }

        private void CreateWall(ref EntityCommandBuffer commands, ref ColliderLibraryEditor colliders, float2 worldCenter, float2 boxSize, uint layer, int index)
        {
            var wall = commands.CreateEntity(_wallArchetype);
            commands.SetComponent(wall, LocalTransform.FromPosition(new float3(worldCenter, 0f)));
            commands.SetComponent(wall, new PhysicsCollider { Value = colliders.GetWallBox(boxSize, layer) });
            commands.SetSharedComponent(wall, new LocationId { Index = index });
        }
    }
}
