using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Build;
using Pit.DevTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Pit.Tests.DevTools
{
    public sealed class DevToolsSceneTests
    {
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string DevToolsScenePath = "Assets/_Pit/Scenes/DevTools.unity";
        private const string DevToolsAsmdefPath = "Assets/_Pit/Scripts/DevTools/Pit.DevTools.asmdef";
        private readonly string[] _testAsmdefNames = { "Pit.Tests.EditMode", "Pit.Tests.PlayMode" };

        [Test]
        public void BuildSettings_MainFirstDevToolsSecond()
        {
            var scenes = EditorBuildSettings.scenes;

            Assert.That(scenes.Select(scene => scene.path), Is.EqualTo(new[] { MainScenePath, DevToolsScenePath }));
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
        public void DevToolsScene_ScopeDocumentAndConfigWired()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(DevToolsScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(DevToolsScenePath) : EditorSceneManager.OpenScene(DevToolsScenePath, OpenSceneMode.Additive);
            try
            {
                var document = FindInScene<UIDocument>(scene);
                Assert.That(document.panelSettings, Is.Not.Null);
                Assert.That(document.panelSettings.themeStyleSheet, Is.Not.Null, "default controls need a theme");

                var scope = new SerializedObject(FindInScene<DevToolsLifetimeScope>(scene));
                Assert.That(scope.FindProperty("parentReference.TypeName").stringValue, Is.EqualTo(typeof(PitLifetimeScope).FullName));
                Assert.That(scope.FindProperty("_document").objectReferenceValue, Is.EqualTo(document));
                var config = scope.FindProperty("_config").objectReferenceValue as DevToolsConfig;
                Assert.That(config, Is.Not.Null);
                Assert.That(config!.RefreshPerSecond, Is.EqualTo(4));
                Assert.That(config.RejectionCount, Is.EqualTo(10));
                Assert.That(config.Style, Is.Not.Null);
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
