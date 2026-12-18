using System.Collections.Generic;

namespace Pit.UI.Settings
{
    /// <summary>One category of the settings window: a row on its left, its sections on its right when chosen.</summary>
    public sealed class SettingsCategory
    {
        public SettingsCategory(string name, IReadOnlyList<SettingsSection> sections)
        {
            Name = name;
            Sections = sections;
        }

        public string Name { get; }

        public IReadOnlyList<SettingsSection> Sections { get; }

        /// <summary>Every line the player may change has its default value (a line that is off doesn't count). Read every frame: no allocation.</summary>
        public bool IsDefault
        {
            get
            {
                for (int section = 0; section < Sections.Count; section++)
                {
                    var lines = Sections[section].Lines;
                    for (int line = 0; line < lines.Count; line++)
                    {
                        if (lines[line].IsEnabled && !lines[line].IsDefault)
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        /// <summary>Puts every line the player may change that isn't at its default back to it; a line that is off is left alone.</summary>
        public void Reset()
        {
            for (int section = 0; section < Sections.Count; section++)
            {
                var lines = Sections[section].Lines;
                for (int line = 0; line < lines.Count; line++)
                {
                    if (lines[line].IsEnabled && !lines[line].IsDefault)
                    {
                        lines[line].Set(lines[line].Default);
                    }
                }
            }
        }
    }
}
