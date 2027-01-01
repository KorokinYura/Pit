using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Pit.UI.Enhancing;
using Pit.UI.GroupPanel;
using Pit.UI.Groups;
using Pit.UI.Inventory;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Group = Pit.Sim.Roster.Group;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The frame time with a full group panel (Plan 05 Task 9), in a rendered play mode run: eight groups of four hired
    /// warriors, each with three effects, fight aggressive enemies in the field next to Quick start's hero, so the panel scrolls and its
    /// health and mana bars change all the time: whatever the fight does, every one of them loses some of both in one
    /// tick and gets it back in the next, so since visual pass M2 all 32 also flash, with up to
    /// PresentationConfig.HitEffectMax effects: not comparable with earlier measurements. The limit of active
    /// characters is raised for it in the game's world only. Measured as BigFieldTests does, but only at 1920×1080
    /// (Yura, 2026-12-22: at 1366×768 too it took 15 of the PlayMode suite's 26 minutes; that the interface fits the
    /// smaller screen is EditMode's to check) and at DefaultZoom, whatever ran before (Yura, 2026-12-23),
    /// with the canvas of that size, drawn by the camera (an overlay would have the batchmode screen's
    /// size), and again with the groups window open on a group's settings, with the character windows
    /// open, with every character's path drawn and with every warrior under manual control and attacked, so that its two
    /// marks show, each set under its own ceilings. At the end it saves
    /// a picture of the interface (TestResults/group-panel-*.png) and of the groups window's four views
    /// (groups-window-*.png), and of the paths drawn while four warriors walk (Plan 05 Task 23c, path-lines-*.png). The
    /// hired characters are gone afterwards. Run it through tools/run-editmode-tests.ps1 -Platform PlayMode.
    /// </summary>
    [Category("Performance")]
    [TestFixture(1920, 1080)]
    public sealed class GroupPanelFieldTests
    {
        private const int GroupCount = 8;
        private const int GroupSize = 4;
        private const int WarmUpFrames = 120;
        // More than the groups window's lists show at once.
        private const int RecruitCount = 24;
        private const int MainCapacity = 14000;
        /// <summary>How many times every window is closed and opened again to measure a reopening.</summary>
        private const int Reopenings = 10;
        // The window sets' steady tick frames: more than the fight's 300, so the p99 is not one rare frame. Yura's
        // number (2026-12-22), 1000 before; the sets' ceilings below come from runs of 1000 at 1366×768, the slower
        // size, so they are a little loose here.
        private const int WindowTickFrames = 500;
        // 500 tick frames at up to 200 frames a second.
        private const int WindowCapacity = 10000;
        // A tick frame slower than this misses two frames at 60 frames a second.
        private const double SlowTickFrameMs = 33.0;
        // Past Unity's default of 180 s for a test.
        private const int TimeoutMs = 900000;
        private const double FrameCeilingMs = 1000.0 / 60.0;
        // The p99 ceilings below come from full PlayMode runs, where BigFieldTests had left the camera at MaxZoom, so they
        // are looser at the DefaultZoom this case sets since 2026-12-23.
        // The fight's ceiling: about 1.5 times the highest measured p99 (20.84 ms, the full PlayMode runs of 2026-12-19,
        // measurements.md), rounded up; Yura's OK 2026-12-19.
        private const double TickFrameP99CeilingMs = 32.0;
        // The steady frames with the groups window open on a group's settings: about 1.5 times the highest measured p99 of its
        // 1000 tick frames (21.58 ms at 1366x768, the full PlayMode runs of 2026-12-19, measurements.md), rounded up; Yura's OK
        // 2026-12-19.
        private const double SettingsTickFrameP99CeilingMs = 33.0;
        // The steady frames with character windows open over the panel (two inventories, or every M1-M3 window): about 1.5
        // times the highest measured p99 of 1000 tick frames (24.87 ms at 1366x768, the full PlayMode runs of 2026-12-19,
        // measurements.md), rounded up; Yura's OK 2026-12-19.
        private const double WindowsTickFrameP99CeilingMs = 38.0;
        // The steady frames with every character's path drawn (All), the first group's four walking long orders: about 1.5
        // times the highest measured p99 of 1000 tick frames (21.79 ms at 1366x768, the full PlayMode runs of 2026-12-19,
        // measurements.md), rounded up; Yura's OK 2026-12-19.
        private const double PathsTickFrameP99CeilingMs = 33.0;
        // At least so many marks of attacked members in every measured frame: the selected one has none.
        private const int MinAttacked = GroupCount * GroupSize / 2;
        // Turns of the blink in the set: 500 tick frames are 50 s, a turn is well under 1 s.
        private const int MinBlinks = 20;
        // A bar redraws at any change.
        private const int HealthChange = 5;
        private const int PoisonHit = 3;
        // Together with the heals between its hits, more than the poison takes.
        private const int PoisonHeal = PoisonHit;
        private const int ManaChange = 5;
        // The fight's skills cost less than this between two restores.
        private const int SkillMana = 3;
        // A battle cry cast on them leaves one of its own.
        private const int CrowdedEffects = 12;
        // Longer than the test.
        private const int EffectTicks = 100000;
        private const float StepSeconds = 30f;
        private const float SettleTimeScale = 4f;
        // Some wait for their place among the others.
        private const float HomeDistance = 2f;

        private static readonly string[] EffectKeys = { "battle_cry_fx", "rage_fx", "poison" };
        // Every slot the inventory's drawing of the character shows, and more.
        private static readonly (EquipmentSlotKind Slot, string Item)[] Gear =
        {
            (EquipmentSlotKind.MainHand, "iron_sword"), (EquipmentSlotKind.OffHand, "wooden_shield"), (EquipmentSlotKind.Helmet, "iron_helmet"),
            (EquipmentSlotKind.Armor, "cloth_armor"), (EquipmentSlotKind.Gloves, "cloth_gloves"), (EquipmentSlotKind.Boots, "cloth_boots"),
            (EquipmentSlotKind.Ring, "copper_ring"), (EquipmentSlotKind.Cloak, "cloth_cloak"),
        };
        private static readonly string[] BarItems = { "heal_potion", "bandage", "rage_potion" };

        private readonly GameScenes _game = new GameScenes();
        private readonly int _width;
        private readonly int _height;
        // Who was there before this test changed anything; null until then.
        private Entity[]? _charactersBefore;
        private Entity[] _groupsBefore = Array.Empty<Entity>();
        private Entity[] _warriors = Array.Empty<Entity>();
        private float _timeScale;
        private Camera? _camera;
        // The zoom a test found, put back in the tear-down; null when it set none.
        private float? _zoomBefore;
        // The wind a test found, as the zoom.
        private WindChoice? _windBefore;
        // Gives the enemies back the temperaments a test took; null when it took none.
        private Action? _calmEnemies;
        private int _previousLimit;
        private PlayerWallet _previousWallet;
        private bool _showedDamage;
        private bool _showedHeal;
        private int _changedTicks;
        // The ticks in which the mana the panel shows changed.
        private int _changedManaTicks;
        private CameraScreen? _screen;
        // What a set had to show and didn't, said at the test's end: failing at once, it would hide every broken ceiling.
        private readonly List<string> _unshown = new List<string>();
        // The steady window sets' tick frames, checked at the test's end: label, average, p99, the p99's ceiling.
        private readonly List<(string Label, double Average, double P99, double P99Ceiling)> _checks = new List<(string Label, double Average, double P99, double P99Ceiling)>();

        public GroupPanelFieldTests(int width, int height)
        {
            _width = width;
            _height = height;
        }

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _checks.Clear();
            _unshown.Clear();
        }

        /// <summary>
        /// Play mode lasts the whole run: the next test finds the canvas as it was and only the hero, in the hub, with the
        /// enemies the warriors drew to the entry back home, else they would all fall on the hero. Every wait here ends in
        /// time without failing, so everything is put back whatever went wrong.
        /// </summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_windBefore is { } windBefore)
            {
                _game.SetWind(windBefore);
                _windBefore = null;
            }

            _calmEnemies?.Invoke();
            _calmEnemies = null;
            if (_zoomBefore is { } zoomBefore)
            {
                _game.SetZoom(zoomBefore);
                _zoomBefore = null;
            }

            RestoreScreen();
            Time.timeScale = SettleTimeScale;
            if (_charactersBefore != null)
            {
                yield return Settle();
                // The village shown before the hired go: opening after that and before the next tick, it would make walkers of them
                // from a roster read while they lived.
                var walkers = _game.Container.Resolve<HubWalkers>();
                yield return Wait(() => walkers.IsShown);
                // Left when the wait for the recall or the disband timed out.
                Array.ForEach(Groups(), _game.World.EntityManager.DestroyEntity);
                Array.ForEach(Hired(), _game.World.EntityManager.DestroyEntity);
                Set(new ActiveCharacterLimit { Value = _previousLimit });
                Set(_previousWallet);
                var display = _game.Container.Resolve<GameSettings>();
                display.ShowDamageNumbers = _showedDamage;
                display.ShowHealNumbers = _showedHeal;
                _charactersBefore = null;
            }

            Time.timeScale = _timeScale;
        }

        /// <summary>Everyone back to the hub, the warriors' groups gone, the enemies home.</summary>
        private IEnumerator Settle()
        {
            var entityManager = _game.World.EntityManager;
            var sender = _game.Container.Resolve<ISimCommandSender>();
            Array.ForEach(Find<Group>(), sender.RecallGroup);
            yield return Wait(() => Find<Group>().All(group => entityManager.GetComponentData<Group>(group).Location == Entity.Null));
            var groups = Groups();
            Array.ForEach(groups, sender.DisbandGroup);
            yield return Wait(() => !groups.Any(entityManager.Exists));
            yield return Wait(AreEnemiesHome);
        }

        [UnityTest]
        // The window sets' 500 tick frames take about 50 s each at 10 ticks a second.
        [Timeout(TimeoutMs)]
        public IEnumerator EightGroupsOfFour_InTheField_FrameUnderCeiling()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            _windBefore = _game.SetWind(WindChoice.Light);
            _calmEnemies = _game.MakeEnemiesAggressive();
            Time.timeScale = 1f;
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            float zoom = container.Resolve<PresentationConfig>().DefaultZoom;
            _zoomBefore = _game.SetZoom(zoom);
            yield return CreateGroups();
            yield return SendGroups(_game.FindLocation(watched.Index).DefinitionId);
            PutEffectsOn(_warriors);

            var panel = container.Resolve<GroupPanelView>();
            yield return _game.NextTick();
            Assert.That(panel.Groups.Count(entry => entry.gameObject.activeInHierarchy), Is.EqualTo(GroupCount + 1), "every group is on the panel");
            Assert.That(panel.Groups.Sum(entry => entry.Members.Where((member, i) => member.gameObject.activeInHierarchy && _warriors.Contains(member.Drawn.Character) && entry.EffectRows[i].HasIcons).Count()), Is.EqualTo(GroupCount * GroupSize), "every warrior's effects are beside it");

            ShowOnCamera(container);
            yield return null;
            Assert.That(_camera!.orthographicSize, Is.EqualTo(zoom).Within(0.001f), "the camera draws at the default zoom");
            using var frames = new RenderedFrames(_game, _camera!, _width, _height, MainCapacity);
            yield return MeasureFight(frames, WarmUpFrames);

            Assert.That(watched.IsLocation, Is.True, "still in the field");
            Assert.That(_changedTicks, Is.GreaterThan(frames.TickFrameCount * 9 / 10), "the panel redrew in the tick frames");
            Assert.That(_changedManaTicks, Is.GreaterThan(frames.TickFrameCount * 9 / 10), "its mana bars changed in the tick frames");
            var tickMs = frames.TickFrameMs();
            double tickP99 = frames.P99Ms(tickMs);
            TestContext.WriteLine($"[Perf] group panel with {GroupCount} groups of {GroupSize} in the field at {frames.Width}x{frames.Height} pixels, zoomed to {_camera!.orthographicSize} (DefaultZoom), {_game.Living(watched.Index).Length} living units, every warrior's health and mana changing every tick, {EffectKeys.Length} effects on each, {frames.FrameMs.Count} frames: {frames.TickSplit()}; of it the camera render, the canvas in it, {frames.RenderReadings.Average:F2} ms (average){frames.RenderReadings.Note}; the roster changed in {_changedTicks} of the tick frames; {frames.CanvasTimes()}; {frames.WorstFrameSplit()}");
            yield return MeasureSettings(container);
            yield return MeasureCharacterWindows(container);
            yield return MeasurePaths(container);
            yield return MeasureByHand(container);
            Assert.That(_camera!.orthographicSize, Is.EqualTo(zoom).Within(0.001f), "every set was drawn at the default zoom");
            yield return EnhancementPictures(container);
            yield return PrepareForPicture(panel);
            yield return HireRecruits();
            yield return Picture(container);
            yield return WindowPictures(container);
            // Every ceiling is checked before the test fails, so a red run shows each one it broke (Unity's NUnit has no
            // Assert.Multiple). tools/foreign-load/TimedTests.cs knows a broken ceiling by this message.
            var broken = new List<string>();
            Under(broken, "the average of the tick frames", tickMs.Average(), FrameCeilingMs);
            Under(broken, "the p99 of the tick frames", tickP99, TickFrameP99CeilingMs);
            foreach (var check in _checks)
            {
                Under(broken, $"the average of the tick frames with {check.Label}", check.Average, FrameCeilingMs);
                Under(broken, $"the p99 of the tick frames with {check.Label}", check.P99, check.P99Ceiling);
            }

            foreach (string unshown in _unshown)
            {
                TestContext.WriteLine($"[Perf] not shown: {unshown}");
            }

            Assert.That(broken, Is.Empty, "the ceilings the frames broke");
            Assert.That(_unshown, Is.Empty, "what the sets had to show");
        }

        /// <summary>Adds a broken ceiling to <paramref name="broken"/>: its label, the measured time and the ceiling.</summary>
        private void Under(List<string> broken, string label, double ms, double ceilingMs)
        {
            if (ms >= ceilingMs)
            {
                broken.Add($"{label}: {ms:F2} ms, not under {ceilingMs:F1} ms");
            }
        }

        /// <summary>Measures until there are enough tick frames, every warrior's health and mana changing in every tick.</summary>
        private IEnumerator MeasureFight(RenderedFrames frames, int warmUpFrames, Action? everyFrame = null)
        {
            var clock = _game.Container.Resolve<TickClock>();
            var roster = _game.Container.Resolve<RosterReader>().Snapshot;
            _changedTicks = 0;
            _changedManaTicks = 0;
            int mana = ManaOf(roster.Value);
            bool isHurt = false;
            frames.CountFights(_game.Container.Resolve<WatchedLocation>().Index);
            for (int frame = 0; frame < warmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                uint version = roster.Version;
                int ticks = frames.TickFrameCount;
                yield return frames.Next(frame >= warmUpFrames);
                if (frames.TickFrameCount > ticks && roster.Version != version)
                {
                    _changedTicks++;
                    int shown = ManaOf(roster.Value);
                    _changedManaTicks += shown != mana ? 1 : 0;
                    mana = shown;
                }

                everyFrame?.Invoke();
                // Asked in the frame after a tick, so it is done in the next one, whose frame draws it.
                if (clock.IsNewTick)
                {
                    isHurt = !isHurt;
                    ChangeVitals(isHurt);
                }
            }

            frames.AssertFought();
        }

        /// <summary>The mana of every member on the panel together.</summary>
        private int ManaOf(RosterSnapshot roster)
        {
            int mana = 0;
            for (int i = 0; i < roster.Members.Count; i++)
            {
                mana += roster.Members[i].Mana;
            }

            return mana;
        }

        /// <summary>
        /// Prints the frames with the groups window open on a fighting group's settings: the two that open them, on their own,
        /// then, after <see cref="WarmUpFrames"/> unmeasured frames, the steady ones, which are checked at the test's end.
        /// </summary>
        private IEnumerator MeasureSettings(IObjectResolver container)
        {
            var windows = container.Resolve<WindowStack>();
            IWindow? window = null;
            var opening = Array.Empty<double>();
            try
            {
                using (var open = new RenderedFrames(_game, _camera!, _width, _height, MainCapacity))
                {
                    // The recorders have nothing in their first frame.
                    yield return open.Next(false);
                    window = windows.Open(WindowId.Groups);
                    yield return open.Next(true);
                    var view = container.Resolve<Canvas>().GetComponentInChildren<GroupsWindowView>();
                    ClickTile(view, Groups()[0]);
                    yield return open.Next(true);
                    Assert.That(view.Settings.gameObject.activeInHierarchy, Is.True, "the settings are shown");
                    opening = open.FrameMs.ToArray();
                }

                using var frames = new RenderedFrames(_game, _camera!, _width, _height, WindowCapacity, WindowTickFrames);
                yield return MeasureFight(frames, WarmUpFrames);
                TestContext.WriteLine($"[Perf] the same with the groups window on a fighting group's settings at {frames.Width}x{frames.Height} pixels: the window opens in {opening[0]:F2} ms, its settings in {opening[1]:F2} ms; then, after {WarmUpFrames} frames, {frames.FrameMs.Count} frames: {Steady(frames)}");
                Check("the groups window's settings", frames, SettingsTickFrameP99CeilingMs);
            }
            finally
            {
                if (window != null)
                {
                    windows.Close(window);
                }
            }
        }

        /// <summary>
        /// A steady set's printout: the tick split, the tick frames slower than <see cref="SlowTickFrameMs"/>, the canvas and
        /// its batching, the UI loop, the slowest tick frame and the worst frame by marker.
        /// </summary>
        private string Steady(RenderedFrames frames)
        {
            const string batching = "UGUI.Rendering.UpdateBatches";
            return $"{frames.TickSplit()}; {frames.TickFramesOver(SlowTickFrameMs)} tick frames over {SlowTickFrameMs:F0} ms; {frames.CanvasTimes()}; {frames.MarkerTimes(batching, name => name == batching)}; {frames.MarkerTimes("UI loop", name => name.Contains("VContainer"))}; {frames.SlowestTickFrameSplit()}; {frames.WorstFrameSplit()}";
        }

        /// <summary>Keeps a steady set's tick frames for the ceilings checked at the test's end, after its pictures.</summary>
        private void Check(string label, RenderedFrames frames, double p99Ceiling)
        {
            var tickMs = frames.TickFrameMs();
            _checks.Add((label, tickMs.Average(), frames.P99Ms(tickMs), p99Ceiling));
        }

        /// <summary>
        /// Prints the frames with every character window open over the fighting groups: the hero, selected, wears gear in every
        /// drawn slot and has the bar's page full; first the frame that opens its inventory, then two inventories (the hero's and
        /// a warrior's), then every M1-M3 window: those two, the hero's skills and stats, the groups window and the warrior's
        /// enhancement window with a sword and a scroll in it.
        /// </summary>
        private IEnumerator MeasureCharacterWindows(IObjectResolver container)
        {
            var entityManager = _game.World.EntityManager;
            var hero = container.Resolve<Selection>().Selected;
            var warrior = _warriors[0];
            var bar = entityManager.GetBuffer<SkillBarSlot>(hero).ToNativeArray(Allocator.Temp).ToArray();
            var gear = _game.Dress(entityManager, hero, Gear);
            var windows = container.Resolve<WindowStack>();
            var opened = new List<IWindow>();
            try
            {
                FillBarPage(hero);
                PutForEnhancing(warrior);
                var opening = Array.Empty<double>();
                using (var open = new RenderedFrames(_game, _camera!, _width, _height, MainCapacity))
                {
                    yield return open.Next(false);
                    opened.Add(windows.Open(WindowId.Inventory, hero));
                    yield return open.Next(true);
                    var view = container.Resolve<Canvas>().GetComponentInChildren<InventoryView>();
                    Assert.That(view.Equipment.Count(slot => !slot.Item.IsNone), Is.GreaterThanOrEqualTo(Gear.Length), "the hero wears the gear");
                    Assert.That(container.Resolve<BottomBarView>().Slots.Take(10).All(slot => slot.Icon.enabled), Is.True, "the bar's page is full");
                    opened.Add(windows.Open(WindowId.Inventory, warrior));
                    yield return open.Next(true);
                    opening = open.FrameMs.ToArray();
                }

                using (var frames = new RenderedFrames(_game, _camera!, _width, _height, WindowCapacity, WindowTickFrames))
                {
                    yield return MeasureFight(frames, WarmUpFrames);
                    TestContext.WriteLine($"[Perf] the same with two inventories open (the hero's, in full gear, and a fighting warrior's) at {frames.Width}x{frames.Height} pixels: the hero's inventory opens in {opening[0]:F2} ms, the warrior's in {opening[1]:F2} ms; then, after {WarmUpFrames} frames, {frames.FrameMs.Count} frames: {Steady(frames)}");
                    Check("two inventories", frames, WindowsTickFrameP99CeilingMs);
                }

                using (var open = new RenderedFrames(_game, _camera!, _width, _height, MainCapacity))
                {
                    yield return open.Next(false);
                    opened.Add(windows.Open(WindowId.Skills, hero));
                    opened.Add(windows.Open(WindowId.Stats, hero));
                    opened.Add(windows.Open(WindowId.Groups));
                    yield return open.Next(true);
                    yield return OpenEnhancement(container, warrior, opened, open.Next(true));
                    opening = open.FrameMs.ToArray();
                }

                using var all = new RenderedFrames(_game, _camera!, _width, _height, WindowCapacity, WindowTickFrames);
                yield return MeasureFight(all, WarmUpFrames);
                var enhancement = container.Resolve<Canvas>().GetComponentInChildren<EnhancementView>();
                Assert.That(enhancement.ItemSlot.Item.Id, Is.EqualTo(new ContentId("iron_sword")), "the sword is in the enhancement window");
                TestContext.WriteLine($"[Perf] the same with every M1-M3 window open (two inventories, the hero's skills and stats, the groups window, the warrior's enhancement window) at {all.Width}x{all.Height} pixels: the skills, stats and groups windows open in {opening[0]:F2} ms, the enhancement window in {opening[1]:F2} ms; then, after {WarmUpFrames} frames, {all.FrameMs.Count} frames: {Steady(all)}");
                Check("every window", all, WindowsTickFrameP99CeilingMs);
                yield return MeasureReopening(container, hero, warrior, opened);
            }
            finally
            {
                container.Resolve<ConfirmDialog>().TryCancel();
                opened.ForEach(windows.Close);
                var restored = entityManager.GetBuffer<SkillBarSlot>(hero);
                for (int i = 0; i < bar.Length; i++)
                {
                    restored[i] = bar[i];
                }

                _game.Undress(entityManager, hero, gear);
            }
        }

        /// <summary>
        /// Prints the frames with every character's path drawn (All, Plan 05 Task 23c): the first group's four warriors, watched
        /// and under manual control, walk long orders back and forth while the others fight; checked at the test's end. Then
        /// saves pictures of the lines with All and with Selected (path-lines-*.png). Everything is put back after.
        /// </summary>
        private IEnumerator MeasurePaths(IObjectResolver container)
        {
            var entityManager = _game.World.EntityManager;
            var sender = container.Resolve<ISimCommandSender>();
            var characterOrders = container.Resolve<ICharacterCommandSender>();
            var settings = container.Resolve<GameSettings>();
            var selection = container.Resolve<Selection>();
            var lines = container.Resolve<PathLines>();
            var paths = settings.Paths;
            using var observedQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ObservedGroup>());
            var observed = observedQuery.GetSingleton<ObservedGroup>().Group;
            var hero = selection.Selected;
            var walkers = _warriors.Take(GroupSize).ToArray();
            var offsets = new[] { new float2(7f, 0f), new float2(0f, 7f), new float2(5f, 5f), new float2(7f, 3f) };
            var homes = walkers.Select(walker => entityManager.GetComponentData<LocalTransform>(walker).Position.xy).ToArray();
            var isOut = new bool[GroupSize];
            // The tick an order was sent in: it is applied in the next tick, so none is sent again before then.
            var orderTicks = new uint[GroupSize];
            var clock = container.Resolve<TickClock>();
            try
            {
                settings.Paths = PathDisplay.All;
                sender.ObserveGroup(Groups()[0]);
                selection.Pick(walkers[0]);
                foreach (var walker in walkers)
                {
                    sender.SetControlMode(walker, ControlMode.Manual);
                    // Between two orders it stands, also with an enemy near.
                    characterOrders.SetAutoAttack(walker, false);
                }

                yield return Until(() => selection.Selected == walkers[0]);
                int drawnFrames = 0;
                int frameCount = 0;
                var orders = new int[GroupSize];
                // Frames by how many of the walkers' lines were drawn in them.
                var byDrawn = new int[GroupSize + 1];
                void Walk()
                {
                    frameCount++;
                    // A plain loop: nothing allocates in a measured frame.
                    int drawn = 0;
                    for (int i = 0; i < GroupSize; i++)
                    {
                        drawn += lines.TryGet(walkers[i], out _) ? 1 : 0;
                    }

                    byDrawn[drawn]++;
                    drawnFrames += drawn == GroupSize ? 1 : 0;
                    for (int i = 0; i < GroupSize; i++)
                    {
                        if (clock.Tick > orderTicks[i] && !entityManager.IsComponentEnabled<MoveIntent>(walkers[i])
                            && entityManager.GetComponentData<ManualOrder>(walkers[i]).Kind == ManualOrderKind.None
                            && entityManager.GetComponentData<Control>(walkers[i]).Mode == ControlMode.Manual)
                        {
                            orderTicks[i] = clock.Tick;
                            isOut[i] = !isOut[i];
                            sender.OrderMove(walkers[i], isOut[i] ? homes[i] + offsets[i] : homes[i]);
                            orders[i]++;
                        }
                    }
                }

                using (var frames = new RenderedFrames(_game, _camera!, _width, _height, WindowCapacity, WindowTickFrames))
                {
                    yield return MeasureFight(frames, WarmUpFrames, Walk);
                    TestContext.WriteLine($"[Perf] the same with every character's path drawn (All) at {frames.Width}x{frames.Height} pixels, the first group's {GroupSize} warriors watched and walking long orders (all four lines drawn in {drawnFrames} of {frameCount} frames, by lines drawn {string.Join("/", byDrawn)}, orders {string.Join("/", orders)}, {lines.Count} lines at the end), after {WarmUpFrames} frames, {frames.FrameMs.Count} frames: {Steady(frames)}; {frames.MarkerTimes("Pit.PathLines.Sync", name => name == "Pit.PathLines.Sync")}");
                    Assert.That(drawnFrames, Is.GreaterThan(frameCount / 2), "the walkers' lines were drawn in most frames");
                    Check("every character's path", frames, PathsTickFrameP99CeilingMs);
                }

                Time.timeScale = 0f;
                yield return null;
                SavePicture("path-lines-all");
                settings.Paths = PathDisplay.Selected;
                yield return null;
                SavePicture("path-lines-selected");
            }
            finally
            {
                Time.timeScale = 1f;
                settings.Paths = paths;
                foreach (var walker in walkers)
                {
                    characterOrders.SetAutoAttack(walker, true);
                    sender.SetControlMode(walker, ControlMode.Auto);
                }

                sender.ObserveGroup(observed);
                selection.Pick(hero);
            }

            // The selection goes back to the hero; if it fell in the long fight sets, to the first living member of the
            // observed group, and if that group is wiped (Quick start's hero walks alone), to the first living warrior of the
            // test's groups, watched instead: nothing after this set needs the hero itself. A pick is dropped when the
            // character can't be selected after the next tick (the watch not switched back yet), so it is picked again until
            // it is.
            var target = hero == Entity.Null || IsAlive(hero) ? hero : FirstAliveOf(observed);
            if (target == Entity.Null && hero != Entity.Null)
            {
                foreach (var group in Groups())
                {
                    target = FirstAliveOf(group);
                    if (target != Entity.Null)
                    {
                        sender.ObserveGroup(group);
                        break;
                    }
                }
            }

            Assert.That(hero == Entity.Null || target != Entity.Null, Is.True, $"a living character to select after the paths set (the hero {hero} fell, and so did every warrior)");
            if (target != hero)
            {
                TestContext.WriteLine($"[Perf] the hero {hero} fell in the fight sets; the paths set gives the selection to {target}");
            }

            yield return Until(() =>
            {
                if (selection.Selected != target && target != Entity.Null)
                {
                    selection.Pick(target);
                }

                return selection.Selected == target;
            });
        }

        /// <summary>
        /// Prints the fight's frames with every warrior under manual control, the fallen ones raised first, with their effects, and
        /// all kept alive: each has the hand, and each that is hit but the selected one the blinking mark (<see cref="ChangeVitals"/>
        /// hits all of them). Under the fight's ceilings; those and what it had to show are checked at the test's end. The last set, so
        /// that it changes nothing for the others. Everyone is on autobattle after.
        /// </summary>
        private IEnumerator MeasureByHand(IObjectResolver container)
        {
            var entityManager = _game.World.EntityManager;
            var sender = container.Resolve<ISimCommandSender>();
            var clock = container.Resolve<TickClock>();
            var groups = Groups();
            var fallen = _warriors.Where(warrior => !IsAlive(warrior)).ToArray();
            foreach (var warrior in fallen)
            {
                entityManager.AddComponentData(entityManager.CreateEntity(), new ReviveRequest { Character = warrior, Percent = 100 });
            }

            // Nobody else falls meanwhile.
            KeepAlive();
            yield return Wait(() => fallen.All(IsAlive));
            // A fall took them.
            PutEffectsOn(fallen.Where(IsAlive).ToArray());
            KeepAlive();
            try
            {
                Array.ForEach(_warriors, warrior => sender.SetControlMode(warrior, ControlMode.Manual));
                yield return Wait(() => _warriors.All(warrior => entityManager.GetComponentData<Control>(warrior).Mode == ControlMode.Manual));
                yield return _game.NextTick();
                yield return null;
                var members = container.Resolve<GroupPanelView>().Groups.SelectMany(group => group.Members).Where(member => member.gameObject.activeInHierarchy).ToArray();
                Expect("members with the hand", members.Count(member => member.ByHand.enabled), _warriors.Length);
                Array.ForEach(_warriors, warrior => Damage(warrior, HealthChange));
                yield return Wait(() => members.Count(member => member.Attacked.enabled) >= MinAttacked);
                Expect($"marks of attacked members within {StepSeconds} s of a blow at every warrior", members.Count(member => member.Attacked.enabled), MinAttacked);

                int frameCount = 0;
                int measured = 0;
                int fewest = int.MaxValue;
                int blinks = 0;
                Sprite? sprite = null;
                // The measured frames in which the blink turned: most have no tick, so the ceilings don't see them.
                var turned = new List<double>(WindowTickFrames);
                using var frames = new RenderedFrames(_game, _camera!, _width, _height, WindowCapacity, WindowTickFrames);
                yield return MeasureFight(frames, WarmUpFrames, Look);
                Check("every warrior under manual control", frames, TickFrameP99CeilingMs);
                string turns = turned.Count > 0 ? $"average {turned.Average():F2} ms, worst {turned.Max():F2} ms" : "none";
                TestContext.WriteLine($"[Perf] the same with every warrior under manual control at {frames.Width}x{frames.Height} pixels ({fallen.Length} raised before it, at least {fewest} marks of attacked members in a frame, {blinks} turns of the blink, the {turned.Count} measured frames with one: {turns}), after {WarmUpFrames} frames, {frames.FrameMs.Count} frames: {Steady(frames)}");
                Expect("marks of attacked members in every measured frame", fewest, MinAttacked);
                Expect("turns of the blink", blinks, MinBlinks);

                // Plain loops: nothing allocates in a measured frame.
                void Look()
                {
                    if (clock.IsNewTick)
                    {
                        // The frame after a measured tick isn't measured.
                        KeepAlive();
                    }

                    if (++frameCount <= WarmUpFrames)
                    {
                        return;
                    }

                    int shown = 0;
                    Sprite? now = null;
                    for (int i = 0; i < members.Length; i++)
                    {
                        if (members[i].Attacked.enabled)
                        {
                            shown++;
                            now = members[i].Attacked.sprite;
                        }
                    }

                    fewest = Math.Min(fewest, shown);
                    bool isMeasured = frames.FrameMs.Count > measured;
                    measured = frames.FrameMs.Count;
                    if (now == null || now == sprite)
                    {
                        return;
                    }

                    // The first picture seen is no turn.
                    if (sprite != null)
                    {
                        blinks++;
                        if (isMeasured)
                        {
                            turned.Add(frames.FrameMs[^1]);
                        }
                    }

                    sprite = now;
                }
            }
            finally
            {
                Array.ForEach(_warriors, warrior => sender.SetControlMode(warrior, ControlMode.Auto));
            }

            void KeepAlive()
            {
                foreach (var group in groups)
                {
                    _game.RestoreHealth(group, belowPercent: 50);
                }
            }
        }

        /// <summary>Keeps for the test's end that a set showed fewer of something than it had to.</summary>
        private void Expect(string what, int shown, int least)
        {
            if (shown < least)
            {
                _unshown.Add($"{what}: {shown}, not {least} or more");
            }
        }

        /// <summary>
        /// Closes every window and opens them again in the frames they were first opened in, their views taken from the pools,
        /// <see cref="Reopenings"/> times: prints those frames on their own, whether each had a simulation tick, and each
        /// set's median and maximum, with no ceiling (Plan 05 Task 14f).
        /// </summary>
        private IEnumerator MeasureReopening(IObjectResolver container, Entity hero, Entity warrior, List<IWindow> opened)
        {
            var windows = container.Resolve<WindowStack>();
            var sets = new[] { "the hero's inventory", "the warrior's inventory", "the skills, stats and groups windows", "the enhancement window" };
            var frameMs = sets.Select(_ => new List<double>(Reopenings)).ToArray();
            var ticks = new int[sets.Length];
            int width = 0;
            int height = 0;
            for (int round = 0; round < Reopenings; round++)
            {
                opened.ForEach(windows.Close);
                opened.Clear();
                using var open = new RenderedFrames(_game, _camera!, _width, _height, MainCapacity);
                yield return open.Next(false);
                opened.Add(windows.Open(WindowId.Inventory, hero));
                yield return open.Next(true);
                opened.Add(windows.Open(WindowId.Inventory, warrior));
                yield return open.Next(true);
                opened.Add(windows.Open(WindowId.Skills, hero));
                opened.Add(windows.Open(WindowId.Stats, hero));
                opened.Add(windows.Open(WindowId.Groups));
                yield return open.Next(true);
                yield return OpenEnhancement(container, warrior, opened, open.Next(true));
                (width, height) = (open.Width, open.Height);
                var line = new StringBuilder($"[Perf] reopening {round + 1} of {Reopenings}:");
                for (int i = 0; i < sets.Length; i++)
                {
                    frameMs[i].Add(open.FrameMs[i]);
                    ticks[i] += open.IsTickFrame[i] ? 1 : 0;
                    line.Append($" {sets[i]} {open.FrameMs[i]:F2} ms{(open.IsTickFrame[i] ? " (tick)" : string.Empty)};");
                }

                TestContext.WriteLine(line.ToString());
            }

            TestContext.WriteLine($"[Perf] every M1-M3 window closed and opened again {Reopenings} times, their views pooled, at {width}x{height} pixels (median / max, frames with a tick): "
                + string.Join("; ", sets.Select((set, i) => $"{set} {Median(frameMs[i]):F2} / {frameMs[i].Max():F2} ms, {ticks[i]} with a tick")));
        }

        private double Median(List<double> values)
        {
            var sorted = values.OrderBy(value => value).ToArray();
            int middle = sorted.Length / 2;
            return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2.0;
        }

        /// <summary>
        /// Pictures of the enhancement window beside a fighting warrior's inventory, the AI paused: a fresh sword with a scroll,
        /// the same at a risky chance with its warning, the question before a risky attempt, after a success, after a break.
        /// The chances are set for each picture and put back after.
        /// </summary>
        private IEnumerator EnhancementPictures(IObjectResolver container)
        {
            var entityManager = _game.World.EntityManager;
            var warrior = _warriors[1];
            var rulesHolder = Find<EnhancementRules>().Single();
            var rules = entityManager.GetComponentData<EnhancementRules>(rulesHolder);
            var windows = container.Resolve<WindowStack>();
            var dialog = container.Resolve<ConfirmDialog>();
            var opened = new List<IWindow>();
            container.Resolve<Tooltip>().Hide();
            _game.SetDecisions(false);
            try
            {
                PutForEnhancing(warrior);
                opened.Add(windows.Open(WindowId.Inventory, warrior));
                SetChance(rulesHolder, 1000);
                yield return null;
                yield return OpenEnhancement(container, warrior, opened, null);
                yield return null;
                var view = container.Resolve<Canvas>().GetComponentInChildren<EnhancementView>();
                SavePicture("14-beside-inventory");

                SetChance(rulesHolder, 400);
                yield return null;
                yield return null;
                Assert.That(view.Failure.text, Does.Contain("breaks"), "the warning");
                SavePicture("14-risky");

                view.EnhanceButton.onClick.Invoke();
                yield return null;
                Assert.That(dialog.IsOpen, Is.True, "the question");
                SavePicture("14-question");

                SetChance(rulesHolder, 1000);
                dialog.YesButton.onClick.Invoke();
                yield return Until(() => view.Result.text == "Enhanced to +1.");
                yield return null;
                SavePicture("14-success");

                SetChance(rulesHolder, 1);
                yield return null;
                view.EnhanceButton.onClick.Invoke();
                yield return null;
                dialog.YesButton.onClick.Invoke();
                yield return Until(() => view.Result.text.StartsWith("The item broke", StringComparison.Ordinal));
                yield return null;
                SavePicture("14-broken");
            }
            finally
            {
                dialog.TryCancel();
                opened.ForEach(windows.Close);
                entityManager.SetComponentData(rulesHolder, rules);
                _game.SetDecisions(true);
            }
        }

        /// <summary>Opens the character's enhancement window with its bag's weapon scroll chosen and drags its sword in; <paramref name="frame"/> is the frame to wait, null for one plain frame.</summary>
        private IEnumerator OpenEnhancement(IObjectResolver container, Entity character, List<IWindow> opened, IEnumerator? frame)
        {
            var bag = new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory };
            container.Resolve<EnhancementChoice>().SetScroll(new DragPayload(character, bag, 1, new ContentId("weapon_scroll"), Entity.Null));
            opened.Add(container.Resolve<WindowStack>().Open(WindowId.Enhancement, character));
            yield return frame;
            var canvas = container.Resolve<Canvas>();
            var inventory = canvas.GetComponentsInChildren<InventoryView>().Single(view => view.Bag[0].Item.Id == new ContentId("iron_sword") && view.Bag[1].Item.Id == new ContentId("weapon_scroll"));
            var from = inventory.Bag[0].Slot.gameObject;
            var to = canvas.GetComponentInChildren<EnhancementView>().ItemSlot.Slot.gameObject;
            ExecuteEvents.Execute(from, new PointerEventData(EventSystem.current) { eligibleForClick = true }, ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(to, new PointerEventData(EventSystem.current), ExecuteEvents.dropHandler);
            ExecuteEvents.Execute(from, new PointerEventData(EventSystem.current) { pointerCurrentRaycast = new RaycastResult { gameObject = to } }, ExecuteEvents.endDragHandler);
        }

        /// <summary>The first page of the character's bar: its own slots kept, the empty ones given consumables.</summary>
        private void FillBarPage(Entity character)
        {
            var slots = _game.World.EntityManager.GetBuffer<SkillBarSlot>(character);
            for (int i = 0; i < 10; i++)
            {
                if (slots[i].SkillId.IsNone && slots[i].ItemId.IsNone)
                {
                    slots[i] = new SkillBarSlot { ItemId = new ContentId(BarItems[i % BarItems.Length]) };
                }
            }
        }

        /// <summary>A fresh sword and the three kinds of scroll in the first bag slots of a warrior (hired for the test, so nothing is put back).</summary>
        private void PutForEnhancing(Entity warrior)
        {
            var bag = _game.World.EntityManager.GetBuffer<InventorySlot>(warrior);
            bag[0] = new InventorySlot { ItemId = new ContentId("iron_sword"), Count = 1 };
            bag[1] = new InventorySlot { ItemId = new ContentId("weapon_scroll"), Count = 5 };
            bag[2] = new InventorySlot { ItemId = new ContentId("stable_weapon_scroll"), Count = 2 };
            bag[3] = new InventorySlot { ItemId = new ContentId("armor_scroll"), Count = 1 };
        }

        private void SetChance(Entity rulesHolder, int permille)
        {
            var rules = new EnhancementRules();
            for (int level = 0; level < 10; level++)
            {
                rules.SuccessChancePermille.Add(permille);
            }

            _game.World.EntityManager.SetComponentData(rulesHolder, rules);
        }

        /// <summary>Hires the warriors, for gold it adds, switches them to autobattle and groups them in the hub, while time runs.</summary>
        private IEnumerator CreateGroups()
        {
            var sender = _game.Container.Resolve<ISimCommandSender>();
            _previousLimit = Get<ActiveCharacterLimit>().Value;
            _previousWallet = Get<PlayerWallet>();
            var display = _game.Container.Resolve<GameSettings>();
            _showedDamage = display.ShowDamageNumbers;
            _showedHeal = display.ShowHealNumbers;
            _groupsBefore = Find<Group>();
            _charactersBefore = Find<Character>();
            // The numbers of the health this test changes would be measured too.
            display.ShowDamageNumbers = false;
            display.ShowHealNumbers = false;
            Set(new ActiveCharacterLimit { Value = GroupCount * GroupSize + 1 });
            var wallet = _previousWallet;
            wallet.Gold = long.MaxValue / 2;
            Set(wallet);
            for (int i = 0; i < GroupCount * GroupSize; i++)
            {
                sender.Hire($"Warrior {i + 1}", new ContentId("warrior"));
            }

            yield return Until(() => Hired().Length == GroupCount * GroupSize);
            var hired = Hired();
            _warriors = hired;
            foreach (var warrior in hired)
            {
                // A hire starts under manual control; these are measured in a fight of their own.
                sender.SetControlMode(warrior, ControlMode.Auto);
            }

            for (int i = 0; i < GroupCount; i++)
            {
                sender.CreateGroup(hired.Skip(i * GroupSize).Take(GroupSize).ToArray(), GroupTargetMode.Defend, i == 0 ? "The long and winding name" : "");
            }

            yield return Until(() => Groups().Length == GroupCount);
            Assert.That(
                _warriors.Select(warrior => _game.World.EntityManager.GetComponentData<Control>(warrior).Mode),
                Has.All.EqualTo(ControlMode.Auto),
                "the measured fight is of characters that fight by themselves");
        }

        private IEnumerator SendGroups(ContentId location)
        {
            var sender = _game.Container.Resolve<ISimCommandSender>();
            var groups = Groups();
            foreach (var group in groups)
            {
                sender.SendGroup(group, location);
            }

            var entityManager = _game.World.EntityManager;
            yield return Until(() => groups.All(group => entityManager.GetComponentData<Group>(group).Location != Entity.Null));
        }

        /// <summary>The warriors have every shipped effect from now on, one of them more than the panel shows icons for.</summary>
        private void PutEffectsOn(IReadOnlyList<Entity> warriors)
        {
            foreach (var warrior in warriors)
            {
                var effects = _game.World.EntityManager.GetBuffer<ActiveEffect>(warrior);
                int count = warrior == _warriors[GroupSize] ? CrowdedEffects : EffectKeys.Length;
                for (int i = 0; i < count; i++)
                {
                    string key = EffectKeys[i % EffectKeys.Length];
                    effects.Add(new ActiveEffect { EffectId = new ContentId(key), RemainingTicks = EffectTicks, Level = 1, PowerPercent = 100, HitDamage = key == "poison" ? PoisonHit * StatRules.Point : 0 });
                }
            }
        }

        /// <summary>Something of everything the panel shows: a hurt member, a dead one, a group in combat.</summary>
        private IEnumerator PrepareForPicture(GroupPanelView panel)
        {
            var entityManager = _game.World.EntityManager;
            var members = entityManager.GetBuffer<GroupMemberEntry>(Groups()[0], true);
            var hurt = members[0].Character;
            var dead = members[1].Character;
            _game.SetDecisions(false);
            try
            {
                entityManager.SetComponentData(Find<EnemyTarget>()[0], new EnemyTarget { Value = hurt });
                Damage(hurt, 60);
                Damage(dead, 100000);
                yield return Until(() => EntryOf(panel, dead).Drawn.IsDead);
            }
            finally
            {
                _game.SetDecisions(true);
            }
        }

        private MemberEntryView EntryOf(GroupPanelView panel, Entity character)
        {
            return panel.Groups.SelectMany(group => group.Members).Single(member => member.gameObject.activeInHierarchy && member.Drawn.Character == character);
        }

        private void Damage(Entity target, int amount)
        {
            var request = _game.World.EntityManager.CreateEntity();
            _game.World.EntityManager.AddComponentData(request, new DamageRequest { Target = target, Amount = amount * StatRules.Point });
        }

        /// <summary>The canvas gets the test's screen size and is drawn by the camera, over everything else in the picture.</summary>
        private void ShowOnCamera(IObjectResolver container)
        {
            _camera = container.Resolve<PresentationScene>().Camera;
            _screen = new CameraScreen(_camera, container.Resolve<Canvas>(), container.Resolve<CanvasScaler>(), _width, _height);
            _screen.Show(container.Resolve<UiScale>().ScaleFor(_height));
            // The test asks for every picture; enabled, a camera with a target would draw one more each frame.
            _camera.enabled = false;
        }

        private void RestoreScreen()
        {
            if (_screen == null)
            {
                return;
            }

            _game.Container.Resolve<Tooltip>().Hide();
            _screen.Dispose();
            _screen = null;
            _camera!.enabled = true;
            _camera.ResetAspect();
        }

        /// <summary>Saves what the player sees.</summary>
        private IEnumerator Picture(IObjectResolver container)
        {
            Time.timeScale = 0f;
            var hovered = container.Resolve<GroupPanelView>().Groups[1].Members[0];
            ExecuteEvents.Execute(hovered.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return null;
            SavePicture("group-panel");
            ExecuteEvents.Execute(hovered.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            var icon = container.Resolve<GroupPanelView>().Groups[2].EffectRows[1].Icons[2];
            ExecuteEvents.Execute(icon.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return null;
            SavePicture("group-panel-effect");
        }

        /// <summary>The pool view, the create view with some chosen, the settings of a group with a hurt and a dead member, the locations for one in the hub, and the groups window closed again.</summary>
        private IEnumerator WindowPictures(IObjectResolver container)
        {
            container.Resolve<Tooltip>().Hide();
            var windows = container.Resolve<WindowStack>();
            var window = windows.Open(WindowId.Groups);
            try
            {
                yield return null;
                yield return null;
                SavePicture("groups-window-pool");

                var view = container.Resolve<Canvas>().GetComponentInChildren<GroupsWindowView>();
                view.AddTile.Control.onClick.Invoke();
                yield return null;
                foreach (int row in new[] { 4, 0, 2 })
                {
                    view.Create.Candidates.Rows[row].Control.onClick.Invoke();
                }

                yield return Type(view.Create.Name.Field, "qwe");
                SavePicture("groups-window-create");

                var groups = Groups();
                yield return OpenSettings(view, groups[0]);
                yield return Type(view.Settings.Name.Field, "qwe");
                SavePicture("groups-window-settings");
                // Typed back, so nothing is renamed.
                view.Settings.Name.Field.text = view.Settings.Name.Hint.text;
                EventSystem.current.SetSelectedGameObject(null);

                yield return OpenSettings(view, groups.Single(group => _game.World.EntityManager.GetComponentData<Group>(group).Location == Entity.Null));
                view.Settings.SendButton.onClick.Invoke();
                yield return null;
                yield return null;
                SavePicture("groups-window-locations");
            }
            finally
            {
                windows.Close(window);
            }
        }

        /// <summary>The field has the keyboard, with the caret after the text.</summary>
        private IEnumerator Type(TMP_InputField field, string text)
        {
            // Always shown.
            field.caretBlinkRate = 0f;
            EventSystem.current.SetSelectedGameObject(field.gameObject);
            yield return null;
            yield return null;
            field.text = text;
            field.MoveTextEnd(false);
            yield return null;
            yield return null;
        }

        private IEnumerator OpenSettings(GroupsWindowView view, Entity group)
        {
            ClickTile(view, group);
            yield return null;
            yield return null;
        }

        private void ClickTile(GroupsWindowView view, Entity group)
        {
            view.Tiles.Single(tile => tile.Group == group).Control.onClick.Invoke();
        }

        /// <summary>A pool and a group in the hub for the groups window's pictures, with room for more in a group.</summary>
        private IEnumerator HireRecruits()
        {
            int before = Hired().Length;
            Set(new ActiveCharacterLimit { Value = GroupCount * GroupSize + 1 + RecruitCount });
            var sender = _game.Container.Resolve<ISimCommandSender>();
            for (int i = 0; i < RecruitCount; i++)
            {
                sender.Hire(i == 3 ? "A recruit with a very long name" : $"Recruit {i + 1}", new ContentId("warrior"));
            }

            yield return Until(() => Hired().Length == before + RecruitCount);
            var pool = Hired().Where(recruit => _game.World.EntityManager.GetComponentData<GroupMember>(recruit).Group == Entity.Null);
            sender.CreateGroup(pool.Take(3).ToArray(), GroupTargetMode.Spread, "");
            yield return Until(() => Groups().Length == GroupCount + 1);
            yield return null;
        }

        private void SavePicture(string name)
        {
            var image = new Texture2D(_width, _height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                _game.Render(_camera!, _screen!.Texture);
                RenderTexture.active = _screen.Texture;
                image.ReadPixels(new Rect(0, 0, _width, _height), 0, 0);
                image.Apply();
                _game.Save(image, $"{name}-{_width}x{_height}.png");
            }
            finally
            {
                RenderTexture.active = active;
                Object.Destroy(image);
            }
        }

        private Entity[] Hired()
        {
            return Find<Character>().Except(_charactersBefore!).ToArray();
        }

        private Entity[] Groups()
        {
            return Find<Group>().Except(_groupsBefore).ToArray();
        }

        /// <summary>
        /// Every warrior loses some health and mana, or gets them back, in the next tick; but nothing takes mana by a
        /// request, so that loss is written at once.
        /// </summary>
        private void ChangeVitals(bool isLost)
        {
            var entityManager = _game.World.EntityManager;
            foreach (var warrior in _warriors)
            {
                if (isLost)
                {
                    Damage(warrior, HealthChange);
                    TakeMana(warrior);
                }
                else
                {
                    var request = entityManager.CreateEntity();
                    entityManager.AddComponentData(request, new HealRequest { Target = warrior, Amount = (HealthChange + PoisonHeal) * StatRules.Point });
                    var restore = entityManager.CreateEntity();
                    entityManager.AddComponentData(restore, new RestoreManaRequest { Target = warrior, Amount = ManaChange + SkillMana });
                }
            }
        }

        private void TakeMana(Entity warrior)
        {
            var entityManager = _game.World.EntityManager;
            // A fallen one has none.
            if (entityManager.HasComponent<Mana>(warrior))
            {
                var mana = entityManager.GetComponentData<Mana>(warrior);
                mana.Current = math.max(0, mana.Current - ManaChange);
                entityManager.SetComponentData(warrior, mana);
            }
        }

        /// <summary>The first member of the group, in its order, that is alive; Entity.Null when none is.</summary>
        private Entity FirstAliveOf(Entity group)
        {
            var entityManager = _game.World.EntityManager;
            foreach (var member in entityManager.GetBuffer<GroupMemberEntry>(group, isReadOnly: true))
            {
                if (IsAlive(member.Character))
                {
                    return member.Character;
                }
            }

            return Entity.Null;
        }

        private bool IsAlive(Entity character)
        {
            var entityManager = _game.World.EntityManager;
            return entityManager.Exists(character)
                && !(entityManager.HasComponent<Fallen>(character) && entityManager.IsComponentEnabled<Fallen>(character))
                && !(entityManager.HasComponent<Dead>(character) && entityManager.IsComponentEnabled<Dead>(character));
        }

        private bool AreEnemiesHome()
        {
            var entityManager = _game.World.EntityManager;
            return Find<EnemyTarget>().All(enemy => math.distance(entityManager.GetComponentData<LocalTransform>(enemy).Position.xy, entityManager.GetComponentData<HomePosition>(enemy).Value) <= HomeDistance);
        }

        private IEnumerator Until(Func<bool> isDone)
        {
            yield return Wait(isDone);
            Assert.That(isDone(), Is.True, $"the simulation did it within {StepSeconds} s");
        }

        private IEnumerator Wait(Func<bool> isDone)
        {
            float deadline = Time.realtimeSinceStartup + StepSeconds;
            while (!isDone() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
        }

        private Entity[] Find<T>() where T : unmanaged, IComponentData
        {
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var found = query.ToEntityArray(Allocator.Temp);
            return found.ToArray();
        }

        private T Get<T>() where T : unmanaged, IComponentData
        {
            return _game.World.EntityManager.GetComponentData<T>(Find<T>().Single());
        }

        private void Set<T>(T value) where T : unmanaged, IComponentData
        {
            _game.World.EntityManager.SetComponentData(Find<T>().Single(), value);
        }
    }
}
