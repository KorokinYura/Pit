using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Build;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.Build
{
    public sealed class GameBuildTests
    {
        private const string PlayerPath = "X:/Pit_Builds/Pit 0.1.7/Pit.exe";

        /// <summary>With the test tools, but not waiting for a debugger or a profiler, which would slow the game down. Any error fails it.</summary>
        [Test]
        public void Options_AWindowsDevelopmentBuildOfTheGamesScenes()
        {
            var options = new GameBuild().ChooseOptions(PlayerPath);

            Assert.That(options.locationPathName, Is.EqualTo(PlayerPath));
            Assert.That(options.target, Is.EqualTo(BuildTarget.StandaloneWindows64));
            Assert.That(options.targetGroup, Is.EqualTo(BuildTargetGroup.Standalone));
            Assert.That(options.options, Is.EqualTo(BuildOptions.Development | BuildOptions.StrictMode));
            Assert.That(options.scenes, Is.EqualTo(new[] { "Assets/_Pit/Scenes/Menu.unity", "Assets/_Pit/Scenes/Main.unity", "Assets/_Pit/Scenes/DevTools.unity" }));
        }

        [Test]
        public void WithoutThePlayerOrTheVersion_BuildsNothing()
        {
            AssertRefused("Unity.exe");
            AssertRefused("Unity.exe", GameBuild.PlayerFlag, PlayerPath);
            AssertRefused("Unity.exe", GameBuild.VersionFlag, "0.1.7");
        }

        /// <summary>A build's save lies in a folder named by these two: with another name the game no longer finds it.</summary>
        [Test]
        public void ProjectSettings_NameTheSaveFolder()
        {
            Assert.That((PlayerSettings.companyName, PlayerSettings.productName), Is.EqualTo(("PitTeam", "Pit")));
        }

        /// <summary>The build script adds the build's number to it.</summary>
        [Test]
        public void ProjectVersion_HasTwoNumbers()
        {
            Assert.That(PlayerSettings.bundleVersion, Does.Match(@"^\d+\.\d+$"));
        }

        private void AssertRefused(params string[] commandLine)
        {
            LogAssert.Expect(LogType.Error, new Regex(GameBuild.PlayerFlag));

            Assert.That(new GameBuild().Build(commandLine), Is.False);
        }
    }
}
