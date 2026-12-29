using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Save;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.UI.Common;
using Pit.UI.NewGame;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Pit.Tests.App
{
    /// <summary>
    /// The game's save end to end (the roadmap's quit save test, decision 66): the real Main scene in play mode, entered
    /// and left from an EditMode test. It writes the save in the run's scratch directory, so it skips itself without
    /// <c>-pitSaveDir</c> (the GameScenes precedent) and never enters play mode in an open editor; run it through
    /// tools/run-editmode-tests.ps1 -Platform EditMode -Filter SaveQuitTests.
    /// </summary>
    public sealed class SaveQuitTests
    {
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const float LoadSeconds = 60f;
        private const float UiSeconds = 10f;

        /// <summary>A test that failed in play is still in it, and the next EditMode test must not run there: this waits until play is over (the test framework only asks for it, and gives it one frame). A passed one left by itself.</summary>
        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        {
            if (Application.isPlaying)
            {
                yield return new ExitPlayMode();
            }
        }

        [UnityTest]
        public IEnumerator LeavingPlay_WritesSave_PrintsSaveTime()
        {
            string save = ScratchSave();
            UnloadAssets();
            yield return new EnterPlayMode();
            yield return LoadGame();
            var container = Scope().Container;
            var session = container.Resolve<SaveSession>();
            Assert.That(container.Resolve<LoadStatus>().CanSave, Is.True, "a new game saves");
            yield return BeginGame(container);

            var watch = Stopwatch.StartNew();
            Assert.That(session.TrySave(SaveNoticeExit.Quit), Is.True);
            watch.Stop();
            string time = $"SaveQuitTests: one save of a new game took {watch.Elapsed.TotalMilliseconds:F2} ms (the Pit.Save marker's work, timed here).";
            Debug.Log(time);
            TestContext.WriteLine(time);
            Assert.That(File.Exists(save), Is.True, "precondition: the timed save wrote the file");
            File.Delete(save);
            File.Delete(save + ".bak");

            // Leaving play quits the game: Application.quitting saves, a tick after the timed save.
            yield return NextTick();
            yield return new ExitPlayMode();

            Assert.That(File.Exists(save), Is.True, "leaving play wrote the save");
            Assert.That(new SaveSerializer().Deserialize(File.ReadAllText(save)), Is.Not.Null, "a save the game reads");
        }

        /// <summary>Review Focus 3 of M5c in the real game: a broken save's message comes first, the new game's creation screen after OK, and Begin puts the character in the first location.</summary>
        [UnityTest]
        public IEnumerator BrokenSave_ShowsMessage_ThenCreationScreen()
        {
            string save = ScratchSave();
            File.WriteAllText(save, "not a save");
            UnloadAssets();
            yield return new EnterPlayMode();
            LogAssert.ignoreFailingMessages = true;
            try
            {
                yield return LoadGame();
                var container = Scope().Container;
                var message = container.Resolve<MessageDialog>();
                var screen = container.Resolve<NewGameScreen>();
                float deadline = Time.realtimeSinceStartup + UiSeconds;
                while (!message.IsOpen && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.That(message.IsOpen, Is.True, "the message is up");
                Assert.That(message.Shown!.Kind, Is.EqualTo(SaveNoticeKind.SetAsideNewGame));
                Assert.That(message.Text.text, Does.Contain("renamed to save.json.broken"));
                for (int frame = 0; frame < 10; frame++)
                {
                    yield return null;
                }

                Assert.That(screen.IsOpen, Is.False, "the creation screen waits for the message");
                message.CloseButton.onClick.Invoke();
                yield return BeginGame(container);
                Assert.That(container.Resolve<WindowStack>().IsOpen(WindowId.Tavern), Is.False, "no tavern");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }

            yield return new ExitPlayMode();
            Assert.That(File.ReadAllText(save + ".broken"), Is.EqualTo("not a save"), "the broken save kept aside");
            Assert.That(new SaveSerializer().Deserialize(File.ReadAllText(save)), Is.Not.Null, "the new game saved at the quit");
        }

        /// <summary>
        /// Before entering play: play starts without a domain reload and makes the loaded sprites anew, while a content asset
        /// an earlier test loaded lives on with its references to the old ones: equal to the new by ==, not the same objects.
        /// The tests after this one that compare sprites with SameAs failed on that. Unloaded, the content is loaded whole again.
        /// </summary>
        private void UnloadAssets()
        {
            EditorUtility.UnloadUnusedAssetsImmediate();
        }

        /// <summary>The run's scratch save, with no save files left from an earlier test; ignores the test without a scratch directory.</summary>
        private string ScratchSave()
        {
            var location = new SaveLocation();
            string directory = location.ChooseDirectory(Environment.GetCommandLineArgs(), string.Empty);
            if (directory.Length == 0)
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1, which passes -pitSaveDir: this test plays the game and writes its save.");
            }

            Directory.CreateDirectory(directory);
            foreach (string file in Directory.GetFiles(directory, "save.json*"))
            {
                File.Delete(file);
            }

            return location.SaveFile(directory, 1);
        }

        /// <summary>Loads Main (additively: the test runner's scene stays) and waits, in bounded real time, for the save's load.</summary>
        private IEnumerator LoadGame()
        {
            float deadline = Time.realtimeSinceStartup + LoadSeconds;
            // An EditMode test's coroutine does not wait on an AsyncOperation it yields: it is polled.
            var loading = SceneManager.LoadSceneAsync(MainScenePath, LoadSceneMode.Additive);
            while (!loading.isDone && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(loading.isDone, Is.True, $"Main loaded within {LoadSeconds} s");
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(MainScenePath));
            while (!IsLoaded() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(IsLoaded(), Is.True, $"the game loaded its save within {LoadSeconds} s");
        }

        private bool IsLoaded()
        {
            var scope = Object.FindAnyObjectByType<PitLifetimeScope>();
            return scope != null && scope.Container != null && scope.Container.Resolve<LoadStatus>().IsDone;
        }

        private PitLifetimeScope Scope()
        {
            return Object.FindAnyObjectByType<PitLifetimeScope>();
        }

        /// <summary>A game without a character is never saved: Begin on the creation screen, until the character stands where a game begins.</summary>
        private IEnumerator BeginGame(IObjectResolver container)
        {
            var screen = container.Resolve<NewGameScreen>();
            float deadline = Time.realtimeSinceStartup + UiSeconds;
            while (!screen.IsOpen && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(screen.IsOpen, Is.True, "the creation screen");
            screen.View!.Begin.onClick.Invoke();
            deadline = Time.realtimeSinceStartup + UiSeconds;
            while (screen.IsOpen && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(screen.IsOpen, Is.False, "closed by itself");
            var start = World.DefaultGameObjectInjectionWorld.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StartLocation>()).GetSingleton<StartLocation>().LocationId;
            Assert.That(container.Resolve<WatchedLocation>().Id, Is.EqualTo(start), "watched where a game begins");
        }

        /// <summary>Until the simulation ticked at least once more.</summary>
        private IEnumerator NextTick()
        {
            var query = World.DefaultGameObjectInjectionWorld.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            uint start = query.GetSingleton<SimClock>().Tick;
            float deadline = Time.realtimeSinceStartup + UiSeconds;
            while (query.GetSingleton<SimClock>().Tick == start && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(query.GetSingleton<SimClock>().Tick, Is.Not.EqualTo(start), "the simulation ticked");
        }
    }
}
