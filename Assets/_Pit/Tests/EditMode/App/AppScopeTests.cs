using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Tests.Content;
using Pit.Tests.Support;
using Pit.Tests.UI;
using Pit.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer.Unity;

namespace Pit.Tests.App
{
    /// <summary>The app's scope is VContainer's root scope, in a build too, and the menu's scene is wired.</summary>
    public sealed class AppScopeTests
    {
        public const string SettingsPath = "Assets/_Pit/Presentation/VContainerSettings.asset";
        private const string MenuScenePath = "Assets/_Pit/Scenes/Menu.unity";

        [Test]
        public void RootScope_PreloadedAndWired()
        {
            var settings = AssetDatabase.LoadAssetAtPath<VContainerSettings>(SettingsPath);

            Assert.That(settings, Is.Not.Null);
            Assert.That(PlayerSettings.GetPreloadedAssets(), Has.Member(settings), "a build finds the root scope through it");
            Assert.That(settings.RootLifetimeScope, Is.TypeOf<AppLifetimeScope>());
            var scope = new SerializedObject(settings.RootLifetimeScope);
            Assert.That(scope.FindProperty("_saveSettings").objectReferenceValue, Is.Not.Null);
            Assert.That(scope.FindProperty("_scenes").objectReferenceValue, Is.SameAs(settings.RootLifetimeScope.GetComponent<SceneSwap>()));
        }

        [Test]
        public void MenuScene_ScopeAndCanvasWired()
        {
            bool wasLoaded = SceneManager.GetSceneByPath(MenuScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(MenuScenePath) : EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive);
            try
            {
                var scope = new SerializedObject(Find<MenuLifetimeScope>(scene));
                Assert.That(scope.FindProperty("parentReference.TypeName").stringValue, Is.Empty, "its parent is the root scope");
                Assert.That(scope.FindProperty("_presentationConfig").objectReferenceValue, Is.EqualTo(new ShippedPresentation().LoadConfig()));
                Assert.That(scope.FindProperty("_contentCatalog").objectReferenceValue, Is.EqualTo(new ShippedContent().LoadCatalog()));
                Assert.That(AssetDatabase.GetAssetPath(scope.FindProperty("_uiConfig").objectReferenceValue), Is.EqualTo(UiStage.ConfigPath));
                Assert.That(AssetDatabase.GetAssetPath(scope.FindProperty("_credits").objectReferenceValue), Is.EqualTo(CreditsContentTests.CreditsPath));
                var canvas = (Canvas)scope.FindProperty("_uiCanvas").objectReferenceValue;
                Assert.That(canvas, Is.SameAs(Find<Canvas>(scene)));
                Assert.That((canvas.renderMode, canvas.pixelPerfect), Is.EqualTo((RenderMode.ScreenSpaceOverlay, true)));
                var scaler = canvas.GetComponent<CanvasScaler>();
                Assert.That((scaler.uiScaleMode, scaler.referencePixelsPerUnit), Is.EqualTo((CanvasScaler.ScaleMode.ConstantPixelSize, (float)UiArtImportTests.PixelsPerUnit)));
                Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Not.Null);
                Assert.That(canvas.GetComponent<CanvasGroup>(), Is.Not.Null, "it holds back a double click's second click");
                Assert.That(Find<EventSystem>(scene).GetComponent<InputSystemUIInputModule>(), Is.Not.Null);
                Assert.That(Find<Camera>(scene).GetComponent<AudioListener>(), Is.Not.Null);
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private T Find<T>(Scene scene) where T : Component
        {
            return scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true)).First(found => found != null);
        }
    }
}
