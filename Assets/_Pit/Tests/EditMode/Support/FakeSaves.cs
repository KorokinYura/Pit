using System;
using System.Collections.Generic;
using Pit.Save;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A save service with no world and no file: it counts what it was asked and throws what a test sets. Like a file
    /// store, a save set aside makes its backup the save: the next load returns <see cref="BackupReport"/> (null: there
    /// was no backup), or fails again when <see cref="IsBackupBroken"/>.
    /// </summary>
    public sealed class FakeSaves : ISaveService
    {
        private const string SavePath = "saves/save.json";

        public int Loads { get; private set; }

        public int Saves { get; private set; }

        public int Copies { get; private set; }

        public int SetAsides { get; private set; }

        /// <summary>How often it was asked to set the slot's old files aside before a new game's first save.</summary>
        public int SetAsideChecks { get; private set; }

        public SaveLoadReport? Report { get; set; }

        /// <summary>What the load of the backup returns once the save is set aside.</summary>
        public SaveLoadReport? BackupReport { get; set; }

        /// <summary>The backup can't be read either: the load after the set-aside fails as the first did.</summary>
        public bool IsBackupBroken { get; set; }

        public Exception? LoadError { get; set; }

        public Exception? SaveError { get; set; }

        public Exception? CopyError { get; set; }

        public Exception? SetAsideError { get; set; }

        public void Save()
        {
            Saves++;
            if (SaveError != null)
            {
                throw SaveError;
            }
        }

        public SaveLoadReport? Load()
        {
            Loads++;
            if (LoadError != null)
            {
                throw LoadError;
            }

            return Report;
        }

        public string KeepUnrepairedCopy()
        {
            Copies++;
            if (CopyError != null)
            {
                throw CopyError;
            }

            return SavePath + ".before-repair";
        }

        public IReadOnlyList<string> SetAsideBeforeNewGame()
        {
            SetAsideChecks++;
            return SetAsideError != null ? throw SetAsideError : Array.Empty<string>();
        }

        public string SetAsideUnreadable()
        {
            SetAsides++;
            if (SetAsideError != null)
            {
                throw SetAsideError;
            }

            if (!IsBackupBroken || SetAsides > 1)
            {
                // Once the broken save is moved, the backup (if any) is the save; a second set-aside leaves none.
                LoadError = null;
                Report = SetAsides > 1 ? null : BackupReport;
            }

            return SetAsides > 1 ? $"{SavePath}.broken.{SetAsides}" : SavePath + ".broken";
        }
    }
}
