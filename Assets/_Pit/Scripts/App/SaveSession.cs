using System;
using Pit.Commands;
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
    /// the application quits.
    /// - A save that can't be read or comes from a newer version is moved aside (save.json.broken) and its backup is
    ///   loaded instead, or a new save starts (Yura, 2026-12-03); telling the player in the UI comes with Plan 05, until
    ///   then it is logged.
    /// - A save the load had to repair (warnings) is copied first, since the quit save writes the repaired state over it.
    /// - Every write keeps the replaced save as a backup (FileSaveStore).
    /// - If the save can be neither loaded nor moved aside, or the copy fails, it is never overwritten this session.
    /// - Player commands sent before the load (a click in the first frames) wait for it (SimRequestWriter.Hold), so the
    ///   load always finds a world without characters; they are let through once the load is done, whatever its outcome,
    ///   and <see cref="LoadStatus"/> says then whether the save was left on disk unread.
    ///   If the player state never appears (for example a broken bake of the Simulation subscene), the load never runs
    ///   and commands stay held for the whole session.
    /// Saving only at quit misses crashes and mobile apps killed while suspended: saving from the hub UI, and on pause,
    /// comes with Plan 05.
    /// </summary>
    public sealed class SaveSession : ITickable, IInitializable, IDisposable
    {
        private enum LoadOutcome
        {
            Loaded,
            /// <summary>The save was unreadable and is moved aside; there may be a backup to load.</summary>
            SetAside,
            /// <summary>The save is left where it is and must not be overwritten.</summary>
            Failed,
        }

        private readonly World _world;
        private readonly ISaveService _saves;
        private readonly SimRequestWriter _requests;
        private readonly LoadStatus _status;
        private bool _hasTriedLoad;
        private bool _canSave;

        public SaveSession(World world, ISaveService saves, SimRequestWriter requests, LoadStatus status)
        {
            _world = world;
            _saves = saves;
            _requests = requests;
            _status = status;
        }

        public void Initialize()
        {
            _requests.Hold();
            Application.quitting += SaveIfLoaded;
        }

        public void Tick()
        {
            if (_hasTriedLoad || !HasPlayerState())
            {
                return;
            }

            _hasTriedLoad = true;
            bool isUnread = true;
            try
            {
                _canSave = Load(out isUnread);
            }
            finally
            {
                _status.Finish(isUnread, _canSave);
                _requests.Release();
            }
        }

        public void Dispose()
        {
            Application.quitting -= SaveIfLoaded;
        }

        /// <summary>Saves, unless the save has not been loaded successfully this session (Application.quitting calls it).</summary>
        public void SaveIfLoaded()
        {
            TrySave();
        }

        /// <summary>
        /// Save and quit's save (decision 69; Task 24 completes it): saves as <see cref="SaveIfLoaded"/> does. True when it
        /// wrote, or when this session never saves (nothing is lost by quitting); false when the write failed.
        /// </summary>
        public bool TrySave()
        {
            if (!_canSave)
            {
                return true;
            }

            if (!_world.IsCreated)
            {
                Debug.LogError("Save: the simulation world was gone before the quit save; this session's progress is not saved.");
                return false;
            }

            try
            {
                _saves.Save();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: saving failed; the last save is still on disk, as the save or its .bak backup. {exception}");
                return false;
            }
        }

        /// <summary>Quit without saving: no save from now on, the quit's included.</summary>
        public void StopSaving()
        {
            _canSave = false;
        }

        /// <summary>Loads the save, or its backup; returns whether the quit may write the save.</summary>
        /// <param name="isUnread">The save is left on disk unread: neither loaded nor set aside.</param>
        private bool Load(out bool isUnread)
        {
            var outcome = TryLoad(out var report);
            if (outcome == LoadOutcome.SetAside)
            {
                // The backup, if there is one, is the save now.
                outcome = TryLoad(out report);
            }

            isUnread = outcome == LoadOutcome.Failed;

            if (outcome != LoadOutcome.Loaded)
            {
                // Saves set aside leave room for a new save; anything else leaves the file alone.
                return outcome == LoadOutcome.SetAside;
            }

            if (report != null && report.Warnings.Count > 0)
            {
                foreach (string warning in report.Warnings)
                {
                    Debug.LogWarning($"Save: {warning}");
                }

                if (!TryKeepUnrepairedCopy())
                {
                    return false;
                }
            }

            return true;
        }

        private bool HasPlayerState()
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<SharedStash>().Build(_world.EntityManager);
            return !query.IsEmpty;
        }

        private LoadOutcome TryLoad(out SaveLoadReport? report)
        {
            report = null;
            try
            {
                report = _saves.Load();
                return LoadOutcome.Loaded;
            }
            catch (Exception exception) when (exception is FormatException || exception is NotSupportedException)
            {
                return SetAside(exception) ? LoadOutcome.SetAside : LoadOutcome.Failed;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: the save could not be loaded and will not be overwritten this session. {exception}");
                return LoadOutcome.Failed;
            }
        }

        private bool SetAside(Exception loadError)
        {
            try
            {
                string asidePath = _saves.SetAsideUnreadable();
                Debug.LogError($"Save: the save could not be loaded; it was moved to {asidePath}, and its backup, if any, is loaded instead. {loadError}");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: the save could not be loaded nor moved aside, so it will not be overwritten this session. {loadError}\n{exception}");
                return false;
            }
        }

        private bool TryKeepUnrepairedCopy()
        {
            try
            {
                string copyPath = _saves.KeepUnrepairedCopy();
                Debug.LogWarning($"Save: the save as it was before these repairs is kept at {copyPath}.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: the repaired save could not be copied first, so it will not be overwritten this session. {exception}");
                return false;
            }
        }
    }
}
