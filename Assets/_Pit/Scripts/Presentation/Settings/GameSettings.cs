using System;
using System.Collections.Generic;
using System.Linq;

namespace Pit.Presentation.Settings
{
    /// <summary>
    /// The player's game settings. Plain values with no change events: readers poll them each frame
    /// (<see cref="Hits.HitNumbers.Sync"/>, <see cref="ScreenMode.Sync"/>). Loaded once at start and saved on every change
    /// through <see cref="ISettingsStore"/>, apart from the game save. The autosave interval's default and choices come
    /// from the composition root's config; 0 minutes is Off and always a choice.
    /// </summary>
    public sealed class GameSettings
    {
        private readonly int[] _autosaveChoices;
        private int _autosaveMinutes;

        public GameSettings(int defaultAutosaveMinutes, IReadOnlyList<int> autosaveChoices)
        {
            _autosaveChoices = autosaveChoices.ToArray();
            if (!IsAutosaveChoice(defaultAutosaveMinutes))
            {
                throw new ArgumentException($"The default autosave interval {defaultAutosaveMinutes} is not one of the choices.", nameof(defaultAutosaveMinutes));
            }

            _autosaveMinutes = defaultAutosaveMinutes;
        }

        public bool ShowDamageNumbers { get; set; } = true;

        public bool ShowHealNumbers { get; set; } = true;

        /// <summary>The numbers of regenerated health and mana, which <see cref="ShowHealNumbers"/> doesn't switch.</summary>
        public bool ShowRegenNumbers { get; set; }

        public PathDisplay Paths { get; set; } = PathDisplay.Selected;

        /// <summary>Which units have a health bar while <see cref="Input.FieldDetails.IsShown"/> is false; every one has it while it is true.</summary>
        public HealthBarDisplay HealthBars { get; set; } = HealthBarDisplay.Wounded;

        /// <summary>Whether the player's characters are drawn with their helmets and hoods; the look only, never the stats.</summary>
        public bool ShowHelmets { get; set; } = true;

        /// <summary>Whether the view shakes a little when one of the player's characters lands a crit in the watched location (<see cref="Follow.CameraShake"/>).</summary>
        public bool ShakeOnCrit { get; set; }

        /// <summary>How the wind blows over every map (<see cref="Map.Wind"/>).</summary>
        public WindChoice Wind { get; set; } = WindChoice.Changing;

        public WindowMode Window { get; set; } = WindowMode.Fullscreen;

        /// <summary>The frame rate and more in the screen's corner; off until the player asks for it.</summary>
        public StatisticsDisplay Statistics { get; set; } = StatisticsDisplay.Off;

        /// <summary>Minutes of real time between autosaves; 0 is Off. A value that is not a choice is ignored.</summary>
        public int AutosaveMinutes
        {
            get => _autosaveMinutes;
            set
            {
                if (IsAutosaveChoice(value))
                {
                    _autosaveMinutes = value;
                }
            }
        }

        /// <summary>The intervals the player can choose besides Off, ascending.</summary>
        public IReadOnlyList<int> AutosaveChoices => _autosaveChoices;

        public bool IsAutosaveChoice(int minutes)
        {
            return minutes == 0 || Array.IndexOf(_autosaveChoices, minutes) >= 0;
        }
    }
}
