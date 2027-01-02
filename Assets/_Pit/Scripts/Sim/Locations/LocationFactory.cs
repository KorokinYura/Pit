using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// The archetypes of what a location has many of, made once in the OnCreate of a system that uses <see cref="LocationFactory"/>.
    /// </summary>
    public struct LocationArchetypes
    {
        public EntityArchetype Wall;
        public EntityArchetype Npc;
        public EntityArchetype Passage;

        public LocationArchetypes(EntityManager entities)
        {
            // A wall is created with its whole archetype (PhysicsWorldIndex keeps its default 0, LocationId gets its
            // value after): at most one chunk move per wall (setting its LocationId) instead of four archetype moves.
            Span<ComponentType> wallTypes = stackalloc ComponentType[4];
            wallTypes[0] = ComponentType.ReadWrite<LocalTransform>();
            wallTypes[1] = ComponentType.ReadWrite<PhysicsCollider>();
            wallTypes[2] = ComponentType.ReadWrite<PhysicsWorldIndex>();
            wallTypes[3] = ComponentType.ReadWrite<LocationId>();
            Wall = entities.CreateArchetype(wallTypes);
            Span<ComponentType> placeTypes = stackalloc ComponentType[3];
            placeTypes[0] = ComponentType.ReadWrite<Npc>();
            placeTypes[1] = ComponentType.ReadWrite<LocalTransform>();
            placeTypes[2] = ComponentType.ReadWrite<LocationId>();
            Npc = entities.CreateArchetype(placeTypes);
            placeTypes[0] = ComponentType.ReadWrite<Passage>();
            Passage = entities.CreateArchetype(placeTypes);
        }
    }

    /// <summary>
    /// Records the making of one location into a command buffer: the location entity, frozen unless nothing ever freezes, its spawn
    /// slots (one per enemy of every zone), static wall bodies (one box per horizontal run of blocked cells of one kind, tall or low,
    /// plus four boundary walls; boxes of one size and layer share a collider), its NPCs and passages. Its origin is
    /// (index * LocationSpacing, 0). An ordinary location's slots are due at once, a boss location's wait for ever until a run
    /// makes them due. The caller puts it into the registry, at that index. Built in OnUpdate.
    /// </summary>
    public struct LocationFactory
    {
        private EntityCommandBuffer _commands;
        private ColliderLibraryEditor _colliders;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly LocationArchetypes _archetypes;
        private readonly float _spacing;
        private readonly bool _startsFrozen;

        public LocationFactory(EntityCommandBuffer commands, ColliderLibraryEditor colliders, BlobAssetReference<ContentBlob> content, in LocationArchetypes archetypes, in SimConfig config)
        {
            _commands = commands;
            _colliders = colliders;
            _content = content;
            _archetypes = archetypes;
            _spacing = config.LocationSpacing;
            // No enemy is made before a group comes: the slots are due and wait for FreezeLocationsSystem's thaw.
            _startsFrozen = config.FreezeDelayTicks > 0;
        }

        /// <summary>Makes the location; the entity can be stored at once and read after the playback.</summary>
        public Entity Create(int contentIndex, int index, out Location location)
        {
            ref var definition = ref _content.Value.Locations[contentIndex];
            location = new Location
            {
                DefinitionId = definition.Id,
                Index = index,
                ContentIndex = contentIndex,
                Origin = new float2(index * _spacing, 0f),
            };
            var entity = _commands.CreateEntity();
            _commands.AddComponent(entity, location);
            _commands.AddSharedComponent(entity, new LocationId { Index = index });
            _commands.AddComponent<LocationRest>(entity);
            _commands.AddComponent<Frozen>(entity);
            _commands.SetComponentEnabled<Frozen>(entity, _startsFrozen);
            if (definition.IsBossLocation)
            {
                _commands.AddComponent<BossRun>(entity);
                _commands.SetComponentEnabled<BossRun>(entity, false);
            }

            FillSlots(_commands.AddBuffer<SpawnSlotState>(entity), ref definition, definition.IsBossLocation ? SpawnSlotState.Never : 1);
            CreateWalls(ref definition, location);
            CreateNpcs(ref definition, location);
            CreatePassages(ref definition, location);
            return entity;
        }

        /// <summary>Frees every slot of the location, each to spawn from <paramref name="tick"/> on.</summary>
        public void SetSlotsDue(Entity entity, int contentIndex, uint tick)
        {
            FillSlots(_commands.SetBuffer<SpawnSlotState>(entity), ref _content.Value.Locations[contentIndex], tick);
        }

        private void FillSlots(DynamicBuffer<SpawnSlotState> slots, ref LocationBlob definition, uint respawnTick)
        {
            for (int zone = 0; zone < definition.SpawnZones.Length; zone++)
            {
                for (int enemy = 0; enemy < definition.SpawnZones[zone].Count; enemy++)
                {
                    slots.Add(new SpawnSlotState { Zone = zone, AliveEnemy = Entity.Null, RespawnTick = respawnTick });
                }
            }
        }

        private void CreateNpcs(ref LocationBlob definition, in Location location)
        {
            for (int i = 0; i < definition.Npcs.Length; i++)
            {
                ref var npc = ref definition.Npcs[i];
                var entity = _commands.CreateEntity(_archetypes.Npc);
                _commands.SetComponent(entity, new Npc { DefinitionId = npc.Id, Faces = npc.Faces });
                _commands.SetComponent(entity, LocalTransform.FromPosition(new float3(location.Origin + npc.Cell + 0.5f, 0f)));
                _commands.SetSharedComponent(entity, new LocationId { Index = location.Index });
            }
        }

        private void CreatePassages(ref LocationBlob definition, in Location location)
        {
            for (int i = 0; i < definition.Passages.Length; i++)
            {
                ref var passage = ref definition.Passages[i];
                var entity = _commands.CreateEntity(_archetypes.Passage);
                _commands.SetComponent(entity, new Passage { Target = passage.Target, Area = passage.Area, IsFoundByWalking = passage.IsFoundByWalking, Index = i });
                _commands.SetComponent(entity, LocalTransform.FromPosition(new float3(location.Origin + passage.Position, 0f)));
                _commands.SetSharedComponent(entity, new LocationId { Index = location.Index });
            }
        }

        private void CreateWalls(ref LocationBlob definition, in Location location)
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
                    CreateWall(location, center, new float2(runLength, 1f), isLow ? CollisionLayers.Low : CollisionLayers.Wall);
                }
            }

            // Boundary: one unit thick just outside the map; top and bottom also cover the corners.
            var half = (float2)size * 0.5f;
            CreateWall(location, new float2(half.x, -0.5f), new float2(size.x + 2f, 1f), CollisionLayers.Wall);
            CreateWall(location, new float2(half.x, size.y + 0.5f), new float2(size.x + 2f, 1f), CollisionLayers.Wall);
            CreateWall(location, new float2(-0.5f, half.y), new float2(1f, size.y), CollisionLayers.Wall);
            CreateWall(location, new float2(size.x + 0.5f, half.y), new float2(1f, size.y), CollisionLayers.Wall);
        }

        private void CreateWall(in Location location, float2 center, float2 boxSize, uint layer)
        {
            var wall = _commands.CreateEntity(_archetypes.Wall);
            _commands.SetComponent(wall, LocalTransform.FromPosition(new float3(location.Origin + center, 0f)));
            _commands.SetComponent(wall, new PhysicsCollider { Value = _colliders.GetWallBox(boxSize, layer) });
            _commands.SetSharedComponent(wall, new LocationId { Index = location.Index });
        }
    }
}
