using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pit.DevTools
{
    /// <summary>
    /// Loads the DevTools scene next to the main scene each time that is loaded, and never beside the menu, which has no
    /// PitLifetimeScope for the panel's parent. Static: a Unity entry point, the one way in for an assembly nothing else
    /// references.
    /// </summary>
    public static class DevToolsBootstrap
    {
        private const string ScenePath = "Assets/_Pit/Scenes/DevTools.unity";
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";

        // Before the first scene, which may be Main itself.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            // Play mode starts without a domain reload: the last play's listener is still there.
            SceneManager.sceneLoaded -= LoadBeside;
            SceneManager.sceneLoaded += LoadBeside;
        }

        private static void LoadBeside(Scene scene, LoadSceneMode mode)
        {
            if (scene.path == MainScenePath && SceneUtility.GetBuildIndexByScenePath(ScenePath) >= 0 && !SceneManager.GetSceneByPath(ScenePath).IsValid())
            {
                SceneManager.LoadScene(ScenePath, LoadSceneMode.Additive);
            }
        }
    }
}
