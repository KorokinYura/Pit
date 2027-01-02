using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What drawing the outpost, the fields and the old forest costs: the worst frame of the switch into one from the village, then a short set of
    /// frames with the group at its entry, the AI on, the camera at MaxZoom. Once entered for the first time in its world, whose
    /// tick makes the enemies, the switch's worst frame under a ceiling, and once on a return after it froze, whose tick thaws them,
    /// only printed. And a fight in the fields' wheat, with the most of it on the screen, and one on the forest's fullest screen, with
    /// the blend of their ground (the wheat's soil, the moss) and without it in turn, under <see cref="BigFieldTests.FrameCeilingMs"/>. Run it through tools/run-editmode-tests.ps1 -Platform PlayMode; the tear-down recalls the group.
    /// </summary>
    [Category("Performance")]
    [TestFixture(640, 480)]
    [TestFixture(1920, 1080)]
    public sealed class LocationFramesTests
    {
        private const string OutpostKey = "outpost";
        private const string FieldsKey = "fields";
        private const string ForestKey = "old_forest";
        private const string Boar = "boar";
        private const string Wolf = "wolf";
        private const string Wheat = "wheat_tile";
        private const string WheatSoil = "wheat_soil_tile";
        private const string Moss = "moss_tile";
        // What comes at the group in a fight, so that several are on the screen for the whole set.
        private const int Attackers = 8;
        private const float AttackersAround = 4f;
        private const int FightWarmUpFrames = 120;
        // The most frames each of the fight's two sets measures, as BigFieldTests' main set.
        private const int FightCapacity = 14000;
        // The measured frames of a turn with the ground's blend, then of one without it, and the frames before them, in which the change is drawn.
        private const int TurnFrames = 90;
        private const int TurnSettleFrames = 10;
        private const float WaitSeconds = 30f;
        // As GameScenes enters a location: a quarter of the wait for the shipped delay.
        private const float FreezeTimeScale = 4f;
        // The most frames a switch set measures, and the frames after the fade it still does, as BigFieldTests.
        private const int SwitchCapacity = 3000;
        private const int SwitchFrames = 10;
        private const int SettleFrames = 60;
        // The switch's worst frame at a first entry: about 1.5 times the worst measured of any entry (measurements.md).
        private const double OutpostEntryFrameCeilingMs = 70.0;
        private const double FieldsEntryFrameCeilingMs = 100.0;
        private const double ForestEntryFrameCeilingMs = 75.0;
        // The set after the switch, a short one: no ceiling hangs on it.
        private const int TickFrames = 100;

        private readonly GameScenes _game = new GameScenes();
        private readonly SceneTrips _scenes;
        private readonly int _width;
        private readonly int _height;
        private float _timeScale;
        private Camera? _camera;
        private Entity _group;
        private float? _zoomBefore;
        private WindChoice? _windBefore;
        private readonly List<Entity> _attackers = new List<Entity>();
        // Puts back what the fight changed in the world; null when nothing.
        private Action? _restore;

        public LocationFramesTests(int width, int height)
        {
            _scenes = new SceneTrips(_game);
            _width = width;
            _height = height;
        }

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            _restore?.Invoke();
            _restore = null;
            foreach (var attacker in _attackers)
            {
                _game.World.EntityManager.DestroyEntity(attacker);
            }

            _attackers.Clear();
            yield return _scenes.BackToSlotOne();
            if (_group != Entity.Null)
            {
                var watched = _game.Container.Resolve<WatchedLocation>();
                _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
                _group = Entity.Null;
                yield return Until(() => watched.IsHub, "the group is recalled");
            }

            Time.timeScale = _timeScale;
            if (_windBefore is { } wind)
            {
                _game.SetWind(wind);
                _windBefore = null;
            }

            if (_zoomBefore is { } zoom)
            {
                _game.SetZoom(zoom);
                _zoomBefore = null;
            }

            if (_camera != null)
            {
                _camera.ResetAspect();
            }

            _camera = null;
        }

        /// <summary>A world of its own: play mode keeps one for the whole run, and an earlier test may have entered the location in it.</summary>
        [UnityTest]
        public IEnumerator FirstEntryAndItsFrames_SwitchUnderCeiling([Values(OutpostKey, FieldsKey, ForestKey)] string location)
        {
            yield return StartInVillage();
            // Of the world that goes now.
            _group = Entity.Null;
            _scenes.Begin();
            yield return _scenes.Leave();
            _scenes.App.Resolve<GameFlow>().Continue(1);
            yield return _scenes.UntilInGame();
            var watched = _game.Container.Resolve<WatchedLocation>();
            // The load asks for the group as a player does: the next tick watches it.
            yield return Until(() => watched.Group != Entity.Null, "the loaded group is watched");
            _group = watched.Group;
            Assert.That(IsFrozen(location, out uint frozenTick), Is.True, "it is frozen before its first entry");
            Assert.That(frozenTick, Is.Zero, "since the world began: nobody was there");
            yield return Measure(location, "its first entry, frozen since the world began", EntryCeilingOf(location));
        }

        [UnityTest]
        public IEnumerator ReturnAndItsFrames_Printed([Values(OutpostKey, FieldsKey, ForestKey)] string location)
        {
            yield return StartInVillage();
            yield return Enter(location);
            _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
            yield return Until(() => _game.Container.Resolve<WatchedLocation>().IsHub, "the group is recalled");
            yield return WaitForTheFreeze(location);
            Assert.That(IsFrozen(location, out uint frozenTick) && frozenTick > 0, Is.True, "it was entered before");
            yield return Measure(location, "a return, frozen after the delay", null);
        }

        /// <summary>Where the screen holds the most wheat, whose soil is a blend tilemap of its own.</summary>
        [UnityTest]
        public IEnumerator Fields_FightInTheWheat_FrameUnderCeiling()
        {
            yield return Fight(FieldsKey, Boar, WheatSoil, "cells of wheat", offsets =>
            {
                var wheat = WheatCells();
                int CountOver(int2 middle) => offsets.Count(offset => wheat.Contains(middle + offset));
                int most = wheat.Max(CountOver);
                return (wheat.First(cell => CountOver(cell) == most), CountOver);
            });
        }

        /// <summary>Where the screen shows the most trees, decor and props past the map (<see cref="BorderScenery.FullestCell"/>), on the forest's moss.</summary>
        [UnityTest]
        public IEnumerator OldForest_FightOnTheFullestScreen_FrameUnderCeiling()
        {
            yield return Fight(ForestKey, Wolf, Moss, "wall, decor and edge sprites", offsets =>
            {
                var drawn = _game.Container.Resolve<MapView>().Instance!;
                var border = new BorderScenery(drawn, _game.Outline(), _game.Container.Resolve<WatchedLocation>().Size, _game.Tufts());
                int CountOver(int2 middle)
                {
                    var count = border.CountOver(middle, offsets);
                    return count.Walls + count.Decor + count.EdgeProps;
                }

                return (border.FullestCell(offsets), CountOver);
            });
        }

        /// <summary>
        /// The group, too sturdy to die, stands on a location's fullest screen, among sturdy enemies of its own that go for it, besides
        /// the zones' ones. Nobody decides anything until the camera and the grass are still. One ground's blend, a tilemap of its
        /// own, is drawn and hidden in turn: the difference is what it costs. The frames with it, as played, are under the ceiling.
        /// </summary>
        /// <param name="ground">The ground tile whose blend is hidden in turn.</param>
        /// <param name="what">What the fullest screen is full of, for the printed line.</param>
        /// <param name="findFullest">From the cells on the screen, as offsets from its middle one: the middle of the fullest screen, and how much of it the screen over a cell holds.</param>
        private IEnumerator Fight(string location, string enemy, string ground, string what, Func<List<int2>, (int2 Middle, Func<int2, int> CountOver)> findFullest)
        {
            yield return StartInVillage();
            _restore = _game.MakeEnemiesAggressive();
            yield return Enter(location);
            _restore += () => _game.SetDecisions(true);
            _game.SetDecisions(false);
            LookFromAfar();
            yield return _game.FadeEnd();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var rig = container.Resolve<CameraRig>();
            var view = new MapScreen(container.Resolve<PresentationScene>(), container.Resolve<PresentationConfig>(), container.Resolve<IsoProjection>(), rig);
            using var with = new RenderedFrames(_game, _camera!, _width, _height, FightCapacity);
            using var without = new RenderedFrames(_game, _camera!, _width, _height, FightCapacity);
            yield return view.Settle(() => with.Next(false));
            var offsets = view.CellOffsets();
            var grid = _game.NavGrid(_game.FindLocation(watched.Index));
            var (middle, countOver) = findFullest(offsets);
            int most = countOver(middle);
            Assert.That(grid.TryFindWalkableCellNear(middle, out var place), Is.True, "a walkable cell on the fullest screen");
            var members = Members(watched.Index);
            Assert.That(members, Is.Not.Empty, "precondition: the group is there");
            _restore += _game.MakeGroupSturdy(_group);
            foreach (var member in members)
            {
                _game.Stand(member, grid.ToWorld(place));
            }

            rig.Follow();
            yield return view.Settle(() => with.Next(false));
            yield return _game.SettleMeadows();
            for (int i = 0; i < Attackers; i++)
            {
                math.sincos(2f * math.PI * i / Attackers, out float sine, out float cosine);
                Assert.That(grid.TryFindWalkableCellNear(place + (int2)math.round(AttackersAround * new float2(cosine, sine)), out var home), Is.True, $"a walkable cell for a {enemy}");
                _attackers.Add(_game.SpawnSturdyEnemy(IndexOf(enemy), watched.Index, grid.ToWorld(home)));
            }

            _game.RestoreHealth(_group);
            _game.SetDecisions(true);
            var blend = BlendLayer(ground);
            blend.TryGetComponent<TilemapRenderer>(out var blendRenderer);
            int blendTiles = offsets.Count(offset => blend.HasTile(new Vector3Int(view.MiddleCell.x + offset.x, view.MiddleCell.y + offset.y, 0)));
            Assert.That(blendTiles, Is.Positive, $"precondition: the blend of {ground} is on the screen");
            with.CountFights(watched.Index);
            without.CountFights(watched.Index);
            bool isShown = true;
            int turn = 0;
            for (int frame = 0; frame < FightWarmUpFrames || with.NeedsTickFrames() || without.NeedsTickFrames(); frame++)
            {
                if (turn == TurnSettleFrames + TurnFrames)
                {
                    // Left hidden by a failure it goes with the map, which the tear-down's recall destroys.
                    isShown = !isShown;
                    blendRenderer.enabled = isShown;
                    turn = 0;
                }

                yield return (isShown ? with : without).Next(frame >= FightWarmUpFrames && turn >= TurnSettleFrames);
                turn++;
            }

            blendRenderer.enabled = true;
            int onScreen = countOver(view.MiddleCell);
            TestContext.WriteLine($"[Perf] a fight in {location} by {place}, rendered at {with.Width}x{with.Height} pixels, zoomed out to {rig.CurrentZoom} (MaxZoom): {onScreen} {what} on the screen's {offsets.Count} cells (most anywhere {most}), {blendTiles} tiles of the blend of {ground}, {container.Resolve<UnitViews>().Visible.Count} unit views; with the blend, in turn with the frames below, {with.FrameMs.Count} frames: {Costs(with)}");
            TestContext.WriteLine($"[Perf] and without the blend {without.FrameMs.Count} frames: {Costs(without)}");
            double tickAverage = with.TickFrameMs().Average();
            TestContext.WriteLine($"[Perf] the blend of {ground} takes {tickAverage - without.TickFrameMs().Average():F2} ms of a tick frame, {with.OtherFrameMs().Average() - without.OtherFrameMs().Average():F2} ms of another, {with.RenderReadings.Average - without.RenderReadings.Average:F2} ms of the camera render");
            Assert.That(Members(watched.Index), Is.EquivalentTo(members), "the group lives");
            with.AssertFought(overShare: 0.5);
            without.AssertFought(overShare: 0.5);
            Assert.That(onScreen, Is.GreaterThan(most / 2), "the fight stayed on the full screen");
            Assert.That(tickAverage, Is.LessThan(BigFieldTests.FrameCeilingMs), "the average of the tick frames");
        }

        private double EntryCeilingOf(string location) => location switch
        {
            OutpostKey => OutpostEntryFrameCeilingMs,
            FieldsKey => FieldsEntryFrameCeilingMs,
            _ => ForestEntryFrameCeilingMs,
        };

        private string Costs(RenderedFrames frames)
        {
            return $"{frames.TickSplit()}; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note}; {frames.MarkerTimes("TilemapRenderer.Render", name => name == "TilemapRenderer.Render")}; {frames.MarkerTimes(RenderedFrames.ScratchMemory, name => name == RenderedFrames.ScratchMemory)}; {frames.Counters()}";
        }

        /// <summary>The blend tilemap that <see cref="GroundBlend"/> made for a ground on the drawn map.</summary>
        private Tilemap BlendLayer(string ground)
        {
            var layer = _game.Container.Resolve<MapView>().Instance!.transform.Find("Blend " + ground);
            Assert.That(layer, Is.Not.Null, $"the drawn map blends {ground}");
            return layer.GetComponent<Tilemap>();
        }

        private HashSet<int2> WheatCells()
        {
            var decor = _game.PaintedMap().Decor;
            var cells = new HashSet<int2>();
            foreach (var cell in decor.cellBounds.allPositionsWithin)
            {
                var tile = decor.GetTile(cell);
                if (tile != null && tile.name == Wheat)
                {
                    cells.Add(new int2(cell.x, cell.y));
                }
            }

            Assert.That(cells, Is.Not.Empty, "the fields have wheat");
            return cells;
        }

        private List<Entity> Members(int locationIndex)
        {
            var entities = _game.World.EntityManager;
            return _game.Living(locationIndex).Where(unit => entities.HasComponent<GroupMember>(unit) && entities.GetComponentData<GroupMember>(unit).Group == _group).ToList();
        }

        private int IndexOf(string enemy)
        {
            // Owned by the world and disposed with it.
            var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            return query.GetSingleton<ContentDatabase>().Blob.Value.FindEnemy(new ContentId(enemy));
        }

        /// <summary>The village's group in a location.</summary>
        private IEnumerator Enter(string location)
        {
            var watched = _game.Container.Resolve<WatchedLocation>();
            _game.Container.Resolve<ISimCommandSender>().SendGroup(_group, new ContentId(location));
            yield return Until(() => watched.IsLocation && watched.Id == new ContentId(location), $"the group is in {location}");
        }

        /// <summary>The group in the village, the game loaded and running at its own pace.</summary>
        private IEnumerator StartInVillage()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            Time.timeScale = 1f;
            var watched = _game.Container.Resolve<WatchedLocation>();
            _group = watched.Group;
            _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
            yield return Until(() => watched.IsHub, "the group is recalled");
        }

        /// <summary>Sped up: at the game's own pace the delay alone takes as long as a wait may. After a failure the tear-down puts the scale back.</summary>
        private IEnumerator WaitForTheFreeze(string location)
        {
            Time.timeScale = FreezeTimeScale;
            yield return Until(() => IsFrozen(location, out _), "it freezes after the delay");
            Time.timeScale = 1f;
        }

        private bool IsFrozen(string key, out uint frozenTick)
        {
            var entities = _game.World.EntityManager;
            using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var locations = query.ToEntityArray(Allocator.Temp);
            var asked = locations.Single(location => entities.GetComponentData<Location>(location).DefinitionId == new ContentId(key));
            frozenTick = entities.GetComponentData<LocationRest>(asked).FrozenTick;
            return entities.IsComponentEnabled<Frozen>(asked);
        }

        /// <summary>At MaxZoom with the test's aspect and a light wind; the tear-down puts them back.</summary>
        private void LookFromAfar()
        {
            _windBefore = _game.SetWind(WindChoice.Light);
            _zoomBefore = _game.SetZoom(_game.Container.Resolve<PresentationConfig>().MaxZoom);
            _camera = _game.Container.Resolve<PresentationScene>().Camera;
            _camera.aspect = (float)_width / _height;
        }

        /// <summary>The switch from the village into the frozen location and the frames after it.</summary>
        /// <param name="switchCeilingMs">What the switch's worst frame stays under, or null for one only printed.</param>
        private IEnumerator Measure(string location, string visit, double? switchCeilingMs)
        {
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var sender = container.Resolve<ISimCommandSender>();
            var target = new ContentId(location);
            LookFromAfar();
            yield return _game.FadeEnd();

            using var entry = new RenderedFrames(_game, _camera!, _width, _height, SwitchCapacity);
            using var frames = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: TickFrames);
            yield return Settle(entry);
            sender.SendGroup(_group, target);
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            var fade = container.Resolve<SwitchFade>();
            while ((!watched.IsLocation || fade.IsRunning) && Time.realtimeSinceStartup < deadline)
            {
                yield return entry.Next(true);
            }

            for (int frame = 0; frame < SwitchFrames; frame++)
            {
                yield return entry.Next(true);
            }

            Assert.That(watched.IsLocation && watched.Id == target, Is.True, $"the group is in {location}");

            yield return Settle(frames);
            while (frames.NeedsTickFrames())
            {
                yield return frames.Next(true);
            }

            int people = container.Resolve<NpcViews>().Visible.Count;
            if (location == OutpostKey)
            {
                Assert.That(people, Is.Positive, "its people are drawn");
            }

            TestContext.WriteLine($"[Perf] {location}, {visit}, rendered at {frames.Width}x{frames.Height} pixels, zoomed out to {container.Resolve<CameraRig>().CurrentZoom} (MaxZoom), the group at the entry with the AI on, {people} people and {container.Resolve<UnitViews>().Visible.Count} unit views: the switch into it from the village, worst of the {entry.FrameMs.Count} frames from the send to {SwitchFrames} frames after the fade {entry.FrameMs.Max():F2} ms ({entry.WorstFrameMarkers("Instantiate", "Pit.FieldCurtain.TakePicture", "Pit.MapSurroundings.Draw", "Pit.TuftMesh.Draw", "Pit.FlatDecor.Draw", "Pit.MeadowStrips.Draw", "Pit.MeadowStrips.Build", "Pit.WaterSurface.Draw", "Pit.GroundTiles.Read", "Pit.GroundBlend.Draw", "Pit.GroundTiles.Write", "Pit.PropIndex.Build")}; {entry.WorstFrameSplit()}); then {frames.FrameMs.Count} frames: {frames.TickSplit()}; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note}; {frames.Counters()}");
            if (switchCeilingMs is { } ceiling)
            {
                Assert.That(entry.FrameMs.Max(), Is.LessThan(ceiling), "the worst frame of the switch");
            }
        }

        /// <summary>Unmeasured frames, until what was drawn anew is still.</summary>
        private IEnumerator Settle(RenderedFrames frames)
        {
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return frames.Next(false);
            }
        }

        private IEnumerator Until(Func<bool> isDone, string what)
        {
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (!isDone() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isDone(), Is.True, what);
        }
    }
}
