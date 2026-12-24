using System.Collections.Generic;
using Pit.Presentation.Settings;

namespace Pit.Tests.Support
{
    /// <summary>A settings store that writes no file: it keeps a copy of every save, oldest first.</summary>
    public sealed class RecordingSettingsStore : ISettingsStore
    {
        private readonly List<GameSettings> _saved = new List<GameSettings>();

        public IReadOnlyList<GameSettings> Saved => _saved;

        public void Save(GameSettings settings)
        {
            // The saved interval is always a choice, so it can stand as the copy's default.
            _saved.Add(new GameSettings(settings.AutosaveMinutes, settings.AutosaveChoices)
            {
                ShowDamageNumbers = settings.ShowDamageNumbers,
                ShowHealNumbers = settings.ShowHealNumbers,
                ShowRegenNumbers = settings.ShowRegenNumbers,
                Paths = settings.Paths,
                HealthBars = settings.HealthBars,
                ShowHelmets = settings.ShowHelmets,
                ShakeOnCrit = settings.ShakeOnCrit,
                Wind = settings.Wind,
                Window = settings.Window,
                Statistics = settings.Statistics,
            });
        }
    }
}
