namespace Pit.Analyzers.Tests
{
    /// <summary>
    /// The part of Unity's API the rules tell apart, with the signatures of Entities 6.6.0. `Future` members stand for a
    /// method a later version may add.
    /// </summary>
    public static class UnityStubs
    {
        public const string Entities = @"
using System;
namespace Unity.Entities
{
    public struct Entity { }
    public struct EntityQuery { }
    public struct EntityArchetype { }
    public struct ComponentType { }
    public struct DynamicBuffer<T> { }
    public struct ComponentTypeHandle<T> { }
    public struct BufferTypeHandle<T> { }
    public struct ComponentLookup<T> { public T this[Entity entity] { get => default; set { } } }
    public interface IComponentData { }
    public interface IBufferElementData { }

    public struct EntityManager
    {
        public uint GlobalSystemVersion => 0;
        public Entity CreateEntity(params ComponentType[] types) => default;
        public EntityArchetype CreateArchetype(params ComponentType[] types) => default;
        public EntityQuery CreateEntityQuery(params ComponentType[] types) => default;
        public void DestroyEntity(Entity entity) { }
        public Entity Instantiate(Entity entity) => default;
        public bool AddComponent<T>(Entity entity) => true;
        public bool AddComponentData<T>(Entity entity, T value) where T : unmanaged => true;
        public DynamicBuffer<T> AddBuffer<T>(Entity entity) => default;
        public bool RemoveComponent<T>(Entity entity) => true;
        public T GetComponentData<T>(Entity entity) where T : unmanaged => default;
        public void SetComponentData<T>(Entity entity, T value) where T : unmanaged { }
        public void SetSharedComponent<T>(Entity entity, T value) where T : unmanaged { }
        public void SetComponentEnabled<T>(Entity entity, bool value) { }
        public void SetEnabled(Entity entity, bool value) { }
        public void SetName(Entity entity, string name) { }
        public bool HasComponent<T>(Entity entity) => true;
        public bool Exists(Entity entity) => true;
        public DynamicBuffer<T> GetBuffer<T>(Entity entity, bool isReadOnly = false) => default;
        public ComponentTypeHandle<T> GetComponentTypeHandle<T>(bool isReadOnly) => default;
        public BufferTypeHandle<T> GetBufferTypeHandle<T>(bool isReadOnly) => default;
        public void CompleteDependencyBeforeRO<T>() { }
        public void FutureWrite(Entity entity) { }
    }

    public static class EntityManagerManagedComponentExtensions
    {
        public static T GetComponentData<T>(this EntityManager manager, Entity entity) where T : class, new() => null;
        public static void SetComponentData<T>(this EntityManager manager, Entity entity, T value) where T : class, new() { }
        public static void AddComponentData<T>(this EntityManager manager, Entity entity, T value) where T : class, new() { }
    }

    public struct EntityCommandBuffer : IDisposable
    {
        public EntityCommandBuffer(int allocator) { }
        public bool IsEmpty => true;
        public Entity CreateEntity() => default;
        public void AddComponent<T>(Entity entity, T value) where T : unmanaged { }
        public void SetComponent<T>(Entity entity, T value) where T : unmanaged { }
        public void FutureWrite(Entity entity) { }
        public void Playback(EntityManager manager) { }
        public ParallelWriter AsParallelWriter() => default;
        public void Dispose() { }

        public struct ParallelWriter
        {
            public void DestroyEntity(int sortKey, Entity entity) { }
        }
    }

    public static class EntityCommandBufferManagedComponentExtensions
    {
        public static void SetComponent<T>(this EntityCommandBuffer commands, Entity entity, T value) where T : class { }
    }

    public struct CommandBufferSingleton
    {
        public EntityCommandBuffer CreateCommandBuffer() => default;
    }

    public struct SystemState { public EntityManager EntityManager => default; }

    public interface ISystem
    {
        void OnCreate(ref SystemState state) { }
        void OnDestroy(ref SystemState state) { }
        void OnUpdate(ref SystemState state) { }
    }

    public abstract class ComponentSystemBase
    {
        public EntityManager EntityManager => default;
        protected virtual void OnCreate() { }
        protected virtual void OnDestroy() { }
    }

    public abstract class SystemBase : ComponentSystemBase { protected abstract void OnUpdate(); }
}";

        public const string Engine = @"
namespace UnityEngine
{
    public class Object
    {
        public static T Instantiate<T>(T original) where T : Object => original;
        public static void Destroy(Object target) { }
    }
    public class Component : Object { }
    public class GameObject : Object { public T AddComponent<T>() where T : Component => null; }
}";
    }
}
