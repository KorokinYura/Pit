using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Unity.Core;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A World with every Pit.Sim system and the core singletons. Each Tick runs exactly one fixed step.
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

            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(World, FindSimSystems());

            // Without a rate manager the group runs exactly once per Update, so one Tick is one fixed step.
            _fixedStep = World.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>();
            _fixedStep.RateManager = null;

            var config = new TestConfig().CreateSimConfig();
            _deltaTime = 1f / config.TicksPerSecond;

            CreateSingleton(new SimClock());
            CreateSingleton(new PersistentIdAllocator { NextValue = 1 });
            CreateSingleton(new SimRandom { Value = new Unity.Mathematics.Random(seed) });
            CreateSingleton(config);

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

        private static List<Type> FindSimSystems()
        {
            // A system is attached to its [UpdateInGroup] parent only if that parent is in the same list,
            // so the DOTS groups that Pit.Sim groups live in are added explicitly.
            var simAssembly = typeof(SimClockSystem).Assembly;
            var systems = new List<Type> { typeof(FixedStepSimulationSystemGroup) };
            foreach (var system in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
            {
                if (system.Assembly == simAssembly)
                {
                    systems.Add(system);
                }
            }

            return systems;
        }
    }
}
