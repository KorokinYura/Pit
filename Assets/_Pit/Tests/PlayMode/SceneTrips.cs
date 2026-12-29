using System;
using System.Collections;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.UI.Menu;
using Pit.UI.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The way from the game to the main menu and back, through the real scenes and worlds, for a test that leaves the game:
    /// <see cref="Begin"/> before it does, <see cref="BackToSlotOne"/> in its tear-down.
    /// </summary>
    public sealed class SceneTrips
    {
        public const string MenuScenePath = "Assets/_Pit/Scenes/Menu.unity";
        public const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        // The test framework's own name for the object that runs the tests.
        private const string TestRunnerName = "Code-based tests runner";
        private const float WaitSeconds = 30f;

        private readonly GameScenes _game;
        private bool _hasBegun;

        public SceneTrips(GameScenes game)
        {
            _game = game;
        }

        /// <summary>The app's scope, which is there without a game too.</summary>
        public IObjectResolver App => VContainerSettings.Instance.GetOrCreateRootLifetimeScopeInstance().Container;

        public bool IsSwapping => App.Resolve<ISceneSwap>().IsRunning;

        /// <summary>The game loads its scenes in place of every other: the runner would go with the test framework's own.</summary>
        public void Begin()
        {
            Object.DontDestroyOnLoad(GameObject.Find(TestRunnerName));
            _hasBegun = true;
        }

        /// <summary>Also after a failure: the tests after this one play Main on slot 1. Nothing when no trip began.</summary>
        public IEnumerator BackToSlotOne()
        {
            if (!_hasBegun)
            {
                yield break;
            }

            _hasBegun = false;
            yield return Until(() => !IsSwapping, "the scenes stand still");
            var flow = App.Resolve<GameFlow>();
            bool isInMain = SceneManager.GetActiveScene().path == MainScenePath;
            if (isInMain && (flow.Slot, flow.IsNewGame) == (1, false))
            {
                yield break;
            }

            if (isInMain)
            {
                flow.LeaveToMenu();
                yield return Until(() => !IsSwapping, "the menu is open");
            }

            flow.Continue(1);
            yield return UntilInGame();
        }

        /// <summary>Saves the game and leaves it, as the settings' button does.</summary>
        public IEnumerator Leave()
        {
            _game.Container.Resolve<IGameExit>().SaveAndLeave();
            yield return Until(() => SceneManager.GetActiveScene().path == MenuScenePath && Object.FindAnyObjectByType<MenuView>() != null && !IsSwapping, "the menu is open");
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1), "the menu alone");
        }

        public IEnumerator UntilInGame()
        {
            yield return Until(() => SceneManager.GetSceneByPath(MainScenePath).isLoaded, "Main is loaded");
            yield return _game.Load();
            yield return UntilLoaded();
        }

        public IEnumerator UntilLoaded()
        {
            yield return Until(() => _game.Container.Resolve<LoadStatus>().IsDone, "the save's load is done");
        }

        public IEnumerator Until(Func<bool> isDone, string what)
        {
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (!isDone() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isDone(), Is.True, $"{what} within {WaitSeconds} s");
        }
    }
}
