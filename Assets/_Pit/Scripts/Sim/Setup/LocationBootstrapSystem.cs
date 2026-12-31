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
    /// Creates every location from content once: the location entity, frozen unless nothing ever freezes, its spawn slots (one per enemy of every zone), static wall bodies
    /// (one box per horizontal run of blocked cells of one kind, tall or low, plus four boundary walls;
    /// boxes of one size and layer share a collider), its NPCs and passages, then the
    /// registry, a new game's opened locations, the ObservedGroup singleton (hub view) and the PlayerWallet with the starting gold.
    /// Location i (in content definition order) gets registry index i and origin (i * LocationSpacing, 0).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SimClockSystem))]
    public partial struct LocationBootstrapSystem : ISystem
    {
        private EntityArchetype _wallArchetype;
        private EntityArchetype _npcArchetype;
        private EntityArchetype _passageArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<StartLocation>();
            state.RequireForUpdate<EconomyRules>();
            // A wall is created with its whole archetype (PhysicsWorldIndex keeps its default 0, LocationId gets its
            // value after): at most one chunk move per wall (setting its LocationId) instead of four archetype moves.
            Span<ComponentType> wallTypes = stackalloc ComponentType[4];
            wallTypes[0] = ComponentType.ReadWrite<LocalTransform>();
            wallTypes[1] = ComponentType.ReadWrite<PhysicsCollider>();
            wallTypes[2] = ComponentType.ReadWrite<PhysicsWorldIndex>();
            wallTypes[3] = ComponentType.ReadWrite<LocationId>();
            _wallArchetype = state.EntityManager.CreateArchetype(wallTypes);
            Span<ComponentType> placeTypes = stackalloc ComponentType[3];
            placeTypes[0] = ComponentType.ReadWrite<Npc>();
            placeTypes[1] = ComponentType.ReadWrite<LocalTransform>();
            placeTypes[2] = ComponentType.ReadWrite<LocationId>();
            _npcArchetype = state.EntityManager.CreateArchetype(placeTypes);
            placeTypes[0] = ComponentType.ReadWrite<Passage>();
            _passageArchetype = state.EntityManager.CreateArchetype(placeTypes);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (SystemAPI.HasSingleton<LocationRegistry>())
            {
                return;
            }

            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var config = SystemAPI.GetSingleton<SimConfig>();
            var spacing = config.LocationSpacing;
            // No enemy is made before a group comes: the slots are due and wait for FreezeLocationsSystem's thaw.
            bool startsFrozen = config.FreezeDelayTicks > 0;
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
                commands.AddComponent<LocationRest>(location);
                commands.AddComponent<Frozen>(location);
                commands.SetComponentEnabled<Frozen>(location, startsFrozen);

                var slots = commands.AddBuffer<SpawnSlotState>(location);
                for (int zone = 0; zone < definition.SpawnZones.Length; zone++)
                {
                    for (int enemy = 0; enemy < definition.SpawnZones[zone].Count; enemy++)
                    {
                        slots.Add(new SpawnSlotState { Zone = zone, AliveEnemy = Entity.Null, RespawnTick = 1 });
                    }
                }

                CreateWalls(ref commands, ref colliders, ref definition, origin, index);
                CreateNpcs(ref commands, ref definition, origin, index);
                CreatePassages(ref commands, ref definition, origin, index);
                registryEntries.Add(new LocationEntry { Location = location });
            }

            CreateOpenedLocations(ref commands, ref content.Value, SystemAPI.GetSingleton<StartLocation>().LocationId);

            var observed = commands.CreateEntity();
            commands.AddComponent(observed, new ObservedGroup { Group = Entity.Null });

            var wallet = commands.CreateEntity();
            commands.AddComponent(wallet, new PlayerWallet { Gold = SystemAPI.GetSingleton<EconomyRules>().StartingGold });

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>What a new game has open: the start location alone, or every location when the config names none.</summary>
        private void CreateOpenedLocations(ref EntityCommandBuffer commands, ref ContentBlob content, ContentId startLocation)
        {
            var entity = commands.CreateEntity();
            commands.AddComponent<OpenedLocations>(entity);
            var opened = commands.AddBuffer<OpenedLocation>(entity);
            if (!startLocation.IsNone)
            {
                opened.Add(new OpenedLocation { LocationId = startLocation });
                return;
            }

            for (int i = 0; i < content.Locations.Length; i++)
            {
                opened.Add(new OpenedLocation { LocationId = content.Locations[i].Id });
            }
        }

        private void CreateNpcs(ref EntityCommandBuffer commands, ref LocationBlob definition, float2 origin, int index)
        {
            for (int i = 0; i < definition.Npcs.Length; i++)
            {
                ref var npc = ref definition.Npcs[i];
                var entity = commands.CreateEntity(_npcArchetype);
                commands.SetComponent(entity, new Npc { DefinitionId = npc.Id, Faces = npc.Faces });
                commands.SetComponent(entity, LocalTransform.FromPosition(new float3(origin + npc.Cell + 0.5f, 0f)));
                commands.SetSharedComponent(entity, new LocationId { Index = index });
            }
        }

        private void CreatePassages(ref EntityCommandBuffer commands, ref LocationBlob definition, float2 origin, int index)
        {
            for (int i = 0; i < definition.Passages.Length; i++)
            {
                ref var passage = ref definition.Passages[i];
                var entity = commands.CreateEntity(_passageArchetype);
                commands.SetComponent(entity, new Passage { Target = passage.Target, Area = passage.Area, IsFoundByWalking = passage.IsFoundByWalking, Index = i });
                commands.SetComponent(entity, LocalTransform.FromPosition(new float3(origin + passage.Position, 0f)));
                commands.SetSharedComponent(entity, new LocationId { Index = index });
            }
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
                    bool isLow = definition.IsLow[y * size.x + x];
                    while (x < size.x && !definition.Walkable[y * size.x + x] && definition.IsLow[y * size.x + x] == isLow)
                    {
                        x++;
                    }

                    int runLength = x - runStart;
                    var center = new float2(runStart + runLength * 0.5f, y + 0.5f);
                    CreateWall(ref commands, ref colliders, origin + center, new float2(runLength, 1f), isLow ? CollisionLayers.Low : CollisionLayers.Wall, index);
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
