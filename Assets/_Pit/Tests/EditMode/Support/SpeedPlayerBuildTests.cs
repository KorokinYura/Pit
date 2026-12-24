using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.TestTools;

namespace Pit.Tests.Support
{
    public sealed class SpeedPlayerBuildTests
    {
        private const string Folder = "X:/Pit/Builds/Speed";

        // What the Test Framework asks for by itself, with the choices of the Build Settings window that slow a player down.
        private readonly BuildOptions _slowPlayer = BuildOptions.Development | BuildOptions.IncludeTestAssemblies | BuildOptions.StrictMode
            | BuildOptions.AutoRunPlayer | BuildOptions.ConnectToHost | BuildOptions.AllowDebugging | BuildOptions.WaitForPlayerConnection;

        [Test]
        public void WithTheFolder_BuiltThereAndNotStarted_StillADevelopmentBuildWithTests()
        {
            var options = new SpeedPlayerBuild().ModifyOptions(TestPlayer(), new[] { "Unity.exe", "-runTests", SpeedPlayerBuild.FolderFlag, Folder });

            Assert.That(options.locationPathName, Is.EqualTo(Path.Combine(Folder, "PlayerWithTests.exe")));
            Assert.That(options.options, Is.EqualTo(BuildOptions.Development | BuildOptions.IncludeTestAssemblies | BuildOptions.StrictMode));
            Assert.That(options.scenes, Is.EqualTo(TestPlayer().scenes));
            Assert.That(options.target, Is.EqualTo(TestPlayer().target));
        }

        [Test]
        public void WithoutTheFolder_NothingChanges()
        {
            var build = new SpeedPlayerBuild();

            AssertUnchanged(build.ModifyOptions(TestPlayer(), new[] { "Unity.exe", "-runTests" }));
            AssertUnchanged(build.ModifyOptions(TestPlayer(), new[] { "Unity.exe", SpeedPlayerBuild.FolderFlag }));
            AssertUnchanged(build.ModifyOptions(TestPlayer(), new[] { "Unity.exe", SpeedPlayerBuild.FolderFlag, " " }));
        }

        /// <summary>As the Test Framework calls it: this run's editor was not started for a speed player.</summary>
        [Test]
        public void InAnEditorStartedWithoutTheFlag_NothingChanges_TheProductNameNeither()
        {
            string productName = PlayerSettings.productName;
            ITestPlayerBuildModifier build = new SpeedPlayerBuild();

            AssertUnchanged(build.ModifyOptions(TestPlayer()));
            Assert.That(PlayerSettings.productName, Is.EqualTo(productName));
            Assert.That(productName, Is.Not.EqualTo(SpeedPlayerBuild.ProductName), "a speed player shares no preferences with the game");
        }

        [Test]
        public void TheTestFrameworkFindsIt()
        {
            Assert.That(Attribute.IsDefined(typeof(SpeedPlayerBuild).Assembly, typeof(TestPlayerBuildModifierAttribute)), Is.True);
        }

        private void AssertUnchanged(BuildPlayerOptions options)
        {
            Assert.That(options.options, Is.EqualTo(_slowPlayer));
            Assert.That(options.locationPathName, Is.EqualTo(TestPlayer().locationPathName));
        }

        private BuildPlayerOptions TestPlayer()
        {
            return new BuildPlayerOptions
            {
                scenes = new[] { "Assets/InitTestScene.unity", "Assets/_Pit/Scenes/Main.unity" },
                target = BuildTarget.StandaloneWindows64,
                options = _slowPlayer,
                locationPathName = "X:/Pit/Temp/PlayerWithTests/PlayerWithTests.exe",
            };
        }
    }
}
