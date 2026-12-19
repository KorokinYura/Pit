using System.Linq;
using NUnit.Framework;

namespace Pit.Analyzers.Tests
{
    public sealed class WorldWriteAnalyzerTests
    {
        private const string Writes = @"
using System;
using Unity.Entities;

public struct Health : IComponentData { public int Current; }
public sealed class Portrait { }

public sealed class Window
{
    private EntityManager _entities;
    private CommandBufferSingleton _singleton;

    public void Write(Entity entity)
    {
        _entities.CreateEntity(); // hit
        _entities.DestroyEntity(entity); // hit
        _entities.Instantiate(entity); // hit
        _entities.AddComponent<Health>(entity); // hit
        _entities.AddBuffer<Health>(entity); // hit
        _entities.RemoveComponent<Health>(entity); // hit
        _entities.SetComponentData(entity, new Health()); // hit
        _entities.SetComponentEnabled<Health>(entity, true); // hit
        _entities.SetSharedComponent(entity, new Health()); // hit
        _entities.SetComponentData(entity, new Portrait()); // hit
        EntityManagerManagedComponentExtensions.AddComponentData(_entities, entity, new Portrait()); // hit
        _entities.FutureWrite(entity); // hit
    }

    public void WriteThroughHandles(Entity entity, bool isReadOnly)
    {
        _entities.GetBuffer<Health>(entity); // hit
        _entities.GetBuffer<Health>(entity, false); // hit
        _entities.GetBuffer<Health>(entity, isReadOnly); // hit
        _entities.GetComponentTypeHandle<Health>(false); // hit
        _entities.GetBufferTypeHandle<Health>(false); // hit
    }

    public void Record(Entity entity, EntityCommandBuffer given, EntityCommandBuffer.ParallelWriter writer)
    {
        using var commands = new EntityCommandBuffer(2); // hit
        commands.CreateEntity(); // hit
        commands.AddComponent(entity, new Health()); // hit
        commands.SetComponent(entity, new Portrait()); // hit
        commands.FutureWrite(entity); // hit
        commands.Playback(_entities); // hit
        writer.DestroyEntity(0, entity); // hit
        var ofASystem = _singleton.CreateCommandBuffer(); // hit
    }

    public Action<Entity> Delegate() => _entities.DestroyEntity; // hit

    public Action Lambda(Entity entity) => () => _entities.DestroyEntity(entity); // hit
}";

        private const string Reads = @"
using Unity.Entities;
using UnityEngine;

public struct Health : IComponentData { public int Current; }
public sealed class Portrait { }
public sealed class Icon : Component { }

public sealed class Window
{
    private EntityManager _entities;
    private EntityCommandBuffer _commands;

    public void Read(Entity entity)
    {
        _entities.CreateEntityQuery();
        _entities.GetComponentData<Health>(entity);
        _entities.GetComponentData<Portrait>(entity);
        _entities.HasComponent<Health>(entity);
        _entities.Exists(entity);
        _entities.GetBuffer<Health>(entity, true);
        _entities.GetBuffer<Health>(entity, isReadOnly: true);
        _entities.GetComponentTypeHandle<Health>(true);
        _entities.GetBufferTypeHandle<Health>(true);
        _entities.CompleteDependencyBeforeRO<Health>();
        uint version = _entities.GlobalSystemVersion;
        bool isEmpty = _commands.IsEmpty;
    }

    public void Draw(GameObject prefab)
    {
        var view = Object.Instantiate(prefab);
        view.AddComponent<Icon>();
        Object.Destroy(view);
    }

    public void OwnMethods()
    {
        CreateEntity();
        SetComponentData(1);
    }

    private void CreateEntity() { }
    private void SetComponentData(int value) { }
}";

        [TestCase("Pit.UI")]
        [TestCase("Pit.Presentation")]
        [TestCase("Pit.DevTools")]
        public void Write_FromTheReadingAssemblies_IsReported(string assembly)
        {
            new AnalyzedCode(new WorldWriteAnalyzer(), assembly, Writes).AssertHits("PIT0002");
        }

        [TestCase("Pit.Sim")]
        [TestCase("Pit.Commands")]
        [TestCase("Pit.Save")]
        [TestCase("Pit.Tests.EditMode")]
        [TestCase("Unity.Entities.Hybrid")]
        public void Write_FromOtherAssemblies_IsAllowed(string assembly)
        {
            new AnalyzedCode(new WorldWriteAnalyzer(), assembly, Writes).AssertNoHits();
        }

        [Test]
        public void ReadsAndUnitysOwnInstantiate_AreAllowed()
        {
            new AnalyzedCode(new WorldWriteAnalyzer(), "Pit.UI", Reads).AssertNoHits();
        }

        [Test]
        public void Write_InGeneratedCode_IsAllowed()
        {
            new AnalyzedCode(new WorldWriteAnalyzer(), "Pit.UI", Writes, "Source.g.cs").AssertNoHits();
        }

        [Test]
        public void Message_NamesTheCall()
        {
            var code = new AnalyzedCode(new WorldWriteAnalyzer(), "Pit.UI", Writes);

            Assert.That(code.Messages, Has.Some.StartsWith("EntityManager.CreateEntity "));
            Assert.That(code.Messages, Has.Some.StartsWith("EntityManager.GetBuffer without isReadOnly: true "));
            Assert.That(code.Messages.Count(message => message.StartsWith("new EntityCommandBuffer ")), Is.EqualTo(1));
        }
    }
}
