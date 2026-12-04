using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>
    /// Writes request entities into the simulation world on the main thread, one entity per request; the simulation
    /// handles them on its next tick. Each write is a structural change and so a sync point for running jobs, which is
    /// fine for the rare commands a player gives.
    /// </summary>
    public sealed class SimRequestWriter
    {
        private readonly World _world;

        public SimRequestWriter(World world)
        {
            _world = world;
        }

        public void Write<T>(T request) where T : unmanaged, IComponentData
        {
            var entity = _world.EntityManager.CreateEntity(ComponentType.ReadWrite<T>());
            _world.EntityManager.SetComponentData(entity, request);
        }
    }
}
