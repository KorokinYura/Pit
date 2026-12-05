using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pit.DevTools
{
    /// <summary>
    /// Loads the DevTools scene next to the main scene when the game starts. Static: a Unity entry point, the one way
    /// in for an assembly nothing else references.
    /// </summary>
    public static class DevToolsBootstrap
    {
        private const string SceneName = "DevTools";
        private const string ScenePath = "Assets/_Pit/Scenes/DevTools.unity";
        private const int MainSceneBuildIndex = 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Load()
        {
            // Only beside the main scene, whose PitLifetimeScope is the panel's parent scope; never twice.
            if (SceneUtility.GetBuildIndexByScenePath(ScenePath) < 0
                || SceneManager.GetActiveScene().buildIndex != MainSceneBuildIndex
                || SceneManager.GetSceneByPath(ScenePath).isLoaded)
            {
                return;
            }

            SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
        }
    }
}
