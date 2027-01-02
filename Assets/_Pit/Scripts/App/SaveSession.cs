using System;
using System.Collections.Generic;
using System.IO;
using Pit.Commands;
using Pit.Presentation.Settings;
using Pit.Save;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Profiling;
using UnityEngine;
using VContainer.Unity;

namespace Pit.App
{
    /// <summary>
    /// Loads the save once, on the first frame after the simulation's first tick created the player state; then saves every
    /// <see cref="GameSettings.AutosaveMinutes"/> of real time (decision 66) and when the application quits.
    /// - A save that can't be read or comes from a newer version is moved aside (save.json.broken) and its backup is
    ///   loaded instead, or a new save starts (Yura, 2026-12-03).
    /// - A save the load had to repair (warnings) is copied first, since the next save writes the repaired state over it.
    /// - Every write keeps the replaced save as a backup (FileSaveStore).
    /// - If the save can be neither loaded nor moved aside, or the copy fails, it is never overwritten this session.
    /// - A new game loads nothing, and leaves the slot's old save alone until its own first save makes that the backup, so
    ///   whoever turns back before it has lost nothing. A game without a character is never written.
    /// - What the load did is posted to <see cref="SaveNotices"/> (at most one notice) before the held commands are let
    ///   through, so the UI's save message is up on the frame <see cref="LoadStatus.IsDone"/> turns true (decision 67).
    /// - Player commands sent before the load (a click in the first frames) wait for it (SimRequestWriter.Hold), so the
    ///   load always finds a world without characters; they are let through once the load is done, whatever its outcome,
    ///   and <see cref="LoadStatus"/> says then whether the save was left on disk unread.
    ///   If the player state never appears (for example a broken bake of the Simulation subscene), the load never runs
    ///   and commands stay held for the whole session.
    /// - The autosave's timer starts at the load and restarts after each save and when the interval changes (read each
    ///   frame; Off never autosaves). The autosave runs in <see cref="LateTick"/>, after the frame's simulation ticks: a due
    ///   one waits for a frame without a tick, so its write and a tick don't share a frame, but at most one frame (a frame
    ///   rate below the tick rate ticks in every frame). No save is written twice in one simulation tick (the quit right
    ///   after an autosave, or Save and quit's save then the quit's): nothing changed between them.
    /// - An entry into a boss location (LastRunStart) is saved at once, in the same frame as its tick and with the autosave off too, so
    ///   that closing the game never gives the key back. A write that fails waits for the next save.
    /// - A failed autosave or save of an entry is posted once a session (later ones only go to the log); a failed save on the way out is always
    ///   posted. The save's time is the "Pit.Save" profiler marker.
    /// Saving only at quit and on a timer misses what happened since the last autosave in a crash.
    /// </summary>
    public sealed class SaveSession : ITickable, ILateTickable, IInitializable, IDisposable
    {
        private const float SecondsPerMinute = 60f;

        private enum LoadOutcome
        {
            Loaded,
            /// <summary>The save was unreadable and is moved aside; there may be a backup to load.</summary>
            SetAside,
            /// <summary>The save is left where it is and must not be overwritten.</summary>
            Failed,
        }

        private readonly ProfilerMarker _saveMarker = new ProfilerMarker("Pit.Save");
        private readonly World _world;
        private readonly ISaveService _saves;
        private readonly SimRequestWriter _requests;
        private readonly LoadStatus _status;
        private readonly SaveNotices _notices;
        private readonly GameSettings _settings;
        private readonly ISaveClock _clock;
        private readonly string _folder;
        private readonly bool _isNewGame;
        // Made at the first save: the world has the player state by then.
        private EntityQuery _simClock;
        private EntityQuery _runStart;
        private bool _hasQueries;
        private bool _hasTriedLoad;
        private bool _canSave;
        // The autosave's timer: when it started and at what interval.
        private float _timerStart;
        private int _timerMinutes;
        // The simulation tick of the last save written; none before the first.
        private uint _savedTick;
        private bool _hasSaved;
        // The slot's files hold this game: it was loaded or saved.
        private bool _hasSave;
        private bool _hasToldWriteFailure;
        // The simulation tick seen at the last LateTick: another one means this frame ticked.
        private uint _seenTick;
        // The LastRunStart seen at the last LateTick: another one means a group went into a boss location.
        private uint _seenRunStart;
        // A due autosave already waited one frame for a frame without a tick.
        private bool _hasWaited;

