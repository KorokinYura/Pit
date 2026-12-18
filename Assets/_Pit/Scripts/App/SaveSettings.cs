using System;
using System.Linq;
using Pit.Presentation.Settings;
using UnityEngine;

namespace Pit.App
{
    /// <summary>
    /// The autosave interval's choices and its default, read only by <see cref="PitLifetimeScope"/>, which builds the
    /// <see cref="GameSettings"/> from them; everything else reads the choices from there.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Save Settings")]
    public sealed class SaveSettings : ScriptableObject
    {
        [Tooltip("The autosave interval of a new player (minutes of real time); one of the choices, or 0 for Off.")]
        public int DefaultAutosaveMinutes;
        [Tooltip("The intervals the player can choose besides Off (minutes of real time), positive and ascending.")]
        public int[] AutosaveChoices = Array.Empty<int>();

        public GameSettings Build()
        {
            return new GameSettings(DefaultAutosaveMinutes, AutosaveChoices);
        }

        private void OnValidate()
        {
            AutosaveChoices = (AutosaveChoices ?? Array.Empty<int>()).Where(minutes => minutes > 0).Distinct().OrderBy(minutes => minutes).ToArray();
            if (AutosaveChoices.Length == 0)
            {
                AutosaveChoices = new[] { Math.Max(1, DefaultAutosaveMinutes) };
            }

            // Off (0) is kept; otherwise the nearest choice, the larger on a tie.
            int wanted = DefaultAutosaveMinutes;
            if (wanted == 0)
            {
                return;
            }

            DefaultAutosaveMinutes = AutosaveChoices.OrderBy(minutes => Math.Abs(minutes - wanted)).ThenByDescending(minutes => minutes).First();
        }
    }
}
