using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.DevTools;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.UI.Menu;
using Pit.UI.NewGame;
using Pit.UI.Settings;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// From the game to the main menu and into another slot and back, through the scenes and the worlds of the real game.
    /// It ends as it began, in Main with the dev tools on slot 1, for the fixtures after it.
    /// </summary>
    public sealed class MenuFlowTests
    {
        private const string MenuScenePath = "Assets/_Pit/Scenes/Menu.unity";
        private const string MainScenePath = "Assets/_Pit/Scenes/Main.unity";
        private const string DevToolsScenePath = "Assets/_Pit/Scenes/DevTools.unity";
        // The test framework's own name for the object that runs the tests.
        private const string TestRunnerName = "Code-based tests runner";
        private const float WaitSeconds = 30f;

        private readonly GameScenes _game = new GameScenes();
        private bool _hasStarted;

        /// <summary>Also after a failure: the fixtures after this one play Main on slot 1.</summary>
        [UnityTearDown]
        public IEnumerator BackToSlotOne()
        {
            if (!_hasStarted)
            {
                yield break;
            }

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

        [UnityTest]
        public IEnumerator SlotsAndBack_EachItsOwnGame_OneWorld()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            DeleteSlotTwo();
            // The game loads its scenes in place of every other: the runner would go with the test framework's own.
            Object.DontDestroyOnLoad(GameObject.Find(TestRunnerName));

            _hasStarted = true;
            // Main opened directly plays slot 1.
            yield return _game.Load();
            yield return UntilLoaded();
            Assert.That((Flow.Slot, Flow.IsNewGame), Is.EqualTo((1, false)));
            var firstNames = Names();
            if (firstNames.Length == 0)
            {
                yield return Create("Slotone");
                firstNames = Names();
            }

            SetGold(1111);
            yield return _game.NextTick();
            var firstWorld = _game.World;

            yield return Leave();
            Assert.That(firstWorld.IsCreated, Is.False, "the game's world is gone");
            AssertOneWorld();
            Assert.That(Object.FindAnyObjectByType<DevToolsLifetimeScope>(), Is.Null, "no dev tools beside the menu");
            var menu = Object.FindAnyObjectByType<MenuView>();
            Assert.That(menu.Continue.interactable, Is.True);

            menu.NewGame.onClick.Invoke();
            Assert.That(menu.Rows[0].Name.text, Is.EqualTo(firstNames[0]));
            // Twice: a double click starts one game.
            menu.Rows[1].NewGame.onClick.Invoke();
            menu.Rows[1].NewGame.onClick.Invoke();
            yield return UntilInGame();
            Assert.That((Flow.Slot, Flow.IsNewGame), Is.EqualTo((2, true)));
            Assert.That(Names(), Is.Empty, "a new game");
            Assert.That(Gold(), Is.Not.EqualTo(1111));
            AssertOneWorld();
            yield return Create("Slottwo");
            SetGold(2222);
            yield return _game.NextTick();

            yield return Leave();
            menu = Object.FindAnyObjectByType<MenuView>();
            menu.NewGame.onClick.Invoke();
            Assert.That(new[] { menu.Rows[0].Name.text, menu.Rows[1].Name.text }, Is.EqualTo(new[] { firstNames[0], "Slottwo" }));
            menu.Rows[0].Continue.onClick.Invoke();
            yield return UntilInGame();
            Assert.That((Flow.Slot, Flow.IsNewGame), Is.EqualTo((1, false)));
            Assert.That(Names(), Is.EqualTo(firstNames));
            // An earlier fixture's group in the field may have earned a little more.
            Assert.That(Gold(), Is.InRange(1111, 1999));
            AssertOneWorld();

            // Continue takes the slot saved last, and leaving right after the load is safe too.
            yield return Leave();
            yield return DoubleClickHeldBack();
            yield return LostWorldReplaced();
            yield return FailedWorldStillMenu();
            Object.FindAnyObjectByType<MenuView>().Continue.onClick.Invoke();
            yield return UntilInGame();
            Assert.That(Names(), Is.EqualTo(firstNames));

            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainScenePath));
            Assert.That(SceneManager.GetSceneByPath(DevToolsScenePath).isLoaded, Is.True);
            Assert.That(SceneManager.sceneCount, Is.EqualTo(2), "Main and DevTools, once each");
        }

        private GameFlow Flow => _game.Container.Resolve<GameFlow>();

        /// <summary>The app's scope, which is there without a game too.</summary>
        private IObjectResolver App => VContainerSettings.Instance.GetOrCreateRootLifetimeScopeInstance().Container;

        private bool IsSwapping => App.Resolve<ISceneSwap>().IsRunning;

        /// <summary>The settings window that opens under the pointer takes no click at first, then does.</summary>
        private IEnumerator DoubleClickHeldBack()
        {
            yield return Until(() => HitsInTheMiddle() > 0, "the menu takes clicks");
            Object.FindAnyObjectByType<MenuView>().Settings.onClick.Invoke();
            yield return null;
            Assert.That(HitsInTheMiddle(), Is.Zero, "the second click of a double click hits nothing");
            yield return Until(() => HitsInTheMiddle() > 0, "the settings take clicks");
            Object.FindAnyObjectByType<SettingsView>().Frame.CloseButton.onClick.Invoke();
        }

        /// <summary>A swap that finds its world gone still ends in a menu, with a new world.</summary>
        private IEnumerator LostWorldReplaced()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            ScriptBehaviourUpdateOrder.RemoveWorldFromCurrentPlayerLoop(world);
            world.Dispose();
            App.Resolve<GameFlow>().LeaveToMenu();
            yield return Until(() => !IsSwapping, "the swap ends");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MenuScenePath));
            AssertOneWorld();
        }

        /// <summary>A change of worlds that throws is logged, and the player still comes to a menu that works.</summary>
        private IEnumerator FailedWorldStillMenu()
        {
            // Entities raises it inside Initialize; internal, and the only way to make that throw.
            var initialized = typeof(DefaultWorldInitialization).GetEvent("DefaultWorldInitialized", BindingFlags.Static | BindingFlags.NonPublic)!;
            Action<World> fail = _ => throw new InvalidOperationException("no world for the test");
            initialized.GetAddMethod(true).Invoke(null, new object[] { fail });
            try
            {
                LogAssert.Expect(LogType.Exception, new Regex("no world for the test"));
                App.Resolve<GameFlow>().LeaveToMenu();
                yield return Until(() => !IsSwapping, "the swap ends");
            }
            finally
            {
                initialized.GetRemoveMethod(true).Invoke(null, new object[] { fail });
            }

            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MenuScenePath));
        }

        private int HitsInTheMiddle()
        {
            var hits = new List<RaycastResult>();
            var pointer = new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width / 2f, Screen.height / 2f) };
            EventSystem.current.RaycastAll(pointer, hits);
            return hits.Count;
        }

        private IEnumerator Leave()
        {
            _game.Container.Resolve<IGameExit>().SaveAndLeave();
            yield return Until(() => SceneManager.GetActiveScene().path == MenuScenePath && Object.FindAnyObjectByType<MenuView>() != null && !IsSwapping, "the menu is open");
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1), "the menu alone");
        }

        private IEnumerator UntilInGame()
        {
            yield return Until(() => SceneManager.GetSceneByPath(MainScenePath).isLoaded, "Main is loaded");
            yield return _game.Load();
            yield return UntilLoaded();
        }

        private IEnumerator UntilLoaded()
        {
            yield return Until(() => _game.Container.Resolve<LoadStatus>().IsDone, "the save's load is done");
        }

        /// <summary>As the player begins a new game: the creation screen's name and Begin, until the group stands where a game begins.</summary>
        private IEnumerator Create(string name)
        {
            var screen = _game.Container.Resolve<NewGameScreen>();
            yield return Until(() => screen.IsOpen, "the creation screen is open");
            Assert.That(screen.View!.Cards, Has.Count.EqualTo(3), "the starter classes");
            screen.View.Name.Field.text = name;
            yield return null;
            screen.View.Begin.onClick.Invoke();
            yield return Until(() => !screen.IsOpen, "the creation screen closed by itself");
            Assert.That(Names(), Is.EqualTo(new[] { name }));
            Assert.That(_game.Container.Resolve<WatchedLocation>().Id, Is.EqualTo(new ContentId("outpost")));
            Assert.That(_game.Container.Resolve<SendableLocations>().IsHubOpen, Is.False);
        }

        private IEnumerator Until(Func<bool> isDone, string what)
        {
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (!isDone() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isDone(), Is.True, $"{what} within {WaitSeconds} s");
        }

        /// <summary>The characters, the first hired first.</summary>
        private string[] Names()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CharacterName>(), ComponentType.ReadOnly<PersistentId>());
            using var names = query.ToComponentDataArray<CharacterName>(Allocator.Temp);
            using var ids = query.ToComponentDataArray<PersistentId>(Allocator.Temp);
            return names.ToArray().Zip(ids.ToArray(), (name, id) => (name, id)).OrderBy(pair => pair.id.Value).Select(pair => pair.name.Value.ToString()).ToArray();
        }

        private long Gold()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerWallet>());
            return query.GetSingleton<PlayerWallet>().Gold;
        }

        private void SetGold(long gold)
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<PlayerWallet>());
            query.SetSingleton(new PlayerWallet { Gold = gold });
        }

        /// <summary>One game world, the default one, and the player loop runs it.</summary>
        private void AssertOneWorld()
        {
            int games = 0;
            foreach (var world in World.All)
            {
                games += (world.Flags & WorldFlags.Game) == WorldFlags.Game ? 1 : 0;
            }

            Assert.That(games, Is.EqualTo(1));
            Assert.That(World.DefaultGameObjectInjectionWorld, Is.Not.Null);
            Assert.That(ScriptBehaviourUpdateOrder.IsWorldInCurrentPlayerLoop(World.DefaultGameObjectInjectionWorld), Is.True);
        }

        private void DeleteSlotTwo()
        {
            var location = new SaveLocation();
            string directory = location.ChooseDirectory(Environment.GetCommandLineArgs(), string.Empty);
            foreach (string file in Directory.GetFiles(directory, Path.GetFileName(location.SaveFile(directory, 2)) + "*"))
            {
                File.Delete(file);
            }
        }
    }
}
