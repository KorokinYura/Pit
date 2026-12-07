using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pit.Build
{
    /// <summary>
    /// Empties the DevTools scene in a release (non-development) player build. Pit.DevTools is compiled only for the editor
    /// and development builds, so there the scene would ship a missing script and the debug panel's document, style and
    /// panel settings that nothing loads. Build callbacks can't remove a scene from a player build, and the ways that can
    /// (BuildPlayerWindow.RegisterBuildPlayerHandler, a build profile with overrideGlobalScenes) cover only some build
    /// paths, so this empties the scene on every path instead: it stays in the list, empty; DevToolsBootstrap, which loads
    /// it, isn't compiled there either. Development builds and play mode in the editor (no build report) keep it whole.
    /// </summary>
    [BuildCallbackVersion(1)]
    public sealed class DevToolsSceneStripper : IProcessSceneWithReport
    {
        public const string ScenePath = "Assets/_Pit/Scenes/DevTools.unity";

        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || !ShouldStrip(scene.path, report.summary.options))
            {
                return;
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(root);
            }
        }

        public bool ShouldStrip(string scenePath, BuildOptions options)
        {
            return scenePath == ScenePath && (options & BuildOptions.Development) == 0;
        }
    }
}
