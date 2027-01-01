using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Inventory;
using Pit.UI.TopBar;
using Pit.UI.Training;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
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

        private readonly GameScenes _game = new GameScenes();
        private readonly List<Object> _created = new List<Object>();
        private SimulatedKeyboard? _keyboard;
        // Two open windows, the second over the first.
        private WindowView _below = null!;
        private WindowView _top = null!;
        private float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _keyboard = new SimulatedKeyboard();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            _keyboard?.Dispose();
            _keyboard = null;
            foreach (var created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
        }

        /// <summary>A digit key uses the hero's slot, whose skill, Double strike, is aimed at an enemy first; on autobattle, or while the slot cools down, it does nothing.</summary>
        [UnityTest]
        public IEnumerator DigitKey_UsesTheHeroSlot_UnderManualControlOnly()
        {
            yield return StartPaused();
            var entityManager = _game.World.EntityManager;
            var hero = _game.Container.Resolve<Selection>().Selected;
            var sender = _game.Container.Resolve<ISimCommandSender>();
            // Owned by the world and disposed with it.
            var uses = entityManager.CreateEntityQuery(ComponentType.ReadOnly<UseSkillBarSlotRequest>());
            var aiming = _game.Container.Resolve<Aiming>();
            try
            {
                Assert.That(entityManager.GetBuffer<SkillBarSlot>(hero, true)[0].SkillId, Is.EqualTo(new ContentId("double_strike")), "precondition");
                yield return SetMode(hero, ControlMode.Auto);
                yield return Press(Key.Digit1);
                Assert.That((uses.CalculateEntityCount(), aiming.IsOn), Is.EqualTo((0, false)), "autobattle");

                yield return SetMode(hero, ControlMode.Manual);
                var skill = entityManager.GetBuffer<SkillBarSlot>(hero, true)[0].SkillId;
                new SkillCooldownEditor(entityManager.GetBuffer<SkillCooldown>(hero)).SetReadyTick(skill, uint.MaxValue);
                yield return _game.NextTick();
                yield return Press(Key.Digit1);
                Assert.That((uses.CalculateEntityCount(), aiming.IsOn), Is.EqualTo((0, false)), "cooling down");
                Assert.That(_game.Container.Resolve<BottomBarView>().CooldownLine.activeSelf, Is.True, "it says how long");

                entityManager.GetBuffer<SkillCooldown>(hero).Clear();
                yield return _game.NextTick();
                yield return Press(Key.Digit1);
                Assert.That(aiming.IsAt(hero, 0), Is.True);
            }
            finally
            {
                aiming.TryCancel();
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

            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject, Is.SameAs(layoutLock.gameObject));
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
            var camera = container.Resolve<CameraRig>();
            var screen = new MapScreen(container.Resolve<PresentationScene>(), container.Resolve<PresentationConfig>(), container.Resolve<IsoProjection>(), camera);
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
                // Above the group's name.
                var edge = rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMax - 2f));
                foreach (var point in new[] { row.TransformPoint(row.rect.center), edge })
                {
                    yield return Click(mouse, point);
                    Assert.That(container.Resolve<EventSystemPointer>().IsPointerOverUi(), Is.True);
                    Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(hero));
                }

                // The camera may be by the map's edge, with nothing behind the panel.
                screen.LookAt((float2)container.Resolve<WatchedLocation>().Size / 2f);
                yield return screen.Settle(() => null);
                // The button that orders; on the member it would open the inventory. Without the panel it would be a move order.
                Assert.That(container.Resolve<WorldPointer>().Pick(edge).Kind, Is.EqualTo(PointerHitKind.Ground), "precondition: ground behind the panel");
                yield return Press(mouse, edge, MouseButton.Right);
                Assert.That(moves.CalculateEntityCount(), Is.Zero, "no order");
            }
            finally
            {
                camera.Follow();
                InputSystem.RemoveDevice(mouse);
                entityManager.DestroyEntity(moves);
                sender.SetControlMode(hero, ControlMode.Auto);
            }
        }

        /// <summary>The mouse rests on a member's entry, then a window opens and is put over it: the entry isn't pointed at any more.</summary>
        [UnityTest]
        public IEnumerator MemberEntry_Hovered_UntilAWindowIsOverIt()
        {
            yield return StartPaused();
            var container = _game.Container;
            var windows = container.Resolve<WindowStack>();
            var aiming = container.Resolve<Aiming>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var entry = container.Resolve<GroupPanelView>().Groups.Single(group => group.gameObject.activeInHierarchy).Members[0];
                var point = CenterOf(entry);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                yield return null;
                yield return null;
                Assert.That(entry.Drawn.Character, Is.EqualTo(container.Resolve<Selection>().Selected), "precondition: the hero's entry");
                Assert.That(aiming.HoveredMember, Is.EqualTo(entry.Drawn.Character));

                yield return Press(Key.G);
                var window = container.Resolve<Canvas>().GetComponentInChildren<GroupsWindowView>().GetComponent<WindowView>();
                window.Rect.position += (Vector3)(point - CenterOf(window));
                yield return null;
                yield return null;
                Assert.That(WindowAt(point), Is.SameAs(window), "precondition: the window is over the entry");
                Assert.That(aiming.HoveredMember, Is.EqualTo(Entity.Null));
            }
            finally
            {
                CloseGroups(windows);
                InputSystem.RemoveDevice(mouse);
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
            // Owned by the world and disposed with it.
            var uses = entityManager.CreateEntityQuery(ComponentType.ReadOnly<UseSkillBarSlotRequest>());
            var modes = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SetControlModeRequest>());
            var moves = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ManualMoveRequest>());
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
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
                // An order, if it reached the world.
                yield return Press(mouse, CenterOf(field), MouseButton.Right);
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
                while (windows.IsOpen(WindowId.Groups))
                {
                    windows.TryCloseFocused();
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
            // Owned by the world and disposed with it.
            var renames = entityManager.CreateEntityQuery(ComponentType.ReadOnly<RenameGroupRequest>());
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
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
                while (windows.IsOpen(WindowId.Groups))
                {
                    windows.TryCloseFocused();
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
                var rich = wallet;
                rich.Gold = long.MaxValue / 2;
                wallets.SetSingleton(rich);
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
                Assert.That(_game.Container.Resolve<DragIcon>().Label.activeInHierarchy, Is.True);
                Assert.That(Vector2.Distance(_game.Container.Resolve<DragIcon>().transform.position, to), Is.LessThan(1f), "the name is at the pointer");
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
                while (windows.IsOpen(WindowId.Groups))
                {
                    windows.TryCloseFocused();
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

        /// <summary>Esc, through the input action, closes the focused window: here the one opened last. The UI loop runs over a stack of test windows.</summary>
        [UnityTest]
        public IEnumerator Esc_ClosesTheNewestWindow()
        {
            yield return StartPaused();
            var container = _game.Container;
            var hero = _game.Container.Resolve<Selection>().Selected;
            var config = ScriptableObject.CreateInstance<UiConfig>();
            _created.Add(config);
            // The game's bar, which a window's first place keeps clear.
            config.BottomBarPrefab = container.Resolve<UiConfig>().BottomBarPrefab;
            config.WindowPrefabs = new[]
            {
                new WindowPrefab { Id = WindowId.Inventory, Prefab = CreateWindowPrefab() },
                new WindowPrefab { Id = WindowId.Skills, Prefab = CreateWindowPrefab() },
            };
            var factories = new IWindowFactory[] { new PlainWindowFactory(WindowId.Inventory), new PlainWindowFactory(WindowId.Skills) };
            using var windows = new WindowStack(_game.World, config, container.Resolve<Canvas>(), new ViewDestroyer(), container.Resolve<ITrainingWindows>(), factories);
            var loop = new UiLoop(container.Resolve<UiScale>(), container.Resolve<Controls>(), container.Resolve<GroupReorders>(), container.Resolve<Pit.Presentation.Roster.QuestsReader>(), windows, container.Resolve<GroupPanelController>(), container.Resolve<TopBarController>(), container.Resolve<BottomBarController>(), container.Resolve<UiDrag>(), container.Resolve<ConfirmDialog>(), container.Resolve<Aiming>(), container.Resolve<ItemCard>(), container.Resolve<CharacterWindowKeys>(), container.Resolve<ContentFacts>(), container.Resolve<BuildingTip>(), container.Resolve<Pit.UI.NewGame.NewGameScreen>(), container.Resolve<Pit.UI.LoadCurtain>(), container.Resolve<Pit.UI.Npc.NpcTalks>(), container.Resolve<MessageDialog>(), container.Resolve<Pit.UI.SaveMessages>(), container.Resolve<SelectedSets>(), container.Resolve<KnownRecipes>(), container.Resolve<ItemTooltip>(), container.Resolve<Pit.UI.Statistics.StatisticsController>(), container.Resolve<QuestPlateController>());
            windows.Open(WindowId.Inventory, hero);
            windows.Open(WindowId.Skills, hero);
            yield return null;
            loop.LateTick();
            Assert.That(windows.IsOpen(WindowId.Skills, hero), Is.True, "nothing closes without the key");

            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState(Key.Escape));
            yield return null;
            loop.LateTick();
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState());
            yield return null;
            loop.LateTick();

            Assert.That(windows.IsOpen(WindowId.Skills, hero), Is.False, "the newest is closed");
            Assert.That(windows.IsOpen(WindowId.Inventory, hero), Is.True, "only the newest");
        }

        /// <summary>A press of any mouse button anywhere on a window brings it over the other; Esc closes the one pressed last, then the other.</summary>
        [UnityTest]
        public IEnumerator Press_BringsWindowToFront_OverEarlierOnes()
        {
            yield return StartPaused();
            yield return OpenTwoWindows();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                Assert.That(WindowAt(Shared), Is.SameAs(_top), "precondition: the one opened last is over the other");

                yield return Press(mouse, CenterOf(_below.Content), MouseButton.Left);
                Assert.That(WindowAt(Shared), Is.SameAs(_below), "its button, as soon as it is pressed");

                yield return Press(mouse, OnTop, MouseButton.Right);
                Assert.That(WindowAt(Shared), Is.SameAs(_top), "its empty body, the right button");

                yield return Press(mouse, CenterOf(_below.Content), MouseButton.Middle);
                Assert.That(WindowAt(Shared), Is.SameAs(_below), "the middle button");

                yield return Drag(mouse, OnTop, OnTop + Vector2.right * 5f);
                Assert.That(WindowAt(Shared), Is.SameAs(_top), "a drag");

                // The left one is down all the while.
                InputSystem.QueueStateEvent(mouse, new MouseState { position = OnTop }.WithButton(MouseButton.Left));
                yield return null;
                var point = CenterOf(_below.Content);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                Assert.That(WindowAt(Shared), Is.SameAs(_top), "moved over a window, not pressed");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return null;
                yield return null;
                Assert.That(WindowAt(Shared), Is.SameAs(_below), "a second button");
                // Let go over the other window, which is no press.
                InputSystem.QueueStateEvent(mouse, new MouseState { position = OnTop });
                yield return null;
                yield return null;
                Assert.That(WindowAt(Shared), Is.SameAs(_below), "a release");

                yield return Press(Key.Escape);
                Assert.That(IsClosed(_below), Is.True, "Esc closes the focused one");
                Assert.That(IsClosed(_top), Is.False);
                yield return Press(Key.Escape);
                Assert.That(IsClosed(_top), Is.True);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        /// <summary>The first press on a window that is behind is the control's too.</summary>
        [UnityTest]
        public IEnumerator PressOnItsButton_StillClicks()
        {
            yield return StartPaused();
            yield return OpenTwoWindows();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                int clicks = 0;
                _below.Content.GetComponent<Button>().onClick.AddListener(() => clicks++);
                var probe = _below.Content.gameObject.AddComponent<PressProbe>();
                probe.Window = _below.transform;

                yield return Click(mouse, CenterOf(_below.Content));

                Assert.That(clicks, Is.EqualTo(1));
                Assert.That(probe.Front, Is.SameAs(_below.transform), "already in front when its control hears of the press");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator PressOnBarOrWorld_KeepsOrder()
        {
            yield return StartPaused();
            yield return OpenTwoWindows();
            var mouse = InputSystem.AddDevice<Mouse>();
            var cover = new GameObject("Cover", typeof(RectTransform), typeof(Image));
            _created.Add(cover);
            try
            {
                var container = _game.Container;
                var bar = CenterOf(container.Resolve<BottomBarView>().Lock);
                var panel = CenterOf(container.Resolve<GroupPanelView>().GroupsButton);
                var world = new Vector2(Screen.width - 4f, Screen.height - 4f);
                Assert.That(HitAt(bar), Is.Not.Null, "precondition: the bar");
                Assert.That(HitAt(panel), Is.Not.Null, "precondition: the group panel");
                Assert.That(HitAt(world), Is.Null, "precondition: the world");
                foreach (var point in new[] { bar, panel, world })
                {
                    // The hero is on autobattle, so a right click in the world orders nothing.
                    yield return Press(mouse, point, MouseButton.Right);
                    yield return Press(mouse, point, MouseButton.Middle);
                    Assert.That(WindowAt(Shared), Is.SameAs(_top));
                }

                // Something over the window that takes the pointer.
                var rect = (RectTransform)cover.transform;
                rect.SetParent(container.Resolve<Canvas>().transform, false);
                rect.position = CenterOf(_below.Content);
                rect.sizeDelta = new Vector2(10f, 10f);
                yield return null;
                yield return null;
                Assert.That(HitAt(rect.position), Is.SameAs(cover), "precondition: it is over the window");
                yield return Press(mouse, rect.position, MouseButton.Left);
                Assert.That(WindowAt(Shared), Is.SameAs(_top));

                yield return Press(Key.Escape);
                Assert.That(IsClosed(_top), Is.True, "Esc closes the one opened last");
                Assert.That(IsClosed(_below), Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        /// <summary>A press outside the question is No and nothing else: no order in the world, no click of a window's button; the next one works.</summary>
        [UnityTest]
        public IEnumerator Confirm_PressOutside_IsConsumed()
        {
            yield return StartPaused();
            var container = _game.Container;
            var entityManager = _game.World.EntityManager;
            var hero = container.Resolve<Selection>().Selected;
            var dialog = container.Resolve<ConfirmDialog>();
            var windows = container.Resolve<WindowStack>();
            // Owned by the world and disposed with it.
            var orders = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAny<ManualMoveRequest, ManualAttackRequest>());
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return SetMode(hero, ControlMode.Manual);
                // Between the hero in the middle of the screen and its top, over the dialog.
                var ground = new Vector2(Screen.width * 0.5f, Screen.height * 0.7f);
                Assert.That(HitAt(ground), Is.Null, "precondition: the world");
                dialog.Ask(container.Resolve<BottomBarView>(), "Title", "Question?", () => Assert.Fail("not asked"));
                yield return null;
                Assert.That(HitAt(ground), Is.SameAs(dialog.Shade.gameObject), "precondition: outside the dialog");
                yield return Press(mouse, ground, MouseButton.Right);
                yield return null;
                Assert.That(dialog.IsOpen, Is.False);
                Assert.That(orders.CalculateEntityCount(), Is.Zero, "no order");
                yield return Press(mouse, ground, MouseButton.Right);
                yield return null;
                Assert.That(orders.CalculateEntityCount(), Is.EqualTo(1), "the next click is an order");

                yield return Press(Key.G);
                var view = container.Resolve<Canvas>().GetComponentInChildren<GroupsWindowView>();
                var add = CenterOf(view.AddTile);
                dialog.Ask(view, "Title", "Question?", () => Assert.Fail("not asked"));
                yield return null;
                Assert.That(HitAt(add), Is.SameAs(dialog.Shade.gameObject), "the shade is over a window, whose layer is a canvas of its own");
                yield return Click(mouse, add);
                yield return null;
                Assert.That(dialog.IsOpen, Is.False);
                Assert.That(view.Create.isActiveAndEnabled, Is.False, "no click");
                yield return Click(mouse, add);
                yield return null;
                Assert.That(view.Create.isActiveAndEnabled, Is.True, "the next one is a click");
            }
            finally
            {
                dialog.TryCancel();
                CloseGroups(windows);
                InputSystem.RemoveDevice(mouse);
                entityManager.DestroyEntity(orders);
                container.Resolve<ISimCommandSender>().SetControlMode(hero, ControlMode.Auto);
            }
        }

        /// <summary>A press on the card leaves it open; one on a button closes it and is the button's click too.</summary>
        [UnityTest]
        public IEnumerator ItemCard_PressOnAButton_ClosesItAndClicks()
        {
            yield return StartPaused();
            var container = _game.Container;
            var card = container.Resolve<ItemCard>();
            var layoutLock = container.Resolve<BottomBarView>().Lock.Padlock.Control;
            var mouse = InputSystem.AddDevice<Mouse>();
            int clicks = 0;
            void Count() => clicks++;
            layoutLock.onClick.AddListener(Count);
            try
            {
                card.Open(new CardSlot((RectTransform)container.Resolve<GroupPanelView>().GroupsButton.transform, new ShownItem(new ContentId("iron_sword"))));
                yield return null;
                yield return Click(mouse, CenterOf(card));
                Assert.That(card.IsOpen, Is.True, "a press on the card");

                yield return Click(mouse, CenterOf(layoutLock));

                Assert.That(card.IsOpen, Is.False);
                Assert.That(clicks, Is.EqualTo(1));
            }
            finally
            {
                card.TryClose();
                layoutLock.onClick.RemoveListener(Count);
                if (clicks > 0)
                {
                    // The lock as it was.
                    layoutLock.onClick.Invoke();
                }

                InputSystem.RemoveDevice(mouse);
            }
        }

        /// <summary>The bottom bar's button opens the hero's inventory; a click on worn gear shows its card, padlock included, and I closes the window.</summary>
        [UnityTest]
        public IEnumerator InventoryWindow_OpensFromTheBar_ShowsTheHerosGear()
        {
            yield return StartPaused();
            var container = _game.Container;
            var hero = container.Resolve<Selection>().Selected;
            var windows = container.Resolve<WindowStack>();
            var card = container.Resolve<ItemCard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return Click(mouse, CenterOf(container.Resolve<BottomBarView>().InventoryButton));
                yield return null;
                Assert.That(windows.IsOpen(WindowId.Inventory, hero), Is.True);
                var view = container.Resolve<Canvas>().GetComponentInChildren<InventoryView>();
                var worn = _game.World.EntityManager.GetBuffer<EquipmentSlot>(hero, true);
                var gear = Enumerable.Range(0, worn.Length).Select(slot => worn[slot].ItemId).ToArray();
                Assert.That(gear, Has.Some.Matches<ContentId>(item => !item.IsNone), "precondition: the hero wears something");
                Assert.That(view.Equipment.Select(slot => slot.Item.Id), Is.EqualTo(gear));
                Assert.That(view.Bag, Is.Not.Empty);
                Assert.That(view.Portrait.Layers[0].sprite != null, Is.True, "the hero is drawn");

                var first = view.Equipment.First(slot => !slot.Item.IsNone);
                yield return Click(mouse, CenterOf(first));
                yield return null;
                Assert.That(card.IsOpen, Is.True);
                Assert.That(card.Lock.gameObject.activeSelf, Is.True, "worn gear locks too (Yura, 2026-12-12)");
                yield return Click(mouse, CenterOf(first));
                yield return null;
                Assert.That(card.IsOpen, Is.False);

                yield return Press(Key.I);
                Assert.That(windows.IsOpen(WindowId.Inventory, hero), Is.False);
            }
            finally
            {
                card.TryClose();
                windows.TryCloseFocused();
                InputSystem.RemoveDevice(mouse);
            }
        }

        /// <summary>
        /// The dev tools' window is the game canvas' own: ` opens it and Esc closes it, the wrench opens it too, it takes the
        /// pointer over the world, Add gold reaches the world and a speed is the engine's time scale.
        /// </summary>
        [UnityTest]
        public IEnumerator DebugWindow_OpensByKeyAndWrench_TakesThePointer()
        {
            yield return StartPaused();
            var container = _game.Container;
            var windows = container.Resolve<WindowStack>();
            var gifts = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GiveGoldRequest>());
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                Assert.That(windows.IsOpen(WindowId.Debug), Is.False, "closed at the start");
                yield return Press(Key.Backquote);
                Assert.That(windows.IsOpen(WindowId.Debug), Is.True, "the key");
                yield return Press(Key.Escape);
                Assert.That(windows.IsOpen(WindowId.Debug), Is.False, "Esc");

                yield return Click(mouse, CenterOf(container.Resolve<GroupPanelView>().ToolButton));
                Assert.That(windows.IsOpen(WindowId.Debug), Is.True, "the wrench");
                yield return null;
                var view = container.Resolve<Canvas>().GetComponentInChildren<DebugView>();
                var hit = HitAt(CenterOf(view.Character));
                Assert.That(hit != null && hit.transform.IsChildOf(view.transform), Is.True, "the window is over the world, its empty places too");
                yield return Click(mouse, CenterOf(view.AddGold));
                Assert.That(gifts.CalculateEntityCount(), Is.EqualTo(1));

                yield return Click(mouse, CenterOf(view.Speeds[1]));
                Assert.That(Time.timeScale, Is.EqualTo(2f), "x2");
            }
            finally
            {
                // The chosen speed lasts as long as the scope, which the next test shares.
                container.Resolve<GameSpeed>().Choose(1);
                windows.Close(WindowId.Debug);
                InputSystem.RemoveDevice(mouse);
                _game.World.EntityManager.DestroyEntity(gifts);
            }
        }

        /// <summary>
        /// Two overlapping windows with a button, in a scope of their own under the game's, so the game's player loop runs
        /// them as it runs its windows. The button of the one below isn't covered.
        /// </summary>
        private IEnumerator OpenTwoWindows()
        {
            var config = ScriptableObject.CreateInstance<UiConfig>();
            _created.Add(config);
            // The game's bar, which a window's first place keeps clear.
            config.BottomBarPrefab = _game.Container.Resolve<UiConfig>().BottomBarPrefab;
            config.WindowPrefabs = new[] { new WindowPrefab { Id = WindowId.Inventory, Prefab = CreateSolidPrefab() }, new WindowPrefab { Id = WindowId.Skills, Prefab = CreateSolidPrefab() } };
            var factories = new IWindowFactory[] { new PlainWindowFactory(WindowId.Inventory), new PlainWindowFactory(WindowId.Skills) };
            var canvas = _game.Container.Resolve<Canvas>();
            var scope = Object.FindAnyObjectByType<PitLifetimeScope>().CreateChild(builder =>
            {
                builder.Register(_ => new WindowStack(_game.World, config, canvas, new ViewDestroyer(), _game.Container.Resolve<ITrainingWindows>(), factories), Lifetime.Singleton);
                builder.RegisterEntryPoint<WindowFocus>();
                builder.RegisterEntryPoint<UiLoop>();
            });
            _created.Add(scope.gameObject);
            var windows = scope.Container.Resolve<WindowStack>();
            var hero = _game.Container.Resolve<Selection>().Selected;
            _below = OpenAt(windows, WindowId.Inventory, hero, new Vector2(-60f, 30f));
            _top = OpenAt(windows, WindowId.Skills, hero, new Vector2(0f, 10f));
            yield return null;
            yield return null;
            Assert.That(WindowAt(CenterOf(_below.Content)), Is.SameAs(_below), "precondition: the button of the one below can be pressed");
        }

        private void CloseGroups(WindowStack windows)
        {
            while (windows.IsOpen(WindowId.Groups))
            {
                windows.TryCloseFocused();
            }
        }

        private WindowView OpenAt(WindowStack windows, WindowId id, Entity character, Vector2 position)
        {
            var view = ((PlainWindow)windows.Open(id, character)).View;
            view.Rect.anchoredPosition = position;
            return view;
        }

        /// <summary>A point of both windows.</summary>
        private Vector2 Shared => ((Vector2)_below.Rect.position + (Vector2)_top.Rect.position) / 2f;

        /// <summary>A point of the top window only, without a control.</summary>
        private Vector2 OnTop => _top.Rect.TransformPoint(new Vector2(70f, -40f));

        private WindowView? WindowAt(Vector2 point)
        {
            var hit = HitAt(point);
            return hit != null ? hit.GetComponentInParent<WindowView>() : null;
        }

        /// <summary>What the pointer would press there.</summary>
        private GameObject? HitAt(Vector2 point)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        /// <summary>Presses a mouse button and lets it go; the frame after is drawn.</summary>
        private IEnumerator Press(Mouse mouse, Vector2 point, MouseButton button)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return null;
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
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard!.Device, new KeyboardState());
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

        /// <summary>A window that takes the pointer, with a button at its left as its content.</summary>
        private WindowView CreateSolidPrefab()
        {
            var view = CreateWindowPrefab();
            view.gameObject.AddComponent<Image>();
            view.Rect.sizeDelta = new Vector2(160f, 100f);
            view.Content.anchoredPosition = new Vector2(-60f, 0f);
            view.Content.sizeDelta = new Vector2(30f, 20f);
            view.Content.gameObject.AddComponent<Button>().targetGraphic = view.Content.gameObject.AddComponent<Image>();
            return view;
        }

        private RectTransform CreateChild(Transform parent)
        {
            var child = new GameObject("Part", typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        /// <summary>On a control: which window is in front when the control hears of a press.</summary>
        private sealed class PressProbe : MonoBehaviour, IPointerDownHandler
        {
            public Transform Window { get; set; } = null!;

            public Transform? Front { get; private set; }

            public void OnPointerDown(PointerEventData pointer)
            {
                Front = Window.parent.GetChild(Window.parent.childCount - 1);
            }
        }

        private sealed class CardSlot : ICardSlot
        {
            public CardSlot(RectTransform rect, ShownItem item)
            {
                Rect = rect;
                Item = item;
            }

            public RectTransform Rect { get; }

            public ShownItem Item { get; }

            public bool CanLock => false;

            public string ShiftTarget => "";

            public void ToggleLock()
            {
            }
        }

        /// <summary>A closed window's view is hidden in its pool, or gone with the stack.</summary>
        private bool IsClosed(WindowView view)
        {
            return view == null || !view.gameObject.activeSelf;
        }

        private sealed class PlainWindowFactory : IWindowFactory
        {
            public PlainWindowFactory(WindowId id)
            {
                Id = id;
            }

            public WindowId Id { get; }

            public void Prepare(WindowView view)
            {
            }

            public IWindow Create(WindowView view, Entity character, IWindowOpener windows)
            {
                return new PlainWindow(Id, character, view);
            }
        }

        private sealed class PlainWindow : IWindow
        {
            public PlainWindow(WindowId id, Entity character, WindowView view)
            {
                View = view;
                Id = id;
                Character = character;
            }

            public WindowId Id { get; }

            public WindowView View { get; }

            public WindowKind Kind => WindowKind.Character;

            public Entity Character { get; }

            public void Refresh(float now)
            {
            }

            public void Close()
            {
            }
        }
    }
}
