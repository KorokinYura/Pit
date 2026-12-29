using System;
using System.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pit.App
{
    /// <summary>
    /// Loads the menu's scene and the game's in place of each other. Every game gets a world of its own, so nothing of one
    /// slot reaches another: on the way to the menu the game's scenes go first, so that their scopes let go of the world,
    /// then the world, and the menu comes when the next world stands. Main.unity is never loaded before that: its subscene
    /// streams into the default world.
    /// On the app's scope, so its coroutines outlive the scenes; they run between the world's updates.
    /// </summary>
    public sealed class SceneSwap : MonoBehaviour, ISceneSwap
    {
        private const string MenuScenePath = "Assets/_Pit/Scenes/Menu.unity";
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string BetweenSceneName = "Between";
        // Entities' own name for it.
        private const string DefaultWorldName = "Default World";

        public bool IsRunning { get; private set; }

        public void ToGame()
        {
            StartCoroutine(LoadGame());
        }

        public void ToMenu()
        {
            StartCoroutine(LeaveGame());
        }

        private IEnumerator LoadGame()
        {
            IsRunning = true;
            try
            {
                yield return SceneManager.LoadSceneAsync(MainScenePath, LoadSceneMode.Single);
            }
            finally
            {
                IsRunning = false;
            }
        }

        // One coroutine: Unity never resumes one that waits for another that threw, so its finally would not run.
        private IEnumerator LeaveGame()
        {
            IsRunning = true;
            try
            {
                // Unity never unloads the last scene.
                var between = SceneManager.CreateScene(BetweenSceneName);
                SceneManager.SetActiveScene(between);
                // The last loaded first: the dev tools' scope is a child of the game's.
                for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (scene == between)
                    {
                        continue;
                    }

                    // Left right after the game came up: the dev tools' scene may still be loading.
                    while (!scene.isLoaded)
                    {
                        yield return null;
                    }

                    yield return SceneManager.UnloadSceneAsync(scene);
                }

                try
                {
                    ReplaceWorld();
                }
                catch (Exception exception)
                {
                    // The menu needs no world: from there the player can at least close the game.
                    Debug.LogException(exception);
                }

                yield return SceneManager.LoadSceneAsync(MenuScenePath, LoadSceneMode.Single);
            }
            finally
            {
                IsRunning = false;
            }
        }

        private void ReplaceWorld()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            bool isThere = world != null && world.IsCreated;
            string name = isThere ? world!.Name : DefaultWorldName;
            try
            {
                if (isThere)
                {
                    // Its disposal leaves its system groups in the loop.
                    ScriptBehaviourUpdateOrder.RemoveWorldFromCurrentPlayerLoop(world);
                    world!.Dispose();
                }
            }
            finally
            {
                // Makes it the default world and adds it to the player loop.
                DefaultWorldInitialization.Initialize(name);
            }
        }
    }
}
