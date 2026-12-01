using Pit.Sim.Core;
using Unity.Entities;

namespace Pit.Sim.Physics
{
    /// <summary>Owns the collider library: creates the singleton and disposes every stored collider on shutdown.</summary>
    [UpdateInGroup(typeof(SimCommandGroup), OrderFirst = true)]
    public partial struct ColliderLibrarySystem : ISystem
    {
        private Entity _library;

        public void OnCreate(ref SystemState state)
        {
            _library = state.EntityManager.CreateEntity(typeof(ColliderLibrary));
            state.EntityManager.AddBuffer<ColliderLibraryEntry>(_library);
            state.EntityManager.SetName(_library, "ColliderLibrary");

            // Nothing to do per tick; the system exists for its lifetime hooks.
            state.Enabled = false;
        }

        public void OnDestroy(ref SystemState state)
        {
            if (!state.EntityManager.Exists(_library))
            {
                return;
            }

            var entries = state.EntityManager.GetBuffer<ColliderLibraryEntry>(_library);
            for (int i = 0; i < entries.Length; i++)
            {
                entries[i].Collider.Dispose();
            }

            entries.Clear();
        }
    }
}
