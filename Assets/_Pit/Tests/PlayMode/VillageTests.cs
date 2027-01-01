using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Discovery;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Forge;
using Pit.UI.Shop;
using Pit.UI.Stash;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The village's rendered frame (Plan 05 Task 17): the hub view zoomed out as far as a player can (MaxZoom) and panned
    /// over the village's square, a fixed cell so that times compare from one map to the next, with <see cref="HubCharacters"/> of the player's characters
    /// in the hub and the ten villagers walking, all of them asserted drawn, while Quick start's hero fights in the field
    /// with the AI on and every enemy aggressive (as in <see cref="BigFieldTests"/>). While it measures, a simulated mouse
    /// moves over a building every frame, so the building stays lit and its tooltip follows the pointer, and the UI canvases' rebuild and batching
    /// (Canvas.BuildBatch and the other canvas markers) are printed. It prints the screen's wall and decor tiles, the draw
    /// calls, SetPass calls and vertices next to <see cref="WallDenseFieldTests"/>' and the walkers' own sync. After the
    /// warm-up it measures frames until <see cref="RenderedFrames.TickFrames"/> of them hold a simulation tick and asserts
    /// on those (their average and p99). Two screen sizes, as the other rendered tests. Run it through
    /// tools/run-editmode-tests.ps1 -Platform PlayMode (it renders, and keeps the real save untouched). Like the other
    /// PlayMode tests it starts the game itself whatever ran before; it hires the characters the hub lacks, for the gold it
    /// adds for them and no more, and its tear-down gives back the windows, the characters, the quest, the stash, the zoom
    /// and the watch.
    /// </summary>
    [Category("Performance")]
    [TestFixture(640, 480)]
    [TestFixture(1920, 1080)]
    public sealed class VillageTests
    {
        private const string ClassKey = "warrior";
        private const int HubCharacters = 30;
        private const int WarmUpFrames = 120;
        // 60 frames a second, on average over the frames the simulation ticked in.
        private const double FrameCeilingMs = 1000.0 / 60.0;
        // A loose bound on the p99 of the village's tick frames, at both screen sizes: about 1.5 times the worst measured p99
        // (9.19 ms at 640x480, the full PlayMode runs of 2026-12-19; measurements.md), rounded up; Yura's OK 2026-12-19.
        private const double VillageTickFrameP99CeilingMs = 14.0;
        // The character windows' bound on the p99 of tick frames (GroupPanelFieldTests' WindowsTickFrameP99CeilingMs,
        // measurements.md): from runs at MaxZoom, so looser at the DefaultZoom the window sets have now.
        private const double WindowsTickFrameP99CeilingMs = 38.0;
        // The tavern, shop, quests and settings windows over the village: about 1.5 times the worst measured p99 (8.48 ms on Buy
        // at 1920x1080, the full PlayMode runs of 2026-12-19; measurements.md), rounded up; Yura's OK 2026-12-19. Those runs drew
        // at MaxZoom, so it is looser at the DefaultZoom the window sets have now.
        private const double VillageWindowsTickFrameP99CeilingMs = 13.0;
        private const int StashItems = 1000;
        private const string BringQuest = "tail_collector";
        private const float HireSeconds = 30f;
        private const float SettledMove = 0.02f;
        private const float SettleWindow = 0.25f;
        private const float SettleSeconds = 10f;
        // How far (pixels) the simulated pointer sways about the building's middle, so the tooltip moves every frame.
        private const float SwayPixels = 6f;
        // Windows that only stand open draw up to 400 frames a second, past the default capacity: about twice the worst count measured (12140).
        private const int OpenWindowsCapacity = 24000;

        private readonly GameScenes _game = new GameScenes();
        // The middle of the village's walk spots before its meadow and wheat got some (living world M2).
        private readonly int2 _square = new int2(31, 28);
        private readonly int _width;
        private readonly int _height;
        private float _timeScale;
        private Camera? _camera;
        // The zoom a test found, put back in the tear-down; null when it set none.
        private float? _zoomBefore;
        // The wind a test found, as the zoom.
        private WindChoice? _windBefore;
        // Gives the enemies back the temperaments a test took; null when it took none.
        private Action? _calmEnemies;
        private Entity _heroGroup;
        // The enemy that keeps the hero fighting; Null in a set that staged none.
        private Entity _opponent;
        private int _fieldIndex;
        private Mouse? _mouse;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        // What FillStash wrote over (null: nothing) and the item instances it made for it.
        private InventorySlot[]? _previousStash;
        private readonly List<Entity> _instances = new List<Entity>();
        // Puts back what the player had met and found; null when a test wrote nothing over it.
        private Action? _restoreDiscoveries;
        private BusyDiscoveries? _busy;
        private bool _hasTakenQuest;
        // The characters there were before this set hired; null: it hired none.
        private Entity[]? _charactersBefore;

        public VillageTests(int width, int height)
        {
            _width = width;
            _height = height;
        }

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        /// <summary>
        /// Play mode lasts the whole run, so the next fixture gets back what a set changed, also after one that failed: the
        /// requests through the command senders, then a tick that handles them.
        /// </summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = _timeScale;
            _calmEnemies?.Invoke();
            _calmEnemies = null;
            if (_game.World.EntityManager.Exists(_opponent))
            {
                _game.World.EntityManager.DestroyEntity(_opponent);
            }

            _opponent = Entity.Null;
            if (_windBefore is { } windBefore)
            {
                _game.SetWind(windBefore);
                _windBefore = null;
            }

            if (_zoomBefore is { } zoomBefore)
            {
                _game.SetZoom(zoomBefore);
                _zoomBefore = null;
            }

            if (_mouse != null)
            {
                InputSystem.RemoveDevice(_mouse);
                InputSystem.settings.backgroundBehavior = _background;
                InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
                _mouse = null;
            }

            if (_camera != null)
            {
                _camera.ResetAspect();
            }

            _camera = null;
            GiveStashBack();
            StopDiscovering();
            _restoreDiscoveries?.Invoke();
            _restoreDiscoveries = null;
            if (_hasTakenQuest)
            {
                _game.Container.Resolve<IQuestCommandSender>().Abandon(new ContentId(BringQuest));
                _hasTakenQuest = false;
            }

            // Set by every set that got the game going.
            if (_heroGroup != Entity.Null)
            {
                // A set that failed left its windows open.
                var windows = _game.Container.Resolve<WindowStack>();
                foreach (var id in new[] { WindowId.Stash, WindowId.Shop, WindowId.Forge, WindowId.Tavern, WindowId.Quests, WindowId.Settings, WindowId.Wiki })
                {
                    windows.Close(id);
                }

                _game.Container.Resolve<ISimCommandSender>().ObserveGroup(_heroGroup);
                _heroGroup = Entity.Null;
                yield return _game.NextTick();
            }

            // After the tick, so a hire still asked for is gone too. They are in the pool, in no group, and wear only
            // starting gear, which has no instances: nothing else names them.
            if (_charactersBefore != null)
            {
                System.Array.ForEach(Characters().Except(_charactersBefore).ToArray(), _game.World.EntityManager.DestroyEntity);
                _charactersBefore = null;
            }
        }

        [UnityTest]
        public IEnumerator Village_40Walkers_FieldFighting_FrameUnderCeiling()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            yield return _game.StartFresh();
            _calmEnemies = _game.MakeEnemiesAggressive();
            _windBefore = _game.SetWind(WindChoice.Light);
            Time.timeScale = 1f;
            int fieldIndex = watched.Index;
            _heroGroup = watched.Group;
            var commands = container.Resolve<ISimCommandSender>();
            var roster = container.Resolve<RosterReader>();
            yield return HireUpTo(commands, container.Resolve<IDevCommandSender>(), roster);

            // The hub view, while the hero fights on in the field.
            commands.ObserveGroup(Entity.Null);
            float deadline = Time.realtimeSinceStartup + HireSeconds;
            while (!watched.IsHub && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(watched.IsHub, Is.True, "the hub view is watched");
            yield return _game.FadeEnd();
            var rig = container.Resolve<CameraRig>();
            var config = container.Resolve<PresentationConfig>();
            var scene = container.Resolve<PresentationScene>();
            var projection = container.Resolve<IsoProjection>();
            var walkers = container.Resolve<HubWalkers>();
            var map = container.Resolve<MapView>().Instance!;
            Assert.That(map, Is.Not.Null, "the village is drawn");
            _camera = scene.Camera;
            _camera.aspect = (float)_width / _height;
            using var frames = new RenderedFrames(_game, scene.Camera, _width, _height);
            SetZoom(config.MaxZoom);
            yield return SettleCamera(frames);
            PanTo(rig, scene, config, projection, _square);
            yield return SettleCamera(frames);
            // Or the measured frames build strips ahead.
            yield return _game.SettleMeadows();
            var screen = OnScreenCells(scene, projection, watched.Size);
            int walls = screen.Count(cell => map.Walls.HasTile(new Vector3Int(cell.x, cell.y, 0)));
            int decor = screen.Count(cell => map.Decor.HasTile(new Vector3Int(cell.x, cell.y, 0)));
            int tufts = _game.Tufts().CountOn(screen);
            var building = BuildingOnScreen(map, scene);
            yield return UseMouse();
            var hovered = container.Resolve<HoveredBuilding>();
            var pointer = container.Resolve<HubPointer>();
            Assert.That(pointer.Pick(building.Point).Kind, Is.EqualTo(PointerHitKind.Building), "precondition: the building is under the point");
            int hoveredFrames = 0;
            int measured = 0;
            int positionWrites = walkers.PositionWrites;
            frames.CountFights(fieldIndex);
            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                // The pointer sways over the building: the tooltip follows it every frame.
                var sway = new Vector2(Mathf.Sin(frame * 0.4f), Mathf.Cos(frame * 0.3f)) * SwayPixels;
                InputSystem.QueueStateEvent(_mouse!, new MouseState { position = building.Point + sway });
                yield return frames.Next(frame >= WarmUpFrames);
                if (frame >= WarmUpFrames)
                {
                    measured++;
                    hoveredFrames += hovered.Kind == building.Kind ? 1 : 0;
                }
            }

            Assert.That(watched.IsHub, Is.True, "the hub view stayed watched");
            frames.AssertFought();
            int characters = walkers.Walkers.Count(walker => !walker.IsVillager);
            int villagers = walkers.Walkers.Count(walker => walker.IsVillager);
            int drawn = walkers.Walkers.Count(IsDrawn);
            int onScreen = walkers.Walkers.Count(walker => IsOnScreen(scene, projection, walker.Position));
            var tickMs = frames.TickFrameMs();
            double tickAverage = tickMs.Average();
            double tickP99 = frames.P99Ms(tickMs);
            TestContext.WriteLine($"[Perf] village rendered at {frames.Width}x{frames.Height} pixels, zoomed out to {rig.CurrentZoom} (MaxZoom) over the square {_square}: {screen.Count} cells on screen with {walls} wall and {decor} decor tiles and {tufts} painted tufts; {characters} characters and {villagers} villagers walking ({drawn} drawn, {onScreen} on screen at the end, {walkers.PositionWrites - positionWrites} position writes since the warm-up began, {walkers.Restyles} restyles), the hero fighting in the field; the pointer swaying over {building.Kind} (hovered in {hoveredFrames} of {measured} frames after the warm-up, the mouse at {_mouse!.position.ReadValue()}, the pointer action at {Pointer.current?.position.ReadValue()}, over the UI {container.Resolve<EventSystemPointer>().IsPointerOverUi()}: {UiUnder(building.Point)}); {frames.FrameMs.Count} frames: {frames.TickSplit()}; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note}; {frames.Counters()}; {frames.CanvasTimes()}; {frames.MarkerTimes("Canvas.BuildBatch", name => name == "Canvas.BuildBatch")}; {frames.MarkerTimes("canvas markers", name => name.Contains("Canvas"))}; {frames.MarkerTimes("Pit.HubWalkers.Sync", name => name == "Pit.HubWalkers.Sync")}; {frames.MarkerTimes("Pit.BuildingHover", name => name.StartsWith("Pit.BuildingHover"))}; {frames.MarkerTimes("GC", name => name.StartsWith("GC."))}; {frames.WorstFrameSplit()}");
            SaveScreenshot(scene.Camera);
            Assert.That(characters, Is.EqualTo(HubCharacters), "a walker for every character in the hub");
            Assert.That(villagers, Is.EqualTo(10), "and for the ten villagers");
            Assert.That(drawn, Is.EqualTo(HubCharacters + 10), "all 40 drawn");
            Assert.That(hoveredFrames, Is.GreaterThan(measured / 2), "the swaying pointer kept the building hovered (a walker passing in front takes it for a while)");
            Assert.That(tickAverage, Is.LessThan(FrameCeilingMs), "the average of the tick frames");
            Assert.That(tickP99, Is.LessThan(VillageTickFrameP99CeilingMs), "the p99 of the tick frames");
        }

        /// <summary>
        /// The stash window with <see cref="StashItems"/> items open in the hub view, its grid scrolled a row every frame, while
        /// the hero fights in the field (Plan 05 Task 18). The opening frame is printed on its own (the stash read and sorted
        /// once, the Pit.StashOrder.Sort marker); the steady frames after it are held to the frame ceiling and the windows'
        /// p99 ceiling.
        /// </summary>
        [UnityTest]
        public IEnumerator Village_Stash1000Items_Scrolled_FrameUnderCeiling()
        {
            yield return WatchHubWithHeroInField();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            FillStash();
            var scene = container.Resolve<PresentationScene>();
            _camera = scene.Camera;
            _camera.aspect = (float)_width / _height;
            var windows = container.Resolve<WindowStack>();
            double openingMs;
            double openingSortMs;
            StashView view;
            using (var opening = new RenderedFrames(_game, scene.Camera, _width, _height, 8))
            {
                for (int frame = 0; frame < 5; frame++)
                {
                    yield return opening.Next(false);
                }

                windows.Open(WindowId.Stash);
                yield return opening.Next(true);
                openingMs = opening.FrameMs[0];
                openingSortMs = opening.MarkerMsAt(0, "Pit.StashOrder.Sort");
                view = windows.Layer.GetComponentInChildren<StashView>();
            }

            Assert.That(view, Is.Not.Null, $"the stash window is shown (open: {windows.IsOpen(WindowId.Stash)}, the hub watched: {watched.IsHub})");
            Assert.That(view.Count.text, Is.EqualTo($"{StashItems}/{StashItems}"), "the stash window shows the stash");
            Assert.That(openingSortMs, Is.GreaterThan(0.0), "the opening frame sorted the stash (each fixture's stash differs)");
            using var frames = new RenderedFrames(_game, scene.Camera, _width, _height);
            int rows = (StashItems + 8) / 9;
            frames.CountFights(_fieldIndex, _heroGroup);
            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                var content = view.Scroll.content;
                content.anchoredPosition = new Vector2(0f, frame % (rows - 9) * view.Pitch);
                yield return frames.Next(frame >= WarmUpFrames);
            }

            Assert.That(windows.IsOpen(WindowId.Stash), Is.True, "the stash window stayed open");
            frames.AssertFought();
            var tickMs = frames.TickFrameMs();
            double tickAverage = tickMs.Average();
            double tickP99 = frames.P99Ms(tickMs);
            TestContext.WriteLine($"[Perf] stash window with {StashItems} items opened in the hub view at {frames.Width}x{frames.Height} pixels: the opening frame {openingMs:F2} ms, of it Pit.StashOrder.Sort {openingSortMs:F2} ms; then scrolled a row every frame, {frames.FrameMs.Count} frames: {frames.TickSplit()}; {frames.CanvasTimes()}; {frames.MarkerTimes("Canvas.BuildBatch", name => name == "Canvas.BuildBatch")}; {frames.MarkerTimes("Pit.StashOrder.Sort", name => name == "Pit.StashOrder.Sort")}; {frames.MarkerTimes("GC", name => name.StartsWith("GC."))}; {frames.WorstFrameSplit()}");
            Assert.That(tickAverage, Is.LessThan(FrameCeilingMs), "the average of the tick frames");
            Assert.That(tickP99, Is.LessThan(WindowsTickFrameP99CeilingMs), "the p99 of the tick frames");
            windows.Close(windows.Open(WindowId.Stash));
        }

        /// <summary>
        /// The shop window's Sell tab with <see cref="StashItems"/> stash items, a few lines listed, its left grid scrolled a
        /// row every frame, while the hero fights in the field (Plan 05 Tasks 19 and 19c): the grid's slots are pooled through
        /// SlotGrid and its content is a nested canvas, as the stash grid's. Since Task 19e the Materials filter is clicked
        /// after the lines are listed (its frame printed on its own: one order of the stash) and the filtered grid is the one
        /// scrolled. The steady frames are held to the frame ceiling and the windows' p99 ceiling.
        /// </summary>
        [UnityTest]
        public IEnumerator Village_ShopSell1000Items_Scrolled_FrameUnderCeiling()
        {
            yield return WatchHubWithHeroInField();
            var container = _game.Container;
            // Another first kind than the stash window's set: that set's opening sorts anew. Enhanced swords among them, so
            // the slots' tooltips and levels follow the scroll.
            FillStash(1, hasEnhanced: true);
            var scene = container.Resolve<PresentationScene>();
            _camera = scene.Camera;
            _camera.aspect = (float)_width / _height;
            var windows = container.Resolve<WindowStack>();
            ShopView view;
            double openingMs;
            double openingSortMs;
            using (var opening = new RenderedFrames(_game, scene.Camera, _width, _height, 8))
            {
                for (int frame = 0; frame < 5; frame++)
                {
                    yield return opening.Next(false);
                }

                windows.Open(WindowId.Shop);
                yield return opening.Next(false);
                view = windows.Layer.GetComponentInChildren<ShopView>();
                // The Sell tab's first frame reads the stash and sorts it anew (each opening resets the shared order).
                view.Tabs[(int)ShopTab.Sell].onClick.Invoke();
                yield return opening.Next(true);
                openingMs = opening.FrameMs[0];
                openingSortMs = opening.MarkerMsAt(0, "Pit.StashOrder.Sort");
            }

            Assert.That(view.Tab, Is.EqualTo(ShopTab.Sell));
            Assert.That(openingSortMs, Is.GreaterThan(0.0), "the Sell tab's opening sorted the stash");
            Assert.That(view.Goods.Views.Count(slot => slot.gameObject.activeSelf), Is.EqualTo(view.Goods.ViewCount), "the Sell tab shows the stash");
            var rightClick = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
            for (int line = 0; line < 3; line++)
            {
                view.Goods.ViewAt(line).Slot.OnPointerClick(rightClick);
            }

            // The Materials filter: one order of the stash in the click's frame.
            var categories = container.Resolve<ItemCategories>();
            int materials = categories.Row.ToList().IndexOf(ItemCategory.Materials);
            double filterMs;
            double filterSortMs;
            string filterSplit;
            using (var filtering = new RenderedFrames(_game, scene.Camera, _width, _height, 8))
            {
                yield return filtering.Next(false);
                view.Filters[materials].onClick.Invoke();
                yield return filtering.Next(true);
                filterMs = filtering.FrameMs[0];
                filterSortMs = filtering.MarkerMsAt(0, "Pit.StashOrder.Sort");
                filterSplit = filtering.FrameSplit("the filter's frame", 0);
            }

            Assert.That(filterSortMs, Is.GreaterThan(0.0), "the filter's click ordered the stash");
            Assert.That(view.Filters[materials].IsChosen, Is.True);
            // M4e: the list filled to its capacity, a unit of each shown stack a pass, the left grid a screen down between
            // passes; the materials' stacks of more than one unit stay on the grid, so no order of the stash runs.
            var ui = container.Resolve<UiConfig>();
            int capacity = ui.ShopListCapacity;
            string full = $"{capacity}/{capacity}";
            for (int pass = 0; pass < 50 && view.ListCount.text != full; pass++)
            {
                foreach (var slot in view.Goods.Views.Where(slot => slot.gameObject.activeSelf && !slot.Item.IsNone))
                {
                    slot.Slot.OnPointerClick(rightClick);
                }

                yield return null;
                view.Scroll.content.anchoredPosition = new Vector2(0f, (pass + 1) * ui.ShopGridRows * view.Pitch);
                yield return null;
            }

            Assert.That(view.ListCount.text, Is.EqualTo(full), "the list filled to its capacity");
            using var frames = new RenderedFrames(_game, scene.Camera, _width, _height);
            int rows = Mathf.RoundToInt(view.Scroll.content.sizeDelta.y / view.Pitch) - ui.ShopGridRows;
            int listRows = Mathf.RoundToInt(view.ListContent.sizeDelta.y / view.Pitch) - ui.ShopListRows;
            Assert.That(rows, Is.GreaterThan(0), "the filtered grid scrolls");
            Assert.That(listRows, Is.GreaterThan(0), "the list scrolls");
            frames.CountFights(_fieldIndex, _heroGroup);
            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                var content = view.Scroll.content;
                content.anchoredPosition = new Vector2(0f, frame % rows * view.Pitch);
                // The list a row a frame, down to its end and back.
                int listRow = frame % (2 * listRows);
                view.ListContent.anchoredPosition = new Vector2(0f, (listRow <= listRows ? listRow : 2 * listRows - listRow) * view.Pitch);
                yield return frames.Next(frame >= WarmUpFrames);
            }

            Assert.That(windows.IsOpen(WindowId.Shop), Is.True, "the shop window stayed open");
            Assert.That(view.ListCount.text, Is.EqualTo(full), "the lines stayed listed");
            var listed = view.List.Views.Where(slot => slot.gameObject.activeSelf).ToList();
            Assert.That(listed, Has.Count.EqualTo(view.List.ViewCount));
            Assert.That(listed.Select(slot => slot.Item.IsNone), Has.All.False, "every shown list slot a listed line");
            var shown = view.Goods.Views.Where(slot => slot.gameObject.activeSelf).ToList();
            Assert.That(shown, Is.Not.Empty);
            Assert.That(shown.Select(slot => categories.Of(slot.Item.Id)), Has.All.EqualTo(ItemCategory.Materials), "every shown slot a material");
            frames.AssertFought();
            var tickMs = frames.TickFrameMs();
            double tickAverage = tickMs.Average();
            double tickP99 = frames.P99Ms(tickMs);
            TestContext.WriteLine($"[Perf] shop window's Sell tab with {StashItems} stash items (every 8th sword enhanced) in the hub view at {frames.Width}x{frames.Height} pixels: the Sell tab's opening frame {openingMs:F2} ms, of it Pit.StashOrder.Sort {openingSortMs:F2} ms; then 3 lines listed; the Materials filter's frame {filterMs:F2} ms, of it Pit.StashOrder.Sort {filterSortMs:F2} ms ({filterSplit}); then the list filled to {capacity} lines; then the filtered left grid and the list each scrolled a row every frame, {frames.FrameMs.Count} frames: {frames.TickSplit()}; {frames.CanvasTimes()}; {frames.MarkerTimes("Canvas.BuildBatch", name => name == "Canvas.BuildBatch")}; {frames.MarkerTimes("Pit.StashOrder.Sort", name => name == "Pit.StashOrder.Sort")}; {frames.MarkerTimes("GC", name => name.StartsWith("GC."))}; {frames.WorstFrameSplit()}");
            Assert.That(Enumerable.Range(0, frames.FrameMs.Count).Max(frame => frames.MarkerMsAt(frame, "Pit.StashOrder.Sort")), Is.EqualTo(0.0), "no order of the stash while the filtered grid only scrolls");
            Assert.That(tickAverage, Is.LessThan(FrameCeilingMs), "the average of the tick frames");
            Assert.That(tickP99, Is.LessThan(WindowsTickFrameP99CeilingMs), "the p99 of the tick frames");
            windows.Close(windows.Open(WindowId.Shop));
        }

        /// <summary>
        /// The forge window's Dismantle tab with <see cref="StashItems"/> stash items (Plan 05 Task 22c), while a Bring quest is
        /// taken (tail_collector: QuestProgressSystem counts the stash on the ticks something it reads changed) and the hero
        /// fights in the field: the grid shows the stash's dismantlable items through the shared order with the page as its
        /// filter, the list filled to its capacity; then both grids are scrolled a row every frame. Its opening frame is
        /// printed on its own; the steady frames are held to the frame ceiling and the windows' p99 ceiling.
        /// </summary>
        [UnityTest]
        public IEnumerator Village_ForgeDismantle1000Items_QuestTaken_Scrolled_FrameUnderCeiling()
        {
            yield return WatchHubWithHeroInField();
            TakeBringQuest();
            var container = _game.Container;
            Assert.That(IsQuestActive(BringQuest), Is.True, "the Bring quest is taken");
            // Another first kind than the other sets: the opening orders anew.
            FillStash(2, hasEnhanced: true);
            var scene = container.Resolve<PresentationScene>();
            _camera = scene.Camera;
            _camera.aspect = (float)_width / _height;
            var windows = container.Resolve<WindowStack>();
            ForgeView view;
            double openingMs;
            double openingSortMs;
            using (var opening = new RenderedFrames(_game, scene.Camera, _width, _height, 8))
            {
                for (int frame = 0; frame < 5; frame++)
                {
                    yield return opening.Next(false);
                }

                windows.Open(WindowId.Forge);
                yield return opening.Next(false);
                view = windows.Layer.GetComponentInChildren<ForgeView>();
                // The Dismantle tab's first frame reads the stash and orders it anew (each opening resets the shared order).
                view.Tabs[(int)ForgeTab.Dismantle].onClick.Invoke();
                yield return opening.Next(true);
                openingMs = opening.FrameMs[0];
                openingSortMs = opening.MarkerMsAt(0, "Pit.StashOrder.Sort");
            }

            Assert.That(view.Tab, Is.EqualTo(ForgeTab.Dismantle));
            Assert.That(openingSortMs, Is.GreaterThan(0.0), "the Dismantle tab's opening ordered the stash");
            Assert.That(view.DismantleGrid.Views.Count(slot => slot.gameObject.activeSelf), Is.EqualTo(view.DismantleGrid.ViewCount), "the grid shows the stash");
            // The list filled to its capacity, a shown slot a click, the grid a screen down between passes.
            var ui = container.Resolve<UiConfig>();
            int capacity = ui.DismantleListCapacity;
            string full = $"{capacity}/{capacity}";
            var rightClick = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
            for (int pass = 0; pass < 50 && view.DismantleCount.text != full; pass++)
            {
                foreach (var slot in view.DismantleGrid.Views.Where(slot => slot.gameObject.activeSelf && !slot.Item.IsNone))
                {
                    slot.Slot.OnPointerClick(rightClick);
                }

                yield return null;
            }

            Assert.That(view.DismantleCount.text, Is.EqualTo(full), "the list filled to its capacity");
            using var frames = new RenderedFrames(_game, scene.Camera, _width, _height);
            int rows = Mathf.RoundToInt(view.DismantleScroll.content.sizeDelta.y / view.SlotPitch) - ui.DismantleGridRows;
            int listRows = Mathf.RoundToInt(view.DismantleListScroll.content.sizeDelta.y / view.SlotPitch) - ui.DismantleListRows;
            Assert.That(rows, Is.GreaterThan(0), "the grid scrolls");
            Assert.That(listRows, Is.GreaterThan(0), "the list scrolls");
            frames.CountFights(_fieldIndex, _heroGroup);
            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                view.DismantleScroll.content.anchoredPosition = new Vector2(0f, frame % rows * view.SlotPitch);
                // The list a row a frame, down to its end and back.
                int listRow = frame % (2 * listRows);
                view.DismantleListScroll.content.anchoredPosition = new Vector2(0f, (listRow <= listRows ? listRow : 2 * listRows - listRow) * view.SlotPitch);
                yield return frames.Next(frame >= WarmUpFrames);
            }

            Assert.That(windows.IsOpen(WindowId.Forge), Is.True, "the forge window stayed open");
            Assert.That(view.DismantleCount.text, Is.EqualTo(full), "the lines stayed listed");
            Assert.That(IsQuestActive(BringQuest), Is.True, "the Bring quest stayed taken");
            frames.AssertFought();
            var tickMs = frames.TickFrameMs();
            double tickAverage = tickMs.Average();
            double tickP99 = frames.P99Ms(tickMs);
            TestContext.WriteLine($"[Perf] forge window's Dismantle tab with {StashItems} stash items (every 8th sword enhanced) and the Bring quest tail_collector taken, in the hub view at {frames.Width}x{frames.Height} pixels: the Dismantle tab's opening frame {openingMs:F2} ms, of it Pit.StashOrder.Sort {openingSortMs:F2} ms; then the list filled to {capacity} lines; then the grid and the list each scrolled a row every frame, {frames.FrameMs.Count} frames: {frames.TickSplit()}; {frames.CanvasTimes()}; {frames.MarkerTimes("Canvas.BuildBatch", name => name == "Canvas.BuildBatch")}; {frames.MarkerTimes("Pit.StashOrder.Sort", name => name == "Pit.StashOrder.Sort")}; {frames.MarkerTimes("GC", name => name.StartsWith("GC."))}; {frames.WorstFrameSplit()}");
            Assert.That(Enumerable.Range(0, frames.FrameMs.Count).Max(frame => frames.MarkerMsAt(frame, "Pit.StashOrder.Sort")), Is.EqualTo(0.0), "no order of the stash while the grids only scroll");
            Assert.That(tickAverage, Is.LessThan(FrameCeilingMs), "the average of the tick frames");
            Assert.That(tickP99, Is.LessThan(WindowsTickFrameP99CeilingMs), "the p99 of the tick frames");
            windows.Close(windows.Open(WindowId.Forge));
        }

        /// <summary>
        /// The village's other windows in the hub view while the hero fights in the field (Review fixes Task 2): the quests
        /// window, on the Bring quest, and the settings one (free ones) stay open beside the tavern, then beside the shop on its Buy tab,
        /// then on Buyback with its list full (a global window closes the other). Each of the three is measured on its own after a
        /// warm-up, its opening frame printed, and held to the frame ceiling and the windows' p99 ceiling.
        /// </summary>
        [UnityTest]
        public IEnumerator Village_TavernShopQuestsSettings_Open_FrameUnderCeiling()
        {
            yield return WatchHubWithHeroInField();
            var container = _game.Container;
            _camera = container.Resolve<PresentationScene>().Camera;
            _camera.aspect = (float)_width / _height;
            var windows = container.Resolve<WindowStack>();
            TakeBringQuest();
            // The frame that ran the tick reads the quest log at its end, and the window opens on what was read.
            yield return _game.NextTick();
            yield return null;
            var sales = FillBuyback();
            var tickSets = new List<(string Label, double Average, double P99)>();
            try
            {
                windows.Open(WindowId.Quests);
                windows.Open(WindowId.Settings);
                yield return MeasureWindows("the tavern, with the quests and settings windows", tickSets, () => windows.Open(WindowId.Tavern));
                Assert.That(windows.IsOpen(WindowId.Tavern), Is.True, "the tavern window stayed open");
                yield return MeasureWindows("the shop on Buy, with the quests and settings windows", tickSets, () => windows.Open(WindowId.Shop));
                var shop = windows.Layer.GetComponentInChildren<ShopView>();
                Assert.That(shop.Tab, Is.EqualTo(ShopTab.Buy));
                yield return MeasureWindows("the shop on Buyback, with the quests and settings windows", tickSets, () => shop.Tabs[(int)ShopTab.Buyback].onClick.Invoke());
                Assert.That(shop.Tab, Is.EqualTo(ShopTab.Buyback));
                Assert.That(shop.Goods.Views.Count(slot => slot.gameObject.activeSelf && !slot.Item.IsNone), Is.EqualTo(BuybackCapacity()), "every recent sale is shown");
                Assert.That(windows.Layer.GetComponentInChildren<Pit.UI.Quests.QuestsView>().Chosen, Is.EqualTo(new ContentId(BringQuest)), "the quests window shows the quest");
                Assert.That(windows.IsOpen(WindowId.Shop) && windows.IsOpen(WindowId.Quests) && windows.IsOpen(WindowId.Settings), Is.True, "the windows stayed open");
                Assert.That(_game.HasLivingMember(_heroGroup), Is.True, "the hero kept fighting in the field");
            }
            finally
            {
                windows.Close(WindowId.Tavern);
                windows.Close(WindowId.Shop);
                windows.Close(WindowId.Quests);
                windows.Close(WindowId.Settings);
                SetBuyback(sales);
            }

            foreach (var set in tickSets)
            {
                Assert.That(set.Average, Is.LessThan(FrameCeilingMs), $"the average of the tick frames with {set.Label}");
                Assert.That(set.P99, Is.LessThan(VillageWindowsTickFrameP99CeilingMs), $"the p99 of the tick frames with {set.Label}");
            }
        }

        /// <summary>
        /// The wiki's window in the hub view while the hero fights in the field, every enemy met and every other drop found. Printed:
        /// the frame the window opens in, then that of the first click on the enemy with the most rare slots. Held to the frame
        /// ceiling and the windows' p99 ceiling: the window open on that page, then the same with <see cref="BusyDiscoveries"/>, whose
        /// frames that draw the page again for a new drop are printed apart.
        /// </summary>
        [UnityTest]
        public IEnumerator Village_Wiki_Open_FrameUnderCeiling()
        {
            yield return WatchHubWithHeroInField();
            var container = _game.Container;
            _camera = container.Resolve<PresentationScene>().Camera;
            _camera.aspect = (float)_width / _height;
            var facts = container.Resolve<WikiFacts>();
            facts.Read();
            var shown = facts.Enemies.OrderByDescending(enemy => facts.RareListsOf(enemy).Sum(list => list.Items.Count)).First();
            var closed = FillDiscoveries(facts, shown);
            yield return _game.NextTick();
            yield return null;
            var windows = container.Resolve<WindowStack>();
            using (var opening = new RenderedFrames(_game, _camera, _width, _height, 8))
            {
                // The recorders have nothing in their first frame.
                yield return opening.Next(false);
                windows.Open(WindowId.Wiki);
                yield return opening.Next(true);
                TestContext.WriteLine($"[Perf] the wiki's window opened in the hub view at {opening.Width}x{opening.Height} pixels: {opening.FrameMs[0]:F2} ms; {opening.FrameSplit("its frame", 0)}");
            }

            var view = windows.Layer.GetComponentInChildren<WikiView>();
            var row = view.Enemies.Rows.Single(candidate => candidate.gameObject.activeSelf && candidate.Entry == shown);
            string name = container.Resolve<ContentAssetIndex>().EnemyName(shown);
            var tickSets = new List<(string Label, double Average, double P99)>();
            yield return MeasureWindows($"the wiki on {name}", tickSets, () => row.Button.onClick.Invoke());
            Assert.That((view.EnemyPage.isActiveAndEnabled, view.EnemyPage.Name.text), Is.EqualTo((true, name)), "its page is shown");

            string killed = view.EnemyPage.Killed.text;
            yield return MeasureWindows($"the wiki on {name} with a kill every tick and a drop every {BusyDiscoveries.DropTicks}", tickSets, () => Discover(shown, closed), () => _busy!.Found);
            Assert.That(_busy!.Drops, Is.Not.Empty, "there was a drop to find to the end");
            Assert.That(view.EnemyPage.Killed.text, Is.Not.EqualTo(killed), "the page counted the kills");
            Assert.That(windows.IsOpen(WindowId.Wiki), Is.True, "the window stayed open");
            Assert.That(_game.HasLivingMember(_heroGroup), Is.True, "the hero kept fighting in the field");
            foreach (var set in tickSets)
            {
                Assert.That(set.Average, Is.LessThan(FrameCeilingMs), $"the average of the tick frames with {set.Label}");
                Assert.That(set.P99, Is.LessThan(VillageWindowsTickFrameP99CeilingMs), $"the p99 of the tick frames with {set.Label}");
            }
        }

        /// <summary>The start of a window's set: the game loaded, Quick start's hero fighting in the field (its group and location kept) an enemy no blow kills, the hub view watched.</summary>
        private IEnumerator WatchHubWithHeroInField()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            yield return _game.StartFresh();
            _calmEnemies = _game.MakeEnemiesAggressive();
            _windBefore = _game.SetWind(WindChoice.Light);
            Time.timeScale = 1f;
            _fieldIndex = watched.Index;
            _heroGroup = watched.Group;
            // The set before may have left the hero, who lived through it, near death.
            _game.RestoreHealth(_heroGroup);
            _opponent = SpawnOpponent();
            SetZoom(container.Resolve<PresentationConfig>().DefaultZoom);
            container.Resolve<ISimCommandSender>().ObserveGroup(Entity.Null);
            float deadline = Time.realtimeSinceStartup + HireSeconds;
            while (!watched.IsHub && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(watched.IsHub, Is.True, "the hub view is watched");
            yield return _game.FadeEnd();
        }

        /// <summary>One more enemy, of a kind that lives in the field, a step from the hero: left to itself the hero walks a good part of a set from one enemy to the next.</summary>
        private Entity SpawnOpponent()
        {
            var entityManager = _game.World.EntityManager;
            var hero = entityManager.GetBuffer<GroupMemberEntry>(_heroGroup, true)[0].Character;
            var place = entityManager.GetComponentData<LocalTransform>(hero).Position.xy;
            var neighbour = _game.Living(_fieldIndex).First(entityManager.HasComponent<EnemyUnit>);
            using var content = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            int kind = content.GetSingleton<ContentDatabase>().Blob.Value.FindEnemy(entityManager.GetComponentData<EnemyUnit>(neighbour).DefinitionId);
            var grid = _game.NavGrid(_game.FindLocation(_fieldIndex));
            var step = new[] { new float2(1f, 0f), new float2(-1f, 0f), new float2(0f, 1f), new float2(0f, -1f) }.First(side => grid.IsWalkable(grid.ToCell(place + side)));
            return _game.SpawnSturdyEnemy(kind, _fieldIndex, place + step);
        }

        /// <summary>The frame <paramref name="open"/> draws in, printed on its own, then the steady tick frames after a warm-up, added to <paramref name="tickSets"/>.</summary>
        /// <param name="countRedraws">Counts what makes the window draw all of itself again: the frames in which it grew are printed apart.</param>
        private IEnumerator MeasureWindows(string label, List<(string Label, double Average, double P99)> tickSets, System.Action open, Func<int>? countRedraws = null)
        {
            // Before the first measured frame: the hero is to live through the set, whatever the fixtures before it cost him.
            _game.RestoreHealth(_heroGroup);
            double openingMs;
            using (var opening = new RenderedFrames(_game, _camera!, _width, _height, 8))
            {
                // The recorders have nothing in their first frame.
                yield return opening.Next(false);
                open();
                yield return opening.Next(true);
                openingMs = opening.FrameMs[0];
            }

            using var frames = new RenderedFrames(_game, _camera!, _width, _height, OpenWindowsCapacity);
            frames.CountFights(_fieldIndex, _heroGroup);
            var redrawMs = new List<double>();
            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                int redraws = countRedraws?.Invoke() ?? 0;
                int measured = frames.FrameMs.Count;
                yield return frames.Next(frame >= WarmUpFrames);
                if (countRedraws != null && countRedraws() > redraws && frames.FrameMs.Count > measured)
                {
                    redrawMs.Add(frames.FrameMs[^1]);
                }
            }

            frames.AssertFought();
            string redrawn = string.Empty;
            if (countRedraws != null)
            {
                Assert.That(redrawMs, Is.Not.Empty, $"a measured frame drew the window again with {label}");
                redrawn = $"; the {redrawMs.Count} frames that drew it again: average {redrawMs.Average():F2} ms, worst {redrawMs.Max():F2} ms";
            }

            var tickMs = frames.TickFrameMs();
            tickSets.Add((label, tickMs.Average(), frames.P99Ms(tickMs)));
            TestContext.WriteLine($"[Perf] {label}, open in the hub view at {frames.Width}x{frames.Height} pixels: its opening frame {openingMs:F2} ms; then {frames.FrameMs.Count} frames: {frames.TickSplit()}{redrawn}; {frames.CanvasTimes()}; {frames.MarkerTimes("UGUI.Rendering.UpdateBatches", name => name == "UGUI.Rendering.UpdateBatches")}; {frames.MarkerTimes("GC", name => name.StartsWith("GC."))}; {frames.WorstFrameSplit()}");
        }

        /// <summary>
        /// Writes every enemy as met, every other drop as found and every item as found straight into the world, as a setup step; the
        /// tear-down puts back what was there. Returns the drops left closed, this enemy's first.
        /// </summary>
        private FoundDrop[] FillDiscoveries(WikiFacts facts, ContentId first)
        {
            var drops = facts.Enemies.OrderByDescending(enemy => enemy == first)
                .SelectMany(enemy => facts.DropsOf(enemy).Select(drop => drop.ItemId).Concat(facts.RareListsOf(enemy).SelectMany(list => list.Items)).Distinct()
                    .Select(item => new FoundDrop { EnemyId = enemy, ItemId = item }))
                .ToArray();
            var met = facts.Enemies.Select(enemy => new MetEnemy { EnemyId = enemy, Kills = 1000 }).ToArray();
            var items = _game.Container.Resolve<ContentAssetIndex>().ItemIds.Select(item => new FoundItem { ItemId = item }).ToArray();
            _restoreDiscoveries = WriteDiscoveries(met, drops.Where((_, place) => place % 2 == 0).ToArray(), items);
            return drops.Where((_, place) => place % 2 == 1).ToArray();
        }

        /// <summary>Puts these into the lists of what the player met and found; returns what puts back the ones there were.</summary>
        private Action WriteDiscoveries(MetEnemy[] met, FoundDrop[] drops, FoundItem[] items)
        {
            var entityManager = _game.World.EntityManager;
            entityManager.CompleteAllTrackedJobs();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Discoveries>());
            var lists = query.GetSingletonEntity();
            var metBefore = entityManager.GetBuffer<MetEnemy>(lists, true).AsNativeArray().ToArray();
            var dropsBefore = entityManager.GetBuffer<FoundDrop>(lists, true).AsNativeArray().ToArray();
            var itemsBefore = entityManager.GetBuffer<FoundItem>(lists, true).AsNativeArray().ToArray();
            entityManager.GetBuffer<MetEnemy>(lists).CopyFrom(met);
            entityManager.GetBuffer<FoundDrop>(lists).CopyFrom(drops);
            entityManager.GetBuffer<FoundItem>(lists).CopyFrom(items);
            return () => WriteDiscoveries(metBefore, dropsBefore, itemsBefore);
        }

        /// <summary>Kills of this enemy and these drops from the next tick on; the tear-down ends it.</summary>
        private void Discover(ContentId enemy, FoundDrop[] drops)
        {
            _busy = _game.World.CreateSystemManaged<BusyDiscoveries>();
            _busy.Enemy = enemy;
            System.Array.ForEach(drops, _busy.Drops.Enqueue);
            _game.World.GetExistingSystemManaged<FixedStepSimulationSystemGroup>().AddSystemToUpdateList(_busy);
        }

        private void StopDiscovering()
        {
            if (_busy == null)
            {
                return;
            }

            _game.World.GetExistingSystemManaged<FixedStepSimulationSystemGroup>().RemoveSystemFromUpdateList(_busy);
            _game.World.DestroySystemManaged(_busy);
            _busy = null;
        }

        /// <summary>Writes as many recent sales as the list holds straight into the world, as a setup step; returns the ones it had.</summary>
        private BuybackEntry[] FillBuyback()
        {
            string[] keys = { "iron_sword", "rat_tail", "weapon_scroll", "wolf_pelt", "iron_helmet", "heal_potion" };
            var sales = Enumerable.Range(0, BuybackCapacity())
                // Far above the ids the game hands out.
                .Select(i => new BuybackEntry { SaleId = ulong.MaxValue - (ulong)i, ItemId = new ContentId(keys[i % keys.Length]), Count = 1, Price = 10 + i })
                .ToArray();
            return SetBuyback(sales);
        }

        /// <summary>Puts these recent sales into the list; returns the ones it had.</summary>
        private BuybackEntry[] SetBuyback(BuybackEntry[] sales)
        {
            var entityManager = _game.World.EntityManager;
            entityManager.CompleteAllTrackedJobs();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<BuybackList>());
            var entries = entityManager.GetBuffer<BuybackEntry>(query.GetSingletonEntity());
            var previous = entries.AsNativeArray().ToArray();
            entries.Clear();
            foreach (var sale in sales)
            {
                entries.Add(sale);
            }

            return previous;
        }

        private int BuybackCapacity()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>());
            return query.GetSingleton<EconomyRules>().BuybackCapacity;
        }

        /// <summary>
        /// A setup shortcut, as a save from before the demo has it: the board no longer gives this quest, which is retired. The
        /// tear-down abandons it.
        /// </summary>
        private void TakeBringQuest()
        {
            if (IsQuestActive(BringQuest))
            {
                return;
            }

            _hasTakenQuest = true;
            var entityManager = _game.World.EntityManager;
            entityManager.CompleteAllTrackedJobs();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<QuestLog>());
            entityManager.GetBuffer<ActiveQuest>(query.GetSingletonEntity()).Add(new ActiveQuest { QuestId = new ContentId(BringQuest) });
        }

        /// <summary>Whether the quest log holds the quest as taken.</summary>
        private bool IsQuestActive(string questKey)
        {
            var entityManager = _game.World.EntityManager;
            entityManager.CompleteAllTrackedJobs();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<QuestLog>());
            var quests = entityManager.GetBuffer<ActiveQuest>(query.GetSingletonEntity(), true);
            for (int i = 0; i < quests.Length; i++)
            {
                if (quests[i].QuestId == new ContentId(questKey))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Writes the stash's slots straight into the world, as a setup step: single items and stacks of a few kinds; the
        /// tear-down gives back the ones it had. The stash windows keep their last read and order while closed, so each set's
        /// stash starts at another kind, and each screen size's: its opening reads and sorts anew.
        /// </summary>
        /// <param name="shift">Kinds more to start at.</param>
        /// <param name="hasEnhanced">Every 8th iron sword an enhanced instance (+1 to +5).</param>
        private void FillStash(int shift = 0, bool hasEnhanced = false)
        {
            var entityManager = _game.World.EntityManager;
            entityManager.CompleteAllTrackedJobs();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SharedStash>());
            var stash = query.GetSingletonEntity();
            string[] keys = { "iron_sword", "rat_tail", "weapon_scroll", "wolf_pelt", "iron_helmet", "heal_potion", "leather", "copper_ring" };
            var slots = entityManager.GetBuffer<InventorySlot>(stash);
            _previousStash ??= slots.AsNativeArray().ToArray();
            slots.Clear();
            // 9 at 1080 pixels high, 4 at 480: another first kind at each size.
            shift += _height / 120;
            for (int i = 0; i < StashItems; i++)
            {
                string key = keys[(i + shift) % keys.Length];
                var instance = Entity.Null;
                if (hasEnhanced && key == "iron_sword" && i / keys.Length % 8 == 0)
                {
                    instance = entityManager.CreateEntity();
                    _instances.Add(instance);
                    entityManager.AddComponentData(instance, new ItemInstance { ItemId = new ContentId(key) });
                    // Far above the ids the game hands out.
                    entityManager.AddComponentData(instance, new PersistentId { Value = ulong.MaxValue - (ulong)i });
                    entityManager.AddComponentData(instance, new Enhancement { Level = 1 + i % 5 });
                    // Adding components moved the stash's chunk: its buffer is fetched again.
                    slots = entityManager.GetBuffer<InventorySlot>(stash);
                }

                slots.Add(new InventorySlot { ItemId = new ContentId(key), Count = key == "rat_tail" || key == "wolf_pelt" || key == "leather" ? 1 + i % 20 : 1, Instance = instance });
            }
        }

        /// <summary>
        /// The stash as it was before <see cref="FillStash"/>, written straight into the world as that was: no command takes
        /// items out of it without paying for them.
        /// </summary>
        private void GiveStashBack()
        {
            if (_previousStash == null)
            {
                return;
            }

            var entityManager = _game.World.EntityManager;
            entityManager.CompleteAllTrackedJobs();
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SharedStash>());
            var slots = entityManager.GetBuffer<InventorySlot>(query.GetSingletonEntity());
            slots.Clear();
            foreach (var slot in _previousStash)
            {
                slots.Add(slot);
            }

            _previousStash = null;
            _instances.ForEach(entityManager.DestroyEntity);
            _instances.Clear();
        }

        /// <summary>No UI graphic under the point or its sway.</summary>
        private bool IsClearOfUi(Vector2 point)
        {
            return UiUnder(point) == "none" && UiUnder(point + new Vector2(SwayPixels, SwayPixels)) == "none" && UiUnder(point - new Vector2(SwayPixels, SwayPixels)) == "none"
                && UiUnder(point + new Vector2(SwayPixels, -SwayPixels)) == "none" && UiUnder(point + new Vector2(-SwayPixels, SwayPixels)) == "none";
        }

        /// <summary>The UI graphics the event system finds under a screen point, for the printout.</summary>
        private string UiUnder(Vector2 point)
        {
            var results = new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = point }, results);
            return results.Count == 0 ? "none" : string.Join(", ", results.Select(result => result.gameObject.name));
        }

        /// <summary>Hires characters into the hub's pool until it holds <see cref="HubCharacters"/>, for gold it adds: what they cost, so the wallet ends as it was.</summary>
        private IEnumerator HireUpTo(ISimCommandSender commands, IDevCommandSender dev, RosterReader roster)
        {
            int missing = HubCharacters - roster.Snapshot.Value.Pool.Count;
            _charactersBefore = Characters();
            int cost = HireCost(missing);
            if (cost > 0)
            {
                dev.GiveGold(cost);
            }

            // The gold first: a hire in the same tick as the gift may be refused for its price.
            float paid = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < paid)
            {
                yield return null;
            }

            for (int i = 0; i < missing; i++)
            {
                commands.Hire(new FixedString64Bytes($"villager{i}"), new ContentId(ClassKey));
            }

            float deadline = Time.realtimeSinceStartup + HireSeconds;
            while (roster.Snapshot.Value.Pool.Count < HubCharacters && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(roster.Snapshot.Value.Pool.Count, Is.EqualTo(HubCharacters), $"{HubCharacters} characters in the hub");
        }

        /// <summary>What this many more characters cost, the free hires first.</summary>
        private int HireCost(int count)
        {
            var entityManager = _game.World.EntityManager;
            using var rules = entityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>());
            var economy = rules.GetSingleton<EconomyRules>();
            using var wallets = entityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerWallet>());
            var wallet = wallets.GetSingleton<PlayerWallet>();
            return Mathf.Max(0, count - economy.FreeHiresLeft(wallet.HiredCount, wallet.FreeHires)) * economy.HireCost;
        }

        private Entity[] Characters()
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
            using var characters = query.ToEntityArray(Allocator.Temp);
            return characters.ToArray();
        }

        /// <summary>A walker's view shows its body.</summary>
        private bool IsDrawn(Walker walker)
        {
            var body = walker.View.Renderers[(int)UnitLayer.Body];
            return walker.View.Root.activeInHierarchy && body.enabled && body.sprite != null;
        }

        /// <summary>A screen point on the middle of the strip of a building with a window, the one nearest the screen's middle.</summary>
        private (BuildingKind Kind, Vector2 Point) BuildingOnScreen(LocationMap map, PresentationScene scene)
        {
            var middle = new Vector2(scene.Camera.pixelWidth, scene.Camera.pixelHeight) / 2f;
            var found = (Kind: BuildingKind.None, Point: Vector2.zero);
            float best = float.MaxValue;
            foreach (var cell in map.Walls.cellBounds.allPositionsWithin)
            {
                // Unity's null check: a block's missing sprite is no strip.
                if (map.Walls.GetTile(cell) is MapTile { Building: not BuildingKind.None } tile && tile.sprite != null)
                {
                    Vector2 point = scene.Camera.WorldToScreenPoint(map.Walls.GetCellCenterWorld(cell) + tile.sprite.bounds.center);
                    float distance = (point - middle).sqrMagnitude;
                    if (distance < best && point.x > SwayPixels && point.y > SwayPixels && point.x < scene.Camera.pixelWidth - SwayPixels && point.y < scene.Camera.pixelHeight - SwayPixels && IsClearOfUi(point))
                    {
                        best = distance;
                        found = (tile.Building, point);
                    }
                }
            }

            Assert.That(found.Kind, Is.Not.EqualTo(BuildingKind.None), "a building with a window on screen");
            return found;
        }

        /// <summary>A simulated mouse whose input reaches the game in batchmode, as in <see cref="SliceSmokeTests"/>.</summary>
        private IEnumerator UseMouse()
        {
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _mouse = InputSystem.AddDevice<Mouse>();
            yield return null;
        }

        /// <summary>Zooms the camera; the tear-down puts back the zoom found by the test's first call.</summary>
        private void SetZoom(float zoom)
        {
            float found = _game.SetZoom(zoom);
            _zoomBefore ??= found;
        }

        /// <summary>Lets frames pass until the camera stops.</summary>
        private IEnumerator SettleCamera(RenderedFrames frames)
        {
            var camera = _camera!.transform;
            float deadline = Time.realtimeSinceStartup + SettleSeconds;
            float moved;
            do
            {
                var start = camera.position;
                float windowEnd = Time.realtimeSinceStartup + SettleWindow;
                while (Time.realtimeSinceStartup < windowEnd)
                {
                    yield return frames.Next(false);
                }

                moved = Vector3.Distance(start, camera.position);
            }
            while (moved >= SettledMove && Time.realtimeSinceStartup < deadline);
            Assert.That(moved, Is.LessThan(SettledMove), $"the camera stopped within {SettleSeconds} s");
        }

        /// <summary>Moves the camera, as a player's drag would (<see cref="CameraRig.Pan"/>), so that it centers on a cell (as <see cref="WallDenseFieldTests"/>).</summary>
        private void PanTo(CameraRig rig, PresentationScene scene, PresentationConfig config, IsoProjection projection, int2 cell)
        {
            var camera = scene.Camera;
            var offset = scene.ViewRoot.TransformPoint(projection.ToView((float2)cell + 0.5f)) - scene.CameraTarget.position;
            float worldPerPixel = 2f * camera.orthographicSize / camera.pixelHeight * config.PanSpeed;
            var drag = new Vector2(-Vector3.Dot(offset, camera.transform.right), -Vector3.Dot(offset, camera.transform.up)) / worldPerPixel;
            rig.Pan(drag);
        }

        /// <summary>The village's cells whose centers are on screen.</summary>
        private List<int2> OnScreenCells(PresentationScene scene, IsoProjection projection, int2 size)
        {
            var cells = new List<int2>();
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    if (IsOnScreen(scene, projection, new float2(x, y) + 0.5f))
                    {
                        cells.Add(new int2(x, y));
                    }
                }
            }

            return cells;
        }

        private bool IsOnScreen(PresentationScene scene, IsoProjection projection, float2 localPosition)
        {
            var viewport = scene.Camera.WorldToViewportPoint(scene.ViewRoot.TransformPoint(projection.ToView(localPosition)));
            return viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }

        /// <summary>The village with its walkers, written to TestResults (the UI's overlay canvas isn't in a camera render).</summary>
        private void SaveScreenshot(Camera camera)
        {
            var image = _game.Capture(camera);
            try
            {
                _game.Save(image, $"village_{_width}x{_height}.png");
            }
            finally
            {
                Object.Destroy(image);
            }
        }
    }
}
