using System;
using System.IO;
using Pit.Presentation.Settings;
using Pit.Save;
using UnityEngine;

namespace Pit.App
{
    /// <summary>
    /// Keeps the player's settings in their own file next to the save (<see cref="SaveLocation.SettingsFile"/>), so they
    /// survive a new game and a broken save. A missing file leaves the defaults, and so does a field missing from it (a
    /// file of an older version); an unreadable file logs a warning, keeps the defaults and is replaced by the next save; an
    /// unknown enum value or an autosave interval that is not a choice keeps that field's default, with one warning per
    /// load. Writes go through <see cref="AtomicFile"/>, so a write cut off leaves the previous file whole; a failed write
    /// is logged and the settings still apply for the session.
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

        /// <summary>Copies the saved settings into <paramref name="settings"/>; a field missing from the file or not valid keeps its value.</summary>
        public void Load(GameSettings settings)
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
            settings.ShowRegenNumbers = record.ShowRegenNumbers;
            settings.ShowHelmets = record.ShowHelmets;
            settings.ShakeOnCrit = record.ShakeOnCrit;
            string? kept = null;
            if (Enum.IsDefined(typeof(PathDisplay), record.Paths))
            {
                settings.Paths = (PathDisplay)record.Paths;
            }
            else
            {
                kept = Add(kept, $"Paths {record.Paths}");
            }

            if (Enum.IsDefined(typeof(HealthBarDisplay), record.HealthBars))
            {
                settings.HealthBars = (HealthBarDisplay)record.HealthBars;
            }
            else
            {
                kept = Add(kept, $"HealthBars {record.HealthBars}");
            }

            if (Enum.IsDefined(typeof(WindChoice), record.Wind))
            {
                settings.Wind = (WindChoice)record.Wind;
            }
            else
            {
                kept = Add(kept, $"Wind {record.Wind}");
            }

            if (Enum.IsDefined(typeof(WindowMode), record.Window))
            {
                settings.Window = (WindowMode)record.Window;
            }
            else
            {
                kept = Add(kept, $"Window {record.Window}");
            }

            if (Enum.IsDefined(typeof(StatisticsDisplay), record.Statistics))
            {
                settings.Statistics = (StatisticsDisplay)record.Statistics;
            }
            else
            {
                kept = Add(kept, $"Statistics {record.Statistics}");
            }

            if (settings.IsAutosaveChoice(record.AutosaveMinutes))
            {
                settings.AutosaveMinutes = record.AutosaveMinutes;
            }
            else
            {
                kept = Add(kept, $"AutosaveMinutes {record.AutosaveMinutes}");
            }

            if (kept != null)
            {
                Debug.LogWarning($"The settings at {_path} hold values this version doesn't know ({kept}); those keep their defaults.");
            }
        }

        /// <summary>Writes the settings; a failed write is logged, and the settings still apply for this session.</summary>
        public void Save(GameSettings settings)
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

        private string Add(string? list, string item)
        {
            return list == null ? item : list + ", " + item;
        }

        private bool IsFileError(Exception exception)
        {
            return exception is IOException || exception is UnauthorizedAccessException;
        }

        /// <summary>
        /// The file's shape: public fields, since <see cref="JsonUtility"/> skips properties; enums as numbers, so an unknown
        /// one is seen instead of read as another value.
        /// </summary>
        [Serializable]
        private sealed class SettingsRecord
        {
            public bool ShowDamageNumbers;
            public bool ShowHealNumbers;
            public bool ShowRegenNumbers;
            public int Paths;
            public int HealthBars;
            public bool ShowHelmets;
            public bool ShakeOnCrit;
            public int Wind;
            public int Window;
            public int Statistics;
            public int AutosaveMinutes;

            public SettingsRecord(GameSettings settings)
            {
                ShowDamageNumbers = settings.ShowDamageNumbers;
                ShowHealNumbers = settings.ShowHealNumbers;
                ShowRegenNumbers = settings.ShowRegenNumbers;
                Paths = (int)settings.Paths;
                HealthBars = (int)settings.HealthBars;
                ShowHelmets = settings.ShowHelmets;
                ShakeOnCrit = settings.ShakeOnCrit;
                Wind = (int)settings.Wind;
                Window = (int)settings.Window;
                Statistics = (int)settings.Statistics;
                AutosaveMinutes = settings.AutosaveMinutes;
            }
        }
    }
}
