using System;
using System.Collections.Generic;
using Pit.Presentation.Settings;

namespace Pit.Tests.Support
{
    /// <summary>The game settings tests build: autosave choices 1, 2 and 5 minutes, 5 at first.</summary>
    public static class TestSettings
    {
        public const int DefaultAutosaveMinutes = 5;

        public static readonly IReadOnlyList<int> AutosaveChoices = Array.AsReadOnly(new[] { 1, 2, 5 });

        public static GameSettings Make()
        {
            return new GameSettings(DefaultAutosaveMinutes, AutosaveChoices);
        }
    }
}
