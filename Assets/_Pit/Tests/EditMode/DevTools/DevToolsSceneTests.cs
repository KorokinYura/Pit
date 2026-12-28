using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Build;
using Pit.DevTools;
using Pit.Tests.App;
using Pit.Tests.Support;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pit.Tests.DevTools
{
    public sealed class DevToolsSceneTests
    {
        private const string MenuScenePath = "Assets/_Pit/Scenes/Menu.unity";
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string DevToolsScenePath = "Assets/_Pit/Scenes/DevTools.unity";
        private const string DevToolsAsmdefPath = "Assets/_Pit/Scripts/DevTools/Pit.DevTools.asmdef";
        private readonly string[] _testAsmdefNames = { "Pit.Tests.EditMode", "Pit.Tests.PlayMode" };

        [Test]
        public void BuildSettings_MenuFirst_ThenMain_ThenDevTools()
        {
            var scenes = EditorBuildSettings.scenes;

            Assert.That(scenes.Select(scene => scene.path), Is.EqualTo(new[] { MenuScenePath, MainScenePath, DevToolsScenePath }));
            Assert.That(scenes.All(scene => scene.enabled), Is.True);
        }

        /// <summary>
        /// A release build strips the DevTools scene's objects, since its scripts are not compiled there; a development
        /// build keeps them, and play mode in the editor never strips (no build report).
        /// </summary>
        [Test]
        public void Build_StripsTheDevToolsSceneOnlyFromReleaseBuilds()
        {
            var stripper = new DevToolsSceneStripper();

            Assert.That(DevToolsSceneStripper.ScenePath, Is.EqualTo(DevToolsScenePath));
            Assert.That(stripper.ShouldStrip(DevToolsScenePath, BuildOptions.None), Is.True);
            Assert.That(stripper.ShouldStrip(DevToolsScenePath, BuildOptions.Development | BuildOptions.AllowDebugging), Is.False);
            Assert.That(stripper.ShouldStrip(MainScenePath, BuildOptions.None), Is.False);
        }

        [Test]
        public void DevToolsScene_ScopeAndConfigWired()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(DevToolsScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(DevToolsScenePath) : EditorSceneManager.OpenScene(DevToolsScenePath, OpenSceneMode.Additive);
            try
            {
                Assert.That(scene.GetRootGameObjects(), Has.Length.EqualTo(1), "the scope alone: the window is the game canvas'");
                var scope = new SerializedObject(FindInScene<DevToolsLifetimeScope>(scene));
                Assert.That(scope.FindProperty("parentReference.TypeName").stringValue, Is.EqualTo(typeof(PitLifetimeScope).FullName));
                var config = scope.FindProperty("_config").objectReferenceValue as DevToolsConfig;
                Assert.That(config, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(config), Is.EqualTo(DebugStage.ConfigPath));
                Assert.That(config!.RejectionCount, Is.EqualTo(8));
                Assert.That(config.Speeds, Is.EqualTo(new[] { 1, 2, 4, 8 }));
                Assert.That(config.MaxGiveCount, Is.GreaterThanOrEqualTo(1));
                Assert.That(config.MaxGiveGold, Is.GreaterThanOrEqualTo(1));
                Assert.That(config.DebugWindowPrefab, Is.Not.Null);
                Assert.That(config.DebugWindowPrefab.GetComponent<DebugView>(), Is.Not.Null);
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [Test]
        public void DevToolsAssembly_EditorAndDevelopmentBuildsOnly_ReferencedOnlyByTests()
        {
            var devTools = JObject.Parse(File.ReadAllText(DevToolsAsmdefPath));
            Assert.That(devTools["defineConstraints"]!.Values<string>(), Is.EqualTo(new[] { "UNITY_EDITOR || DEVELOPMENT_BUILD" }));
            Assert.That(devTools["autoReferenced"]!.Value<bool>(), Is.False, "the predefined assemblies don't reference it");
            // An asmdef names a reference either by assembly name or as "GUID:" + the asmdef asset's guid.
            string guidReference = "GUID:" + AssetDatabase.AssetPathToGUID(DevToolsAsmdefPath);
            Assert.That(guidReference, Is.Not.EqualTo("GUID:"), "precondition: the asmdef has a guid");

            foreach (var path in Directory.GetFiles("Assets", "*.asmdef", SearchOption.AllDirectories))
            {
                var assembly = JObject.Parse(File.ReadAllText(path));
                if (_testAsmdefNames.Contains(assembly["name"]!.Value<string>()) || assembly["references"] == null)
                {
                    continue;
                }

                var references = assembly["references"]!.Values<string>().ToList();
                Assert.That(references, Has.No.Member("Pit.DevTools"), path);
                Assert.That(references, Has.No.Member(guidReference), path);
            }
        }

        /// <summary>
        /// The release build has neither the window nor its scripts: only the dev tools' config names the prefab, and only
        /// the scene a release build strips names the config.
        /// </summary>
        [Test]
        public void DebugWindow_ReachedOnlyThroughTheDevToolsScene()
        {
            string prefab = AssetDatabase.GetAssetPath(AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath).DebugWindowPrefab);
            Assert.That(prefab, Does.StartWith("Assets/_Pit/Presentation/DevTools/"));

            Assert.That(AssetDatabase.GetDependencies(DevToolsScenePath, true), Has.Member(prefab).And.Member(DebugStage.ConfigPath), "precondition");
            foreach (string shipped in new[] { MenuScenePath, MainScenePath, AppScopeTests.SettingsPath })
            {
                Assert.That(AssetDatabase.LoadMainAssetAtPath(shipped), Is.Not.Null, shipped);
                var dependencies = AssetDatabase.GetDependencies(shipped, true);
                Assert.That(dependencies, Has.No.Member(prefab), shipped);
                Assert.That(dependencies, Has.No.Member(DebugStage.ConfigPath), shipped);
            }
        }

        private T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            throw new AssertionException($"No {typeof(T).Name} in {scene.path}.");
        }
    }
}
