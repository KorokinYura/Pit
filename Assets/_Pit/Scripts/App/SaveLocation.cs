using System;
using System.Collections.Generic;
using System.IO;

namespace Pit.App
{
    /// <summary>
    /// Picks the directory of the save and settings files and names the files in it: a build keeps them in
    /// <c>persistentDataPath</c>, play in the editor in the project's <c>EditorSave/</c> folder (so it never touches a
    /// build's save), and a test or dev run started with <c>-pitSaveDir</c> in its own folder over both.
    /// </summary>
    public sealed class SaveLocation
    {
        private const string DirectoryFlag = "-pitSaveDir";
        private const string SaveFileName = "save.json";
        private const string SettingsFileName = "settings.json";
        private const string EditorDirectoryName = "EditorSave";

        /// <summary>
        /// The directory when the command line names none: in the editor <c>EditorSave/</c> in the project root (the parent
        /// of <paramref name="dataPath"/>, the Assets folder), outside <c>Library/</c> so a Library wipe keeps it; in a build
        /// <paramref name="persistentDataPath"/>.
        /// </summary>
        public string DefaultDirectory(bool isEditor, string dataPath, string persistentDataPath)
        {
            return isEditor ? Path.Combine(Path.GetDirectoryName(dataPath)!, EditorDirectoryName) : persistentDataPath;
        }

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
