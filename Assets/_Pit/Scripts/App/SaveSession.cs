using System;
using Pit.Save;
using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>
    /// Loads the save once, on the first frame after the simulation's first tick created the player state, and saves when
    /// the application quits. A save that could not be loaded is never overwritten, so a broken or newer file survives
    /// the session (that session's progress is not kept). Saving only at quit misses crashes and mobile apps killed while
    /// suspended: saving from the hub UI, and on pause, comes with Plan 04.
    /// </summary>
    public sealed class SaveSession : ITickable, IInitializable, IDisposable
    {
        private readonly World _world;
        private readonly ISaveService _saves;
        private bool _hasTriedLoad;
        private bool _canSave;

        public SaveSession(World world, ISaveService saves)
        {
            _world = world;
            _saves = saves;
        }

        public void Initialize()
        {
            Application.quitting += SaveIfLoaded;
        }

        public void Tick()
        {
            if (_hasTriedLoad || !HasPlayerState())
            {
                return;
            }

            _hasTriedLoad = true;
            try
            {
                var report = _saves.Load();
                foreach (string warning in report?.Warnings ?? Array.Empty<string>())
                {
                    Debug.LogWarning($"Save: {warning}");
                }

                _canSave = true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: the save could not be loaded and will not be overwritten this session. {exception}");
            }
        }

        public void Dispose()
        {
            Application.quitting -= SaveIfLoaded;
        }

        private bool HasPlayerState()
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<SharedStash>().Build(_world.EntityManager);
            return !query.IsEmpty;
        }

        /// <summary>Saves, unless the save has not been loaded successfully this session (Application.quitting calls it).</summary>
        public void SaveIfLoaded()
        {
            if (_canSave && _world.IsCreated)
            {
                _saves.Save();
            }
        }
    }
}
