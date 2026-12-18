using System.Collections.Generic;

namespace Pit.UI.Settings
{
    /// <summary>A titled group of lines in a settings category.</summary>
    public sealed class SettingsSection
    {
        public SettingsSection(string title, IReadOnlyList<SettingsLine> lines)
        {
            Title = title;
            Lines = lines;
        }

        public string Title { get; }

        public IReadOnlyList<SettingsLine> Lines { get; }
    }
}
