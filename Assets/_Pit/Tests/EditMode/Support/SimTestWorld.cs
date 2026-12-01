using System;
using System.Collections.Generic;
using System.Reflection;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A World with every Pit.Sim, Unity Physics and Unity Transforms system and the core singletons.
    /// Each Tick runs exactly one fixed step.
    /// </summary>
    public sealed class SimTestWorld : IDisposable
    {
        private readonly FixedStepSimulationSystemGroup _fixedStep;
        private readonly float _deltaTime;
        private readonly BlobAssetReference<ContentBlob> _content;
        private double _elapsedTime;

        public SimTestWorld(ContentDefinitions? content = null, uint seed = 1)
        {
            World = new World("SimTest");
            EntityManager = World.EntityManager;

            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(World, FindSystems());

            // Without a rate manager the group runs exactly once per Update, so one Tick is one fixed step.
            _fixedStep = World.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>();
            _fixedStep.RateManager = null;

            var testConfig = new TestConfig();
            var config = testConfig.CreateSimConfig();
            _deltaTime = 1f / config.TicksPerSecond;

            CreateSingleton(new SimClock());
            CreateSingleton(new PersistentIdAllocator { NextValue = 1 });
            CreateSingleton(new SimRandom { Value = new Unity.Mathematics.Random(seed) });
            CreateSingleton(config);
            CreateSingleton(testConfig.CreateStatRules());

            var physicsStep = PhysicsStep.Default;
            physicsStep.Gravity = float3.zero;
            CreateSingleton(physicsStep);

            _content = new ContentBlobBuilder().Build(content ?? new TestContent().Create());
            CreateSingleton(new ContentDatabase { Blob = _content });
        }

        public World World { get; }

        public EntityManager EntityManager { get; }

        public uint CurrentTick => GetSingleton<SimClock>().Tick;

        public void Tick(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                _elapsedTime += _deltaTime;
                World.SetTime(new TimeData(_elapsedTime, _deltaTime));
                _fixedStep.Update();
            }

            // Tests read results right away, including the physics world.
            EntityManager.CompleteAllTrackedJobs();
        }

        public T GetSingleton<T>() where T : unmanaged, IComponentData
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.GetSingleton<T>();
        }

        public int CountEntitiesWith<T>()
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.CalculateEntityCount();
        }

        /// <summary>The location entity created from the content definition with this key.</summary>
        public Entity GetLocation(string key)
        {
            var id = new ContentId(key);
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var entities = query.ToEntityArray(Unity.Collections.Allocator.Temp);
            foreach (var entity in entities)
            {
                if (EntityManager.GetComponentData<Location>(entity).DefinitionId == id)
                {
                    return entity;
                }
            }

            throw new ArgumentException($"No location '{key}' exists. Tick at least once so locations are created.", nameof(key));
        }

        public float2 ToWorld(string locationKey, float2 localPosition)
        {
            return EntityManager.GetComponentData<Location>(GetLocation(locationKey)).Origin + localPosition;
        }

        /// <summary>An entity with base/final stats, health, an empty modifier buffer and StatsDirty enabled.</summary>
        public Entity CreateStatEntity(int maxHp, int currentHp)
        {
            var stats = new StatBlock { MaxHp = maxHp, AttackSpeed = 100, MoveSpeed = 100 };
            var entity = EntityManager.CreateEntity(typeof(BaseStats), typeof(FinalStats), typeof(Health), typeof(StatsDirty));
            EntityManager.SetComponentData(entity, new BaseStats { Value = stats });
            EntityManager.SetComponentData(entity, new FinalStats { Value = stats });
            EntityManager.SetComponentData(entity, new Health { Current = currentHp });
            EntityManager.AddBuffer<StatModifier>(entity);
            return entity;
        }

        public void Dispose()
        {
            World.Dispose();
            _content.Dispose();
        }

        private void CreateSingleton<T>(T value) where T : unmanaged, IComponentData
        {
            var entity = EntityManager.CreateEntity(typeof(T));
            EntityManager.SetComponentData(entity, value);
        }

        private static List<Type> FindSystems()
        {
            var assemblies = new HashSet<Assembly>
            {
                typeof(SimClockSystem).Assembly,
                typeof(PhysicsSystemGroup).Assembly,
                typeof(LocalTransform).Assembly,
            };

            // A system is attached to its [UpdateInGroup] parent only if that parent is in the same list,
            // so the Unity.Entities groups our systems and Unity Physics live in are added explicitly, together with
            // the command buffer systems they order against.
            var systems = new List<Type>
            {
                typeof(FixedStepSimulationSystemGroup),
                typeof(BeginSimulationEntityCommandBufferSystem),
                typeof(BeginFixedStepSimulationEntityCommandBufferSystem),
                typeof(EndFixedStepSimulationEntityCommandBufferSystem),
            };
            foreach (var system in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
            {
                if (assemblies.Contains(system.Assembly))
                {
                    systems.Add(system);
                }
            }

            return systems;
        }
    }
}