        /// <param name="folder">The save's folder, which the save message's Open folder opens.</param>
        /// <param name="isNewGame">The slot's save, if any, is not loaded: the first save of this game replaces it.</param>
        public SaveSession(World world, ISaveService saves, SimRequestWriter requests, LoadStatus status, SaveNotices notices, GameSettings settings, ISaveClock clock, string folder, bool isNewGame)
        {
            _world = world;
            _saves = saves;
            _requests = requests;
            _status = status;
            _notices = notices;
            _settings = settings;
            _clock = clock;
            _folder = folder;
            _isNewGame = isNewGame;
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
            SaveNotice? notice = null;
            try
            {
                if (_isNewGame)
                {
                    _canSave = true;
                }
                else
                {
                    _canSave = Load(out notice);
                }
            }
            finally
            {
                _timerStart = _clock.Now;
                _timerMinutes = _settings.AutosaveMinutes;
                // Before the release: the UI sees the notice on the frame the load is done.
                notice ??= _canSave ? null : new SaveNotice(SaveNoticeKind.NotSaving, _folder);
                if (notice != null)
                {
                    _notices.Post(notice);
                }

                _status.Finish(_canSave);
                _requests.Release();
            }
        }

        /// <summary>The autosave, after the frame's simulation ticks.</summary>
        public void LateTick()
        {
            if (!_hasTriedLoad || !_world.IsCreated)
            {
                return;
            }

            uint tick = CurrentTick();
            bool isTickFrame = tick != _seenTick;
            _seenTick = tick;
            uint runStart = RunStart();
            if (runStart != _seenRunStart)
            {
                _seenRunStart = runStart;
                WriteUnasked();
                return;
            }

            Autosave(isTickFrame);
        }

        public void Dispose()
        {
            Application.quitting -= SaveIfLoaded;
        }

        /// <summary>Saves, unless the save has not been loaded successfully this session (Application.quitting calls it).</summary>
        public void SaveIfLoaded()
        {
            TryWrite(out _);
        }

        /// <summary>
        /// The save on the way out, to the desktop or the menu (decision 69): true when it wrote, when nothing changed since
        /// the last save (no tick passed), or when this session never saves (nothing is lost by leaving); false when the
        /// write failed, which is posted.
        /// </summary>
        /// <param name="exit">What the message of a failed save offers to do without saving.</param>
        public bool TrySave(SaveNoticeExit exit)
        {
            if (TryWrite(out string reason))
            {
                return true;
            }

            _notices.Post(new SaveNotice(SaveNoticeKind.WriteFailed, _folder, reason: reason, exit: exit, hasSave: _hasSave));
            return false;
        }

        /// <summary>Out without saving: no save from now on, the quit's included.</summary>
        public void StopSaving()
        {
            _canSave = false;
        }

        /// <param name="isTickFrame">The simulation ticked in this frame.</param>
        private void Autosave(bool isTickFrame)
        {
            float now = _clock.Now;
            int minutes = _settings.AutosaveMinutes;
            if (minutes != _timerMinutes)
            {
                _timerMinutes = minutes;
                _timerStart = now;
                _hasWaited = false;
                return;
            }

            if (minutes == 0 || !_canSave || now - _timerStart < minutes * SecondsPerMinute)
            {
                return;
            }

            if (isTickFrame && !_hasWaited)
            {
                _hasWaited = true;
                return;
            }

            _hasWaited = false;
            _timerStart = now;
            WriteUnasked();
        }

        /// <summary>A save nobody asked for: its failure is told once a session.</summary>
        private void WriteUnasked()
        {
            if (!TryWrite(out string reason) && !_hasToldWriteFailure)
            {
                _hasToldWriteFailure = true;
                _notices.Post(new SaveNotice(SaveNoticeKind.WriteFailed, _folder, reason: reason, hasSave: _hasSave));
            }
        }

        /// <summary>Writes the save; true also when there is nothing to write (the session never saves, no character yet, or no tick since the last save).</summary>
        /// <param name="reason">Why the write failed; empty when it did not.</param>
        private bool TryWrite(out string reason)
        {
            reason = "";
            if (!_canSave)
            {
                return true;
            }

            if (!_world.IsCreated)
            {
                Debug.LogError("Save: the simulation world was gone before the save; this session's progress is not saved.");
                reason = "The game's world was already gone.";
                return false;
            }

            uint tick = CurrentTick();
            if (!HasCharacter() || (_hasSaved && tick == _savedTick))
            {
                return true;
            }

            try
            {
                if (_isNewGame && !_hasSaved)
                {
                    SetAsideOldSave();
                }

                using (_saveMarker.Auto())
                {
                    _saves.Save();
                }

                _hasSaved = true;
                _hasSave = true;
                _savedTick = tick;
                _timerStart = _clock.Now;
                _hasWaited = false;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: saving failed; what was saved before is still on disk, as the save or its .bak backup. {exception}");
                reason = exception.Message;
                return false;
            }
        }

