using System;
using System.Collections.Generic;
using System.IO;
using Pit.App;
using Pit.Tests.Support;
using UnityEditor;
using UnityEditor.TestTools;

[assembly: TestPlayerBuildModifier(typeof(SpeedPlayerBuild))]

namespace Pit.Tests.Support
{
    /// <summary>
    /// Turns the Test Framework's test player into the speed player of <c>tools/run-player-speed.ps1</c>, only in an editor
    /// started with <c>-pitSpeedPlayer &lt;folder&gt;</c>: built into that folder and not started, a development build as
    /// before (Pit.Tests.PlayMode needs it), without the debugger and the connection to an editor, which could be one open
    /// for other work. Any other test player is built as the Test Framework asks.
    /// </summary>
    public sealed class SpeedPlayerBuild : ITestPlayerBuildModifier
    {
        public const string FolderFlag = "-pitSpeedPlayer";
        /// <summary>Unity keeps a player's window size and preferences by its product's name: the speed player's are not the game's.</summary>
        public const string ProductName = "Pit speed tests";

        private const BuildOptions LeftOut = BuildOptions.AutoRunPlayer | BuildOptions.ConnectToHost | BuildOptions.WaitForPlayerConnection | BuildOptions.AllowDebugging;

        public BuildPlayerOptions ModifyOptions(BuildPlayerOptions playerOptions)
        {
            var commandLine = Environment.GetCommandLineArgs();
            if (ChooseFolder(commandLine) != null)
            {
                // The Test Framework puts the project's own name back after the build (PlayerLauncherContextSettings).
                PlayerSettings.productName = ProductName;
            }

            return ModifyOptions(playerOptions, commandLine);
        }

        public BuildPlayerOptions ModifyOptions(BuildPlayerOptions playerOptions, IReadOnlyList<string> commandLine)
        {
            if (ChooseFolder(commandLine) is { } folder)
            {
                playerOptions.options &= ~LeftOut;
                playerOptions.locationPathName = Path.Combine(folder, Path.GetFileName(playerOptions.locationPathName));
            }

            return playerOptions;
        }

        private string? ChooseFolder(IReadOnlyList<string> commandLine)
        {
            return new CommandLine(commandLine).ValueAfter(FolderFlag);
        }
    }
}
