using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Pictures of the real game for agents to look at: the fight, the village and every window, one stop each, at
    /// 1920×1080 in TestResults/screenshots/. A stop checks that what it shows is open, not how it looks. Run it only with
    /// tools/run-editmode-tests.ps1 -Screenshots: a normal PlayMode run leaves the category out. It names no class,
    /// location or item, so new content changes the pictures and breaks no stop.
    /// </summary>
    [Explicit("Run with tools/run-editmode-tests.ps1 -Screenshots")]
    [Category("Screenshots")]
    public sealed class ScreenshotTour
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const float FightSeconds = 5f;
        // The follow camera's damping.
        private const float SettleSeconds = 1f;
        private const float WaitSeconds = 30f;

        private readonly GameScenes _game = new GameScenes();
        private SimulatedKeyboard? _keyboard;
        private float _timeScale;
        // Set once the game is in the field; the stop gives it back watched.
        private Entity _group;
        // Null: the camera and the canvas are as the game has them.
        private CameraScreen? _screen;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _keyboard = new SimulatedKeyboard();
        }

        /// <summary>Play mode lasts the whole run, so the next stop gets the game without this one's windows, in the field.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = _timeScale;
            _keyboard?.Dispose();
            _keyboard = null;
            _screen?.Dispose();
            _screen = null;

            if (_group != Entity.Null)
            {
                CloseWindows();
                _game.Container.Resolve<ISimCommandSender>().ObserveGroup(_group);
                _group = Entity.Null;
                yield return _game.NextTick();
            }
        }

        [UnityTest]
        public IEnumerator FieldFight()
        {
            yield return StartInField();
            var hits = _game.Container.Resolve<HitNumbers>();
            yield return WaitUntil(() => hits.ActiveCount > 0, "the fight began");
            yield return Play(FightSeconds);
            Assert.That(_game.HasLivingMember(_group), Is.True, "the group in the field has a living member");
            AssertOpenWindows(0);
            Shoot("01-field-fight");
        }

        [UnityTest]
        public IEnumerator Village()
        {
            yield return StartInVillage();
            AssertOpenWindows(0);
            Shoot("02-village");
        }

        [UnityTest]
        public IEnumerator Inventory()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.I, WindowId.Inventory, Selected(), "03-inventory");
        }

        [UnityTest]
        public IEnumerator Skills()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.K, WindowId.Skills, Selected(), "04-skills");
        }

        [UnityTest]
        public IEnumerator Stats()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.T, WindowId.Stats, Selected(), "05-stats");
        }

        [UnityTest]
        public IEnumerator Groups()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.G, WindowId.Groups, Entity.Null, "06-groups");
        }

        [UnityTest]
        public IEnumerator Quests()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.J, WindowId.Quests, Entity.Null, "07-quests");
        }

        [UnityTest]
        public IEnumerator Stash()
        {
            yield return ShootBuildingWindow(BuildingKind.Storehouse, WindowId.Stash, "08-stash");
        }

        [UnityTest]
        public IEnumerator Shop()
        {
            yield return ShootBuildingWindow(BuildingKind.Shop, WindowId.Shop, "09-shop");
        }

        [UnityTest]
        public IEnumerator Forge()
        {
            yield return ShootBuildingWindow(BuildingKind.Forge, WindowId.Forge, "10-forge");
        }

        [UnityTest]
        public IEnumerator Tavern()
        {
            yield return ShootBuildingWindow(BuildingKind.Tavern, WindowId.Tavern, "11-tavern");
        }

        /// <summary>Esc with no window to close opens the settings.</summary>
        [UnityTest]
        public IEnumerator Settings()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.Escape, WindowId.Settings, Entity.Null, "12-settings");
        }

        [UnityTest]
        public IEnumerator Debug()
        {
            yield return StartInField();
            yield return ShootOpenedByKey(Key.Backquote, WindowId.Debug, Entity.Null, "13-debug");
        }

        /// <summary>The game at the tour's size: Quick start's group in the field, watched, and no window open.</summary>
        private IEnumerator StartInField()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Screenshots, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            _group = _game.Container.Resolve<WatchedLocation>().Group;
            // A new game opens the tavern by itself.
            CloseWindows();
            ShowOnCamera();
            yield return Play(SettleSeconds);
        }

        /// <summary>The hub view, by the group panel's button, while the group stays in the field.</summary>
        private IEnumerator StartInVillage()
        {
            yield return StartInField();
            var watched = _game.Container.Resolve<WatchedLocation>();
            _game.Container.Resolve<GroupPanelView>().HubButton.onClick.Invoke();
            yield return WaitUntil(() => watched.IsHub, "the hub view is watched");
            yield return Play(SettleSeconds);
        }

        private IEnumerator ShootOpenedByKey(Key key, WindowId id, Entity character, string name)
        {
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState());
            yield return ShootWindow(id, character, name);
        }

        /// <summary>The window a click on a building of the village opens.</summary>
        private IEnumerator ShootBuildingWindow(BuildingKind building, WindowId id, string name)
        {
            yield return StartInVillage();
            _game.Container.Resolve<BuildingOpeners>().Open(building);
            yield return ShootWindow(id, Entity.Null, name);
        }

        private IEnumerator ShootWindow(WindowId id, Entity character, string name)
        {
            // It draws and lays itself out in the frames after the one that opened it.
            yield return null;
            yield return null;
            yield return null;
            Assert.That(_game.Container.Resolve<WindowStack>().IsOpen(id, character), Is.True, $"the {id} window is open");
            AssertOpenWindows(1);
            Shoot(name);
        }

        private void AssertOpenWindows(int count)
        {
            // Closed views are inactive, so not found.
            var views = _game.Container.Resolve<WindowStack>().Layer.GetComponentsInChildren<WindowView>();
            Assert.That(views, Has.Length.EqualTo(count), "the windows on the screen");
        }

        /// <summary>Writes the screen as TestResults/screenshots/&lt;name&gt;.png.</summary>
        private void Shoot(string name)
        {
            string path;
            var picture = _game.Capture(_game.Container.Resolve<PresentationScene>().Camera);
            try
            {
                Assert.That((picture.width, picture.height), Is.EqualTo((Width, Height)));
                Assert.That(IsOneColor(picture), Is.False, "the picture is one flat color");
                path = _game.Save(picture, $"screenshots/{name}.png");
            }
            finally
            {
                Object.Destroy(picture);
            }

            Assert.That(File.Exists(path), Is.True, path);
        }

        private bool IsOneColor(Texture2D picture)
        {
            var pixels = picture.GetPixels32();
            return Array.TrueForAll(pixels, pixel => pixel.Equals(pixels[0]));
        }

        /// <summary>The camera and the canvas draw the tour's size from now on, so the windows are laid out for it too.</summary>
        private void ShowOnCamera()
        {
            var container = _game.Container;
            _screen = new CameraScreen(container.Resolve<PresentationScene>().Camera, container.Resolve<Canvas>(), container.Resolve<CanvasScaler>(), Width, Height);
            _screen.Show(container.Resolve<UiScale>().ScaleFor(Height));
        }

        private void CloseWindows()
        {
            var windows = _game.Container.Resolve<WindowStack>();
            while (windows.TryCloseFocused())
            {
            }
        }

        private Entity Selected()
        {
            var selected = _game.Container.Resolve<Selection>().Selected;
            Assert.That(selected, Is.Not.EqualTo(Entity.Null), "a character is selected");
            return selected;
        }

        /// <summary>Lets the game run at its normal speed.</summary>
        private IEnumerator Play(float seconds)
        {
            Time.timeScale = 1f;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
            }
        }

        private IEnumerator WaitUntil(Func<bool> isReached, string what)
        {
            Time.timeScale = 1f;
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (!isReached() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isReached(), Is.True, $"{what} within {WaitSeconds} s");
        }
    }
}
