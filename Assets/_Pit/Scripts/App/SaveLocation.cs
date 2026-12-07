using System;
using System.Collections.Generic;
using System.IO;

namespace Pit.App
{
    /// <summary>
    /// Picks the directory of the save and settings files, so a test or dev run can keep its own files away from the real
    /// ones, and names the files in it.
    /// </summary>
    public sealed class SaveLocation
    {
        private const string DirectoryFlag = "-pitSaveDir";
        private const string SaveFileName = "save.json";
        private const string SettingsFileName = "settings.json";

        /// <summary>The argument after <c>-pitSaveDir</c>, else <paramref name="defaultDirectory"/> (also when the flag is last or its value is blank).</summary>
        public string ChooseDirectory(IReadOnlyList<string> commandLine, string defaultDirectory)
        {
            for (int i = 0; i < commandLine.Count - 1; i++)
            {
                if (string.Equals(commandLine[i], DirectoryFlag, StringComparison.Ordinal))
                {
                    return string.IsNullOrWhiteSpace(commandLine[i + 1]) ? defaultDirectory : commandLine[i + 1];
                }
            }

            return defaultDirectory;
        }

        /// <summary>The game save in <paramref name="directory"/>.</summary>
        public string SaveFile(string directory)
        {
            return Path.Combine(directory, SaveFileName);
        }

        /// <summary>The player's settings, next to the save and never inside it, so they outlive a new game or a broken save.</summary>
        public string SettingsFile(string directory)
        {
            return Path.Combine(directory, SettingsFileName);
        }
    }
}
