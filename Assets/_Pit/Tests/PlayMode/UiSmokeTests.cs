using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.UIElements;
using VContainer;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The UI in the real game: the keys that reach it through the input actions, and what is on top of what. Run it
    /// through tools/run-editmode-tests.ps1 -Platform PlayMode.
    /// </summary>
    public sealed class UiSmokeTests
    {
        private const float ControlSeconds = 10f;
        // A point of the debug panel, from the screen's top right.
        private const float PanelPoint = 20f;

        private readonly GameScenes _game = new GameScenes();
        private readonly List<Object> _created = new List<Object>();
        private Keyboard? _keyboard;
        private float _timeScale;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            // A batchmode editor has no focused game view.
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            foreach (var created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
        }

        /// <summary>A digit key uses the hero's slot, paused so the request stays to be counted; on autobattle, or while the slot cools down, it sends nothing.</summary>
        [UnityTest]
        public IEnumerator DigitKey_UsesTheHeroSlot_UnderManualControlOnly()
        {
            yield return StartPaused();
            var entityManager = _game.World.EntityManager;
            var hero = _game.Container.Resolve<Selection>().Selected;
            var sender = _game.Container.Resolve<ISimCommandSender>();
            // Owned by the world and disposed with it.
            var uses = entityManager.CreateEntityQuery(ComponentType.ReadOnly<UseSkillBarSlotRequest>());
            try
            {
                Assert.That(entityManager.GetBuffer<SkillBarSlot>(hero, true)[0].SkillId.IsNone, Is.False, "precondition: the first slot is filled");
                yield return SetMode(hero, ControlMode.Auto);
                yield return Press(Key.Digit1);
                Assert.That(uses.CalculateEntityCount(), Is.Zero, "autobattle");

                yield return SetMode(hero, ControlMode.Manual);
                var skill = entityManager.GetBuffer<SkillBarSlot>(hero, true)[0].SkillId;
                new SkillCooldownEditor(entityManager.GetBuffer<SkillCooldown>(hero)).SetReadyTick(skill, uint.MaxValue);
                yield return null;
                yield return Press(Key.Digit1);
                Assert.That(uses.CalculateEntityCount(), Is.Zero, "cooling down");
                Assert.That(_game.Container.Resolve<BottomBarView>().CooldownLine.activeSelf, Is.True, "it says how long");

                entityManager.GetBuffer<SkillCooldown>(hero).Clear();
                yield return null;
                yield return Press(Key.Digit1);
                Assert.That(uses.CalculateEntityCount(), Is.EqualTo(1));
            }
            finally
            {
                entityManager.DestroyEntity(uses);
                sender.SetControlMode(hero, ControlMode.Auto);
            }
        }

        /// <summary>A click on the layout's lock is the interface's, so it never reaches the world.</summary>
        [UnityTest]
        public IEnumerator LayoutLock_IsClickedThroughTheCanvas()
        {
            yield return StartPaused();
            var layoutLock = _game.Container.Resolve<BottomBarView>().Lock;
            var hits = new List<RaycastResult>();
            // The overlay canvas's world units are screen pixels.
            var pointer = new PointerEventData(EventSystem.current) { position = layoutLock.Rect.TransformPoint(layoutLock.Rect.rect.center) };

            EventSystem.current.RaycastAll(pointer, hits);

            // The debug panel may lie over it on a small screen.
            var hit = hits.Find(candidate => candidate.module is GraphicRaycaster);
            Assert.That(hit.gameObject, Is.SameAs(layoutLock.gameObject));
        }

        /// <summary>The group panel shows Quick start's group, the watched one, and a click on it is the interface's.</summary>
        [UnityTest]
        public IEnumerator GroupPanel_ShowsTheQuickStartGroup_AndTakesTheClickFromTheWorld()
        {
            yield return StartPaused();
            var container = _game.Container;
            var entityManager = _game.World.EntityManager;
            var hero = container.Resolve<Selection>().Selected;
            var sender = container.Resolve<ISimCommandSender>();
            // Owned by the world and disposed with it.
            var moves = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ManualMoveRequest>());
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return SetMode(hero, ControlMode.Manual);
                var shown = container.Resolve<GroupPanelView>().Groups.Single(entry => entry.gameObject.activeInHierarchy);
                var group = entityManager.GetComponentData<GroupMember>(hero).Group;
                Assert.That(shown.Group, Is.EqualTo(group));
                Assert.That(shown.Name.text, Is.EqualTo(entityManager.GetComponentData<GroupName>(group).Value.ToString()));
                Assert.That(shown.Frame.sprite, Is.SameAs(shown.Watched));
                Assert.That(shown.Members[0].Drawn.Character, Is.EqualTo(hero));
                Assert.That(shown.Members[0].Name.text, Is.EqualTo(entityManager.GetComponentData<CharacterName>(hero).Value.ToString()));

                var row = (RectTransform)shown.Members[0].transform;
                var rect = (RectTransform)shown.transform;
                // On the member, then on the frame's top edge, above the group's name.
                foreach (var point in new[] { row.TransformPoint(row.rect.center), rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMax - 2f)) })
                {
                    yield return Click(mouse, point);
                    Assert.That(container.Resolve<EventSystemPointer>().IsPointerOverUi(), Is.True);
                    Assert.That(moves.CalculateEntityCount(), Is.Zero, "no order");
                    Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(hero));
                }
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                entityManager.DestroyEntity(moves);
                sender.SetControlMode(hero, ControlMode.Auto);
            }
        }

        /// <summary>The panel's Groups button and the G key open the groups window; while its name field is typed in, the keyboard is the field's.</summary>
        [UnityTest]
        public IEnumerator GroupsWindow_OpensByButtonAndKey_AndItsFieldTakesTheKeyboard()
        {
            yield return StartPaused();
            var container = _game.Container;
            var entityManager = _game.World.EntityManager;
            var hero = container.Resolve<Selection>().Selected;
            var sender = container.Resolve<ISimCommandSender>();
            var windows = container.Resolve<WindowStack>();
            var canvas = container.Resolve<Canvas>();
            var debugPanel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            // Owned by the world and disposed with it.
            var uses = entityManager.CreateEntityQuery(ComponentType.ReadOnly<UseSkillBarSlotRequest>());
            var modes = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SetControlModeRequest>());
            var moves = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ManualMoveRequest>());
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                // It covers the window's right half on the batchmode screen.
                debugPanel.style.display = DisplayStyle.None;
                yield return SetMode(hero, ControlMode.Manual);
                yield return Click(mouse, CenterOf(container.Resolve<GroupPanelView>().GroupsButton));
                Assert.That(windows.IsOpen(WindowId.Groups), Is.True, "the button");
                yield return Press(Key.Escape);
                Assert.That(windows.IsOpen(WindowId.Groups), Is.False, "Esc");
                yield return Press(Key.G);
                Assert.That(windows.IsOpen(WindowId.Groups), Is.True, "the key");

                var view = canvas.GetComponentInChildren<GroupsWindowView>();
                yield return Click(mouse, CenterOf(view.AddTile));
                // The window redraws at the end of the frame that clicked.
                yield return null;
                Assert.That(view.Create.isActiveAndEnabled, Is.True);
                var field = view.Create.Name.Field;
                yield return Click(mouse, CenterOf(field));
                Assert.That(field.isFocused, Is.True);
                // Those the other tests left behind, paused.
                entityManager.DestroyEntity(modes);
                var camera = container.Resolve<CameraRig>();
                camera.Pan(Vector2.right);
                Assert.That(camera.IsFollowing, Is.False, "precondition: the camera is free");
                foreach (var key in new[] { Key.Space, Key.Digit1, Key.Digit2, Key.Digit0, Key.G, Key.Enter })
                {
                    yield return Press(key);
                }

                Assert.That(camera.IsFollowing, Is.False, "Enter ended the typing and nothing else");
                Assert.That(uses.CalculateEntityCount(), Is.Zero, "no skill was used");
                Assert.That(modes.CalculateEntityCount(), Is.Zero, "autobattle wasn't switched");
                Assert.That(moves.CalculateEntityCount(), Is.Zero, "no click reached the world");

                yield return Click(mouse, CenterOf(field));
                yield return Press(Key.Escape);
                Assert.That(field.isFocused, Is.False, "Esc leaves the field");
                Assert.That(windows.IsOpen(WindowId.Groups), Is.True, "and not the window");
                yield return Press(Key.Space);
                Assert.That(modes.CalculateEntityCount(), Is.EqualTo(1), "the keys are the game's again");
                yield return Press(Key.Escape);
                Assert.That(windows.IsOpen(WindowId.Groups), Is.False);
            }
            finally
            {
                debugPanel.style.display = DisplayStyle.Flex;
                while (windows.IsOpen(WindowId.Groups))
                {
                    windows.CloseNewest();
                }

                InputSystem.RemoveDevice(mouse);
                entityManager.DestroyEntity(uses);
                entityManager.DestroyEntity(modes);
                entityManager.DestroyEntity(moves);
                container.Resolve<CameraRig>().Follow();
                sender.SetControlMode(hero, ControlMode.Auto);
            }
        }

        /// <summary>A click of the mouse on a group's tile opens its settings, a press that became a drag doesn't; Esc in the name field forgets the edit, leaving it renames.</summary>
        [UnityTest]
        public IEnumerator GroupSettings_OpenByClick_EscForgetsTheName()
        {
            yield return StartPaused();
            var container = _game.Container;
            var entityManager = _game.World.EntityManager;
            var windows = container.Resolve<WindowStack>();
            var debugPanel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            // Owned by the world and disposed with it.
            var renames = entityManager.CreateEntityQuery(ComponentType.ReadOnly<RenameGroupRequest>());
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                debugPanel.style.display = DisplayStyle.None;
                yield return Press(Key.G);
                var view = container.Resolve<Canvas>().GetComponentInChildren<GroupsWindowView>();
                var center = CenterOf(view.Tiles[0]);
                yield return Drag(mouse, center + Vector2.left * EventSystem.current.pixelDragThreshold, center + Vector2.right * EventSystem.current.pixelDragThreshold);
                yield return null;
                Assert.That(view.Settings.isActiveAndEnabled, Is.False, "a drag let go on the tile it began on");
                yield return Click(mouse, center);
                yield return null;
                Assert.That(view.Settings.isActiveAndEnabled, Is.True);

                var field = view.Settings.Name.Field;
                string name = field.text;
                yield return Click(mouse, CenterOf(field));
                Assert.That(field.isFocused, Is.True);
                field.text = "Scouts";
                yield return Press(Key.Escape);
                Assert.That(field.isFocused, Is.False);
                Assert.That(windows.IsOpen(WindowId.Groups), Is.True);
                Assert.That(field.text, Is.EqualTo(name), "forgotten");
                Assert.That(renames.CalculateEntityCount(), Is.Zero);

                yield return Click(mouse, CenterOf(field));
                field.text = "Scouts";
                yield return Press(Key.Enter);
                Assert.That(field.isFocused, Is.False);
                Assert.That(renames.CalculateEntityCount(), Is.EqualTo(1));

                // A new group's name isn't an edit of one.
                yield return Click(mouse, CenterOf(view.AddTile));
                yield return null;
                var newName = view.Create.Name.Field;
                yield return Click(mouse, CenterOf(newName));
                newName.text = "Scouts";
                yield return Press(Key.Escape);
                Assert.That(newName.isFocused, Is.False);
                Assert.That(newName.text, Is.EqualTo("Scouts"));
            }
            finally
            {
                debugPanel.style.display = DisplayStyle.Flex;
                while (windows.IsOpen(WindowId.Groups))
                {
                    windows.CloseNewest();
                }

                InputSystem.RemoveDevice(mouse);
                entityManager.DestroyEntity(renames);
            }
        }

        /// <summary>
        /// The real mouse drags the groups window by its title, not by its body: the drag ends the typing of a name, as any
        /// click outside the field does. A pool character is then dragged onto a tile of the moved window.
        /// </summary>
        [UnityTest]
        public IEnumerator GroupsWindow_MovedByItsTitle_TakesDropsThere()
        {
            yield return StartPaused();
            var container = _game.Container;
            var entityManager = _game.World.EntityManager;
            var windows = container.Resolve<WindowStack>();
            var debugPanel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            // Owned by the world and disposed with it.
            var renames = entityManager.CreateEntityQuery(ComponentType.ReadOnly<RenameGroupRequest>());
            var moves = entityManager.CreateEntityQuery(ComponentType.ReadOnly<MoveMemberRequest>());
            var wallets = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PlayerWallet>());
            var wallet = wallets.GetSingleton<PlayerWallet>();
            var characters = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>(), ComponentType.ReadOnly<GroupMember>());
            var recruit = Entity.Null;
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                debugPanel.style.display = DisplayStyle.None;
                wallets.SetSingleton(new PlayerWallet { Gold = long.MaxValue / 2 });
                var known = AllOf(characters);
                container.Resolve<ISimCommandSender>().Hire("Recruit", new ContentId("warrior"));
                Time.timeScale = 1f;
                float deadline = Time.realtimeSinceStartup + ControlSeconds;
                while (characters.CalculateEntityCount() == known.Length && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Time.timeScale = 0f;
                recruit = AllOf(characters).Except(known).Single();
                yield return null;
                yield return Press(Key.G);
                var view = container.Resolve<Canvas>().GetComponentInChildren<GroupsWindowView>();
                var frame = view.GetComponent<WindowView>();
                yield return Click(mouse, CenterOf(view.Tiles[0]));
                yield return null;
                var field = view.Settings.Name.Field;
                yield return Click(mouse, CenterOf(field));
                field.text = "Scouts";

                // The whole window stays on the batchmode screen.
                var offset = new Vector2(64f, -48f);
                var start = frame.Rect.position;
                var title = CenterOf(frame.TitleBand);
                yield return Drag(mouse, title, title + offset);
                Assert.That(Vector2.Distance(frame.Rect.position, (Vector2)start + offset), Is.LessThan(1f), "moved with the mouse");
                Assert.That(field.isFocused, Is.False, "the typing ended");
                Assert.That(renames.CalculateEntityCount(), Is.EqualTo(1), "and renamed, as by any click outside the field");

                yield return Click(mouse, CenterOf(view.PoolTile));
                yield return null;
                var place = frame.Rect.position;
                foreach (var part in new Component[] { view.Pool, view.PoolTile, frame.CloseButton })
                {
                    yield return Drag(mouse, CenterOf(part), CenterOf(part) + Vector2.left * 40f);
                    Assert.That(frame.Rect.position, Is.EqualTo(place), part.name);
                }

                var row = view.Pool.Rows.Single(candidate => candidate.isActiveAndEnabled && candidate.Drawn.Character == recruit);
                var tile = view.Tiles[0];
                var from = CenterOf(row);
                var to = CenterOf(tile);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = from });
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = from }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = to }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                Assert.That(view.DragLabel.gameObject.activeInHierarchy, Is.True);
                Assert.That(Vector2.Distance(view.DragLabel.position, to), Is.LessThan(1f), "the name is at the pointer");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = to });
                yield return null;
                yield return null;

                Assert.That(moves.CalculateEntityCount(), Is.EqualTo(1));
                var move = moves.GetSingleton<MoveMemberRequest>();
                Assert.That(move.Character, Is.EqualTo(recruit));
                Assert.That(move.ToGroup, Is.EqualTo(tile.Group));
                Assert.That(frame.Rect.position, Is.EqualTo(place), "a character's drag moves no window");
            }
            finally
            {
                debugPanel.style.display = DisplayStyle.Flex;
                while (windows.IsOpen(WindowId.Groups))
                {
                    windows.CloseNewest();
                }

                InputSystem.RemoveDevice(mouse);
                entityManager.DestroyEntity(renames);
                entityManager.DestroyEntity(moves);
                if (entityManager.Exists(recruit))
                {
                    entityManager.DestroyEntity(recruit);
                }

                wallets.SetSingleton(wallet);
            }
        }

        /// <summary>Esc, through the input action, closes the window opened last. The UI loop runs over a stack of test windows.</summary>
        [UnityTest]
        public IEnumerator Esc_ClosesTheNewestWindow()
        {
            yield return StartPaused();
            var container = _game.Container;
            var hero = _game.Container.Resolve<Selection>().Selected;
            var config = ScriptableObject.CreateInstance<UiConfig>();
            _created.Add(config);
            config.WindowPrefabs = new[]
            {
                new WindowPrefab { Id = WindowId.Inventory, Prefab = CreateWindowPrefab() },
                new WindowPrefab { Id = WindowId.Skills, Prefab = CreateWindowPrefab() },
            };
            var factories = new IWindowFactory[] { new PlainWindowFactory(WindowId.Inventory), new PlainWindowFactory(WindowId.Skills) };
            using var windows = new WindowStack(_game.World, config, container.Resolve<Canvas>(), new ViewDestroyer(), factories);
            var loop = new UiLoop(container.Resolve<UiScale>(), container.Resolve<Controls>(), container.Resolve<GroupReorders>(), windows, container.Resolve<GroupPanelController>(), container.Resolve<BottomBarController>());
            windows.Open(WindowId.Inventory, hero);
            windows.Open(WindowId.Skills, hero);
            yield return null;
            loop.LateTick();
            Assert.That(windows.IsOpen(WindowId.Skills, hero), Is.True, "nothing closes without the key");

            InputSystem.QueueStateEvent(_keyboard!, new KeyboardState(Key.Escape));
            yield return null;
            loop.LateTick();
            InputSystem.QueueStateEvent(_keyboard!, new KeyboardState());
            yield return null;
            loop.LateTick();

            Assert.That(windows.IsOpen(WindowId.Skills, hero), Is.False, "the newest is closed");
            Assert.That(windows.IsOpen(WindowId.Inventory, hero), Is.True, "only the newest");
        }

        /// <summary>Where the debug panel and the canvas overlap, the panel takes the click.</summary>
        [UnityTest]
        public IEnumerator DebugPanel_IsOverTheCanvas()
        {
            yield return StartPaused();
            var cover = new GameObject("Cover", typeof(RectTransform), typeof(Image));
            _created.Add(cover);
            var rect = (RectTransform)cover.transform;
            rect.SetParent(_game.Container.Resolve<Canvas>().transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            yield return null;
            yield return null;

            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width - PanelPoint, Screen.height - PanelPoint) }, hits);

            Assert.That(hits, Has.Count.GreaterThanOrEqualTo(2), "the panel and the cover are both there");
            Assert.That(hits[0].module, Is.InstanceOf<PanelRaycaster>(), "the panel is on top");
            Assert.That(hits.Exists(hit => hit.gameObject == cover), Is.True);
        }

        private Entity[] AllOf(EntityQuery query)
        {
            using var entities = query.ToEntityArray(Allocator.Temp);
            return entities.ToArray();
        }

        private IEnumerator StartPaused()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            Time.timeScale = 0f;
            yield return null;
            yield return null;
        }

        /// <summary>Lets the game run until the character is in a control mode, then pauses it again.</summary>
        private IEnumerator SetMode(Entity character, ControlMode mode)
        {
            var entityManager = _game.World.EntityManager;
            if (entityManager.GetComponentData<Control>(character).Mode != mode)
            {
                _game.Container.Resolve<ISimCommandSender>().SetControlMode(character, mode);
            }

            Time.timeScale = 1f;
            float deadline = Time.realtimeSinceStartup + ControlSeconds;
            while (entityManager.GetComponentData<Control>(character).Mode != mode && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Time.timeScale = 0f;
            Assert.That(entityManager.GetComponentData<Control>(character).Mode, Is.EqualTo(mode));
            yield return null;
            yield return null;
        }

        private IEnumerator Click(Mouse mouse, Vector2 point)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
        }

        private IEnumerator Drag(Mouse mouse, Vector2 from, Vector2 to)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = to }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = to });
            yield return null;
        }

        /// <summary>On the screen: the overlay canvas's world units are its pixels.</summary>
        private Vector2 CenterOf(Component component)
        {
            var rect = (RectTransform)component.transform;
            return rect.TransformPoint(rect.rect.center);
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard!, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard!, new KeyboardState());
            yield return null;
            yield return null;
        }

        private WindowView CreateWindowPrefab()
        {
            var root = new GameObject("Window", typeof(RectTransform));
            _created.Add(root);
            var view = root.AddComponent<WindowView>();
            view.TitleBand = CreateChild(root.transform);
            view.Content = CreateChild(root.transform);
            view.Title = CreateChild(view.TitleBand).gameObject.AddComponent<TMPro.TextMeshProUGUI>();
            view.CloseButton = CreateChild(view.TitleBand).gameObject.AddComponent<Button>();
            return view;
        }

        private RectTransform CreateChild(Transform parent)
        {
            var child = new GameObject("Part", typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private sealed class PlainWindowFactory : IWindowFactory
        {
            public PlainWindowFactory(WindowId id)
            {
                Id = id;
            }

            public WindowId Id { get; }

            public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
            {
                return new PlainWindow(Id, character);
            }
        }

        private sealed class PlainWindow : IWindow
        {
            public PlainWindow(WindowId id, Entity character)
            {
                Id = id;
                Character = character;
            }

            public WindowId Id { get; }

            public WindowKind Kind => WindowKind.Character;

            public Entity Character { get; }

            public void Refresh()
            {
            }

            public void Close()
            {
            }
        }
    }
}
