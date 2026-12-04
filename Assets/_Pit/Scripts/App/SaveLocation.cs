using System;
using System.Collections.Generic;

namespace Pit.App
{
    /// <summary>Picks the directory of the save file, so a test or dev run can keep its own save away from the real one.</summary>
    public sealed class SaveLocation
    {
        private const string DirectoryFlag = "-pitSaveDir";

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
    }
}
