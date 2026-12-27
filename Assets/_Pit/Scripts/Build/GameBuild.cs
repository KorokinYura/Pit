using System;
using System.Collections.Generic;
using System.Linq;
using Pit.App;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Pit.Build
{
    /// <summary>
    /// Builds the game for Windows with its test tools (a development build), for <c>tools/build-game.ps1</c>, which picks
    /// the folder and the version.
    /// </summary>
    public sealed class GameBuild
    {
        public const string PlayerFlag = "-pitBuildPlayer";
        public const string VersionFlag = "-pitBuildVersion";

        /// <summary>The editor's <c>-executeMethod</c>, which takes only a static method.</summary>
        public static void Run()
        {
            EditorApplication.Exit(new GameBuild().Build(Environment.GetCommandLineArgs()) ? 0 : 1);
        }

        /// <summary>False when the build failed, or the command line lacks the player's path or the version.</summary>
        public bool Build(IReadOnlyList<string> commandLine)
        {
            var arguments = new CommandLine(commandLine);
            var playerPath = arguments.ValueAfter(PlayerFlag);
            var version = arguments.ValueAfter(VersionFlag);
            if (playerPath == null || version == null)
            {
                Debug.LogError($"A build needs {PlayerFlag} <path of the .exe> and {VersionFlag} <version>.");
                return false;
            }

            string projectVersion = PlayerSettings.bundleVersion;
            PlayerSettings.bundleVersion = version;
            try
            {
                return BuildPipeline.BuildPlayer(ChooseOptions(playerPath)).summary.result == BuildResult.Succeeded;
            }
            finally
            {
                PlayerSettings.bundleVersion = projectVersion;
            }
        }

        public BuildPlayerOptions ChooseOptions(string playerPath)
        {
            return new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development | BuildOptions.StrictMode,
                locationPathName = playerPath,
            };
        }
    }
}
