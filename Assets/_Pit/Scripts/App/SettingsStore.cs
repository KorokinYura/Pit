using System;
using System.IO;
using Pit.Presentation.Settings;
using Pit.Save;
using UnityEngine;

namespace Pit.App
{
    /// <summary>
    /// Keeps the player's settings in their own file next to the save (<see cref="SaveLocation.SettingsFile"/>), so they
    /// survive a new game and a broken save. A missing file leaves the defaults; an unreadable one logs a warning, keeps
    /// the defaults and is replaced by the next save. Writes go through <see cref="AtomicFile"/>, so a write cut off
    /// leaves the previous file whole; a failed write is logged and the switches still apply for the session.
    /// </summary>
    public sealed class SettingsStore : ISettingsStore
    {
        private readonly string _path;
        private readonly AtomicFile _file;

        public SettingsStore(string path, AtomicFile file)
        {
            _path = path;
            _file = file;
        }

        /// <summary>Copies the saved switches into <paramref name="settings"/>; a switch missing from the file keeps its value.</summary>
        public void Load(DisplaySettings settings)
        {
            if (!File.Exists(_path))
            {
                return;
            }

            var record = new SettingsRecord(settings);
            try
            {
                string json = File.ReadAllText(_path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    throw new ArgumentException("the file is empty");
                }

                JsonUtility.FromJsonOverwrite(json, record);
            }
            catch (Exception exception) when (exception is ArgumentException || IsFileError(exception))
            {
                Debug.LogWarning($"Could not read the settings at {_path} ({exception.Message}); using the defaults.");
                return;
            }

            settings.ShowDamageNumbers = record.ShowDamageNumbers;
            settings.ShowHealNumbers = record.ShowHealNumbers;
        }

        /// <summary>Writes the switches; a failed write is logged, and the switches still apply for this session.</summary>
        public void Save(DisplaySettings settings)
        {
            try
            {
                _file.Write(_path, JsonUtility.ToJson(new SettingsRecord(settings), true), null);
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                Debug.LogWarning($"Could not write the settings to {_path} ({exception.Message}); they apply until the game closes.");
            }
        }

        private bool IsFileError(Exception exception)
        {
            return exception is IOException || exception is UnauthorizedAccessException;
        }

        /// <summary>The file's shape: public fields, since <see cref="JsonUtility"/> skips properties.</summary>
        [Serializable]
        private sealed class SettingsRecord
        {
            public bool ShowDamageNumbers;
            public bool ShowHealNumbers;

            public SettingsRecord(DisplaySettings settings)
            {
                ShowDamageNumbers = settings.ShowDamageNumbers;
                ShowHealNumbers = settings.ShowHealNumbers;
            }
        }
    }
}
