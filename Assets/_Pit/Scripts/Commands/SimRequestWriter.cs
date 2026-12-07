using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>
    /// Writes request entities into the simulation world on the main thread, one entity per request; the simulation
    /// handles them on its next tick. Each write is a structural change and so a sync point for running jobs, which is
    /// fine for the rare commands a player gives. Every command sender writes through it.
    /// While held (the save session holds it until the save is loaded), requests are written disabled
    /// (<see cref="Disabled"/> plus <see cref="HeldRequest"/>), so no system sees them; <see cref="Release"/> enables them
    /// for the next tick. The hold itself is the <see cref="CommandHold"/> singleton in the world.
    /// </summary>
    public sealed class SimRequestWriter
    {
        private readonly World _world;
        private readonly EntityQuery _hold;
        private readonly EntityQuery _held;

        public SimRequestWriter(World world)
        {
            _world = world;
            // Owned by the world and disposed with it.
            _hold = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandHold>());
            _held = world.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<HeldRequest>() },
                Options = EntityQueryOptions.IncludeDisabledEntities,
            });
        }

        public void Write<T>(T request) where T : unmanaged, IComponentData
        {
            var entity = _world.EntityManager.CreateEntity(ComponentType.ReadWrite<T>());
            SetData(entity, request);
            Hold(entity);
        }

        /// <summary>A request that carries a buffer, such as the members of a new group.</summary>
        public void Write<T, TElement>(T request, IReadOnlyList<TElement> elements)
            where T : unmanaged, IComponentData
            where TElement : unmanaged, IBufferElementData
        {
            var entity = _world.EntityManager.CreateEntity(ComponentType.ReadWrite<T>(), ComponentType.ReadWrite<TElement>());
            SetData(entity, request);
            var buffer = _world.EntityManager.GetBuffer<TElement>(entity);
            foreach (var element in elements)
            {
                buffer.Add(element);
            }

            Hold(entity);
        }

        /// <summary>From now on, requests wait until <see cref="Release"/>.</summary>
        public void Hold()
        {
            if (_hold.IsEmpty)
            {
                _world.EntityManager.CreateEntity(ComponentType.ReadWrite<CommandHold>());
            }
        }

        /// <summary>Lets the waiting requests through (the next tick handles them) and writes new ones as usual.</summary>
        public void Release()
        {
            var entities = _world.EntityManager;
            using (var held = _held.ToEntityArray(Allocator.Temp))
            {
                entities.RemoveComponent(held, new ComponentTypeSet(ComponentType.ReadWrite<HeldRequest>(), ComponentType.ReadWrite<Disabled>()));
            }

            entities.DestroyEntity(_hold);
        }

        /// <summary>A tag request (no fields) has no data to set.</summary>
        private void SetData<T>(Entity entity, T request) where T : unmanaged, IComponentData
        {
            if (!ComponentType.ReadWrite<T>().IsZeroSized)
            {
                _world.EntityManager.SetComponentData(entity, request);
            }
        }

        private void Hold(Entity request)
        {
            if (!_hold.IsEmpty)
            {
                _world.EntityManager.AddComponent(request, new ComponentTypeSet(ComponentType.ReadWrite<HeldRequest>(), ComponentType.ReadWrite<Disabled>()));
            }
        }
    }
}
