using System.Collections.Generic;
using Pit.Presentation.Settings;

namespace Pit.Tests.Support
{
    /// <summary>A settings store that writes no file: it keeps a copy of every save, oldest first.</summary>
    public sealed class RecordingSettingsStore : ISettingsStore
    {
        private readonly List<DisplaySettings> _saved = new List<DisplaySettings>();

        public IReadOnlyList<DisplaySettings> Saved => _saved;

        public void Save(DisplaySettings settings)
        {
            _saved.Add(new DisplaySettings { ShowDamageNumbers = settings.ShowDamageNumbers, ShowHealNumbers = settings.ShowHealNumbers });
        }
    }
}