        /// <summary>Before a new game's first save: what a load would not take would replace a good backup, or be lost as one.</summary>
        private void SetAsideOldSave()
        {
            foreach (string asidePath in _saves.SetAsideBeforeNewGame())
            {
                Debug.LogWarning($"Save: an old save of the slot could not be read or has no character; it was moved to {asidePath} before the new game's first save.");
            }
        }

        private bool HasCharacter()
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<Character>().Build(_world.EntityManager);
            return !query.IsEmpty;
        }

        private uint CurrentTick()
        {
            MakeQueries();
            return _simClock.TryGetSingleton<SimClock>(out var clock) ? clock.Tick : 0u;
        }

        private uint RunStart()
        {
            MakeQueries();
            return _runStart.TryGetSingleton<LastRunStart>(out var start) ? start.Tick : 0u;
        }

        private void MakeQueries()
        {
            if (_hasQueries)
            {
                return;
            }

            _hasQueries = true;
            _simClock = _world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            _runStart = _world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LastRunStart>());
        }

        /// <summary>Loads the save, or its backup; returns whether the session may write the save.</summary>
        /// <param name="notice">What to tell the player; null for a clean load, and for one that leaves the session not saving (told as such by the caller).</param>
        private bool Load(out SaveNotice? notice)
        {
            notice = null;
            var files = new List<string>();
            var outcome = TryLoad(out var report, files);
            bool isSetAside = outcome == LoadOutcome.SetAside;
            if (isSetAside)
            {
                // The backup, if there is one, is the save now.
                outcome = TryLoad(out report, files);
            }

            if (outcome == LoadOutcome.SetAside)
            {
                // The backup was set aside too: a new save starts.
                notice = new SaveNotice(SaveNoticeKind.SetAsideNewGame, _folder, files);
                return true;
            }

            if (outcome == LoadOutcome.Failed)
            {
                // Saves set aside leave room for a new save; anything else leaves the file alone.
                return false;
            }

            _hasSave = report != null;
            var warnings = report != null ? report.Warnings : Array.Empty<string>();
            if (warnings.Count > 0)
            {
                foreach (string warning in warnings)
                {
                    Debug.LogWarning($"Save: {warning}");
                }

                if (!TryKeepUnrepairedCopy(files))
                {
                    notice = new SaveNotice(SaveNoticeKind.NotSaving, _folder, files, warnings);
                    return false;
                }
            }

            if (isSetAside)
            {
                // No report: there was no backup.
                notice = report != null
                    ? new SaveNotice(SaveNoticeKind.SetAsideBackupLoaded, _folder, files, warnings)
                    : new SaveNotice(SaveNoticeKind.SetAsideNewGame, _folder, files);
            }
            else if (warnings.Count > 0)
            {
                notice = new SaveNotice(SaveNoticeKind.Repaired, _folder, files, warnings);
            }

            return true;
        }

        private bool HasPlayerState()
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<SharedStash>().Build(_world.EntityManager);
            return !query.IsEmpty;
        }

        /// <param name="files">Gets the name of a save it sets aside.</param>
        private LoadOutcome TryLoad(out SaveLoadReport? report, List<string> files)
        {
            report = null;
            try
            {
                report = _saves.Load();
                return LoadOutcome.Loaded;
            }
            catch (Exception exception) when (exception is FormatException || exception is NotSupportedException)
            {
                return SetAside(exception, files) ? LoadOutcome.SetAside : LoadOutcome.Failed;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: the save could not be loaded and will not be overwritten this session. {exception}");
                return LoadOutcome.Failed;
            }
        }

        private bool SetAside(Exception loadError, List<string> files)
        {
            try
            {
                string asidePath = _saves.SetAsideUnreadable();
                files.Add(Path.GetFileName(asidePath));
                Debug.LogError($"Save: the save could not be loaded; it was moved to {asidePath}, and its backup, if any, is loaded instead. {loadError}");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"Save: the save could not be loaded nor moved aside, so it will not be overwritten this session. {loadError}\n{exception}");
                return false;
            }
        }

        private bool TryKeepUnrepairedCopy(List<string> files)
        {
            try
            {
                string copyPath = _saves.KeepUnrepairedCopy();
                files.Add(Path.GetFileName(copyPath));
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
