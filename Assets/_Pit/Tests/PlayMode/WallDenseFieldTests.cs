using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using Random = Unity.Mathematics.Random;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The drawing worst case of the shipped field: 250 units walking on screen among its walls and props, in a rendered
    /// play mode run. Walls and decor sort every tile as a sprite (Individual mode); the camera is zoomed out to MaxZoom
    /// and panned (as a player can) over a fixed cell, so that times compare from one map to the next, whose screen, all of it on
    /// the map, shows nearly the most wall and decor tiles of the 200×200 field (<see cref="ManyProps"/> checks it), and the units
    /// it spawns and their walk targets are cells on screen (short paths: the frame measures drawing, not long searches,
    /// which <c>StressTests.BigField_PathSearchesPerTick_Printed</c> measures; since Large maps Task 11). Run it through
    /// tools/run-editmode-tests.ps1 -Platform PlayMode (it renders, and keeps the real save untouched). Play mode, and so
    /// the world and the loaded scenes, last the whole run, and the order of the fixtures is not guaranteed (Unity's NUnit
    /// takes [Order] on methods only): it starts the game itself whatever ran before (Quick start), and its tear-down gives
    /// the world back as it found it (decisions on, the units it spawned gone, no walk orders left, the camera following
    /// again at the zoom it had, its aspect the screen's), so <see cref="SliceSmokeTests"/> may run before or after it. It
    /// runs at two screen sizes, the batchmode screen's 640×480 and 1920×1080 (16:9): the camera's aspect is set to the size's before the screen is
    /// chosen, so the wider screen shows, picks and fills more cells. After the warm-up it measures frames until
    /// <see cref="RenderedFrames.TickFrames"/> of them hold a simulation tick and asserts on those (their average and p99).
    /// The humanoid case (New look Task 13) fills the same screen with <see cref="MaxLayeredCharactersOnScreen"/> characters
    /// drawing every layer a character can show at once (body, six gear sheets with the cloak's two, hair and beard) and
    /// bandits (one sprite each) for the rest instead of rats.
    /// Two more cases have that crowd, walking and with a brawl in it, on the field's fullest screen with the forest past its
    /// border, printed without a ceiling and without the details below.
    /// The brawl under the ceilings has a screen of its own, the fullest without water; by the pond, on the others' screen, it is
    /// printed only (Yura, 2026-12-24).
    /// Another has the brawl in tall grass, and frames with and without the grass in turn; one more has it in a ford, and frames in
    /// which the same water is waded through and walked on in turn, and one has areas bursting in it, in turn with none.
    /// While it is measured <see cref="ArrowCount"/> arrows fly among the units of every crowd, each on to another unit before
    /// it would land, so they hurt nobody; the hits of a brawl are requests of their own.
    /// After the measured frames the rats' and the plain humanoids' case strews the screen with items and holds left Alt
    /// through the input, and prints the frame that shows every health bar and the names of the loot, and a short set with
    /// them on; no ceiling holds those.
    /// </summary>
    [Category("Performance")]
    [TestFixture(640, 480)]
    [TestFixture(1920, 1080)]
    public sealed class WallDenseFieldTests
    {
        private const string FieldKey = "field";
        private const string EnemyKey = "rat";
        private const string BanditKey = "bandit";
        private const string ClassKey = "warrior";
        private const string TauntedKey = "taunted";
        private const int UnitCount = 250;
        // Yura's limit (2026-12-09): at most 50 characters (units drawn with appearance and gear layers) are on one screen at
        // once, more enemies may be. The humanoid crowd spawns this many characters and bandits for the rest of its units.
        private const int MaxLayeredCharactersOnScreen = 50;
        private const int WarmUpFrames = 120;
        // Units get a new walk target this often (frames), so they keep walking among the walls and props.
        private const int OrderFrames = 120;
        // Arrows in the air in every measured frame: as many as the screen may hold characters to shoot them, all at once. That
        // is a volley's peak, harsher than play, where 50 archers keep about 8 bow shots in the air by estimate
        // from the shipped bow, and shot skills add a few.
        private const int ArrowCount = 50;
        // An arrow this near its target (tiles) turns to another one: more than it (18 tiles a second) and the target cover
        // toward each other in the three ticks the longest frame may hold (Maximum Allowed Timestep), so none lands.
        private const float ArrowTurnDistance = 6.5f;
        // The details' frames, printed only: frames without them first (the items get their views, the bars of the unhurt go), then this
        // many tick frames with them on.
        private const int DetailsWarmUpFrames = 30;
        private const int DetailsTickFrames = 30;
        private const int DetailsReleaseFrames = 5;
        // Items dropped per name shown: the walking characters pick some up while the names are measured.
        private const int DropsPerName = 4;
        // No item lies this close (cells) to the hero, so its bag stays as it was.
        private const float DropsClearOfHero = 5f;
        // The fixed cell's screen holds at least this share of the wall and decor tiles of the field's fullest one, a dry one's of the fullest without water.
        private const float LeastPropShare = 0.95f;
        // 60 frames a second, on average over the frames the simulation ticked in.
        private const double FrameCeilingMs = 1000.0 / 60.0;
        // The brawl's own average, over 60 frames a second for now: red on main too. Yura's number until the demo's end
        // (2027-01-02, issue #199); then it goes back to FrameCeilingMs.
        private const double BrawlFrameCeilingMs = 20.0;
        // A loose bound on the p99 of the tick frames, at both screen sizes: about 1.5 times the larger size's measured p99
        // (24.8 ms at 1920x1080, 22.8 ms at 640x480, 2026-12-08; measurements.md).
        private const double TickFrameP99CeilingMs = 38.0;
        // The humanoid crowd's p99 bound, at both screen sizes: about 1.5 times the largest measured p99, rounded up. Re-derived
        // only because the crowd changed to Yura's 50 characters (2026-12-09): 22.8 ms at 640x480 in the second of three runs
        // (it was 37 ms over the ~120-character crowd's 24.5 ms; measurements.md).
        private const double HumanoidTickFrameP99CeilingMs = 35.0;

        // The brawl's units, half of them characters: each hits and is hit as often as a single sword's swing lands (every
        // ten ticks), a tenth of them in each tick, so in every frame some flash.
        private const int BrawlUnits = 50;
        private const int BrawlTicksBetweenHits = 10;
        // Every seventh hit is a crit.
        private const int BrawlCritEvery = 7;
        // What the frames of a brawl show at the least; at most two thirds of what a run shows (10 and 50).
        private const int BrawlFewestReacting = 6;
        private const int BrawlFewestEffects = 33;
        // The same crowd without hits, printed beside the brawl's frames.
        private const int PlainTickFrames = 60;
        // The most frames until the first hits show: they land in the next tick.
        private const int FirstHitFrames = 600;
        // The measured frames of a turn with the grass, then of one without it. Before them a turn waits until the ways trodden in
        // the grass are whole again: hidden, it forgets them.
        private const int GrassTurnFrames = 90;
        // Of each side, at each of the two zooms: fewer than usual, or the case takes too long.
        private const int GrassTickFrames = 200;
        // The case has two sets of frames more than the others and may outlast the default three minutes on a busy PC.
        private const int InGrassTimeoutMs = 600000;
        // After the ford is drawn anew nothing is measured until the splashes of the turn before are over and so much longer (seconds).
        private const float FordSettleMargin = 0.3f;
        // Far more area skills than a screen's 50 characters use: ten a tick is a hundred a second.
        private const int BurstsPerTick = 10;
        private const string BurstSkill = "fireball";

        private readonly GameScenes _game = new GameScenes();
        // Cells this close to the screen's edge (a share of its size) are left out of the spawn and walk cells, so a body
        // the crowd pushes a cell or two past its target is still on screen.
        private const float ScreenMargin = 0.1f;

        private readonly List<Entity> _spawned = new List<Entity>();
        private readonly List<Entity> _dropped = new List<Entity>();
        private readonly List<Entity> _arrows = new List<Entity>();
        // Who hits and is hit, characters and bandits in turns, and the tick their last hits were asked for in.
        private readonly List<Entity> _brawlers = new List<Entity>();
        private uint _brawlTick;
        private int _brawlHits;
        // The tick the taunts under the signs are renewed in next.
        private uint _nextTauntTick;
        // The humanoid case's gear: a sheet on every drawn equipment slot but the helmet, which would hide the hair.
        private readonly (EquipmentSlotKind Slot, string Item)[] _gear =
        {
            (EquipmentSlotKind.MainHand, "iron_sword"),
            (EquipmentSlotKind.OffHand, "wooden_shield"),
            (EquipmentSlotKind.Armor, "cloth_armor"),
            (EquipmentSlotKind.Gloves, "cloth_gloves"),
            (EquipmentSlotKind.Boots, "cloth_boots"),
            (EquipmentSlotKind.Cloak, "cloth_cloak"),
        };

        // What half of a brawl's characters hold instead: two swords, frames of another weapon set. A bow or a great axe
        // leaves the off hand's layer empty, so with one a character would draw less than the worst case.
        private readonly (EquipmentSlotKind Slot, string Item)[] _twoSwords =
        {
            (EquipmentSlotKind.MainHand, "long_sword"),
            (EquipmentSlotKind.OffHand, "iron_sword"),
        };

        // The layers every humanoid character of the crowd draws.
        private readonly UnitLayer[] _humanoidLayers =
        {
            UnitLayer.Body, UnitLayer.MainHand, UnitLayer.OffHand, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots,
            UnitLayer.Cloak, UnitLayer.CloakOver, UnitLayer.Hair, UnitLayer.Beard,
        };
        private readonly int _width;
        private readonly int _height;
        private readonly int2 _middle;
        private readonly int2 _dryMiddle;
        private float _timeScale;
        private bool _decisionsOff;
        private int _locationIndex = -1;
        private CameraRig? _rig;
        private Camera? _camera;
        private PlantedMeadows? _meadows;
        private PlantedFord? _ford;
        private LandedBursts? _bursts;
        // Where the hero stood before the crowd shoved it.
        private Entity _hero;
        private LocalTransform _heroPlace;
        // The zoom a test found, put back in the tear-down; null when it set none.
        private float? _zoomBefore;
        // The wind a test found, as the zoom.
        private WindChoice? _windBefore;
        // The game's settings while the test changes them, and the health bars they had.
        private GameSettings? _settings;
        private HealthBarDisplay _healthBarsBefore;
        private SimulatedKeyboard? _keyboard;

        public WallDenseFieldTests(int width, int height)
        {
            _width = width;
            _height = height;
            // The fullest screens of the field as it was before its meadows (living world M2), at 4:3 and at 16:9.
            _middle = 3 * width == 4 * height ? new int2(64, 104) : new int2(60, 108);
            // The fullest screens that show no water. No dry one is as full: at 16:9 it holds 372 wall and 389 decor tiles against
            // 403 and 435, about 91 %, at 4:3 289 and 330 against 371 and 343, about 87 %.
            _dryMiddle = 3 * width == 4 * height ? new int2(105, 40) : new int2(128, 52);
        }

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            _meadows?.Dispose();
            _meadows = null;
            _ford?.Dispose();
            _ford = null;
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

            _keyboard?.Dispose();
            _keyboard = null;
            if (_decisionsOff)
            {
                _game.SetDecisions(true);
                _decisionsOff = false;
            }

            if (_settings != null)
            {
                _settings.HealthBars = _healthBarsBefore;
                _settings = null;
            }

            RemoveBursts();
            if (_locationIndex >= 0)
            {
                RemoveSpawnedAndOrders(_game.World.EntityManager);
                if (_game.World.EntityManager.Exists(_hero))
                {
                    _game.World.EntityManager.SetComponentData(_hero, _heroPlace);
                }

                _locationIndex = -1;
            }

            _rig?.Follow();
            _rig = null;
            if (_camera != null)
            {
                _camera.ResetAspect();
            }

            _camera = null;
        }

        /// <summary>Who the test spawns on screen.</summary>
        private enum Crowd
        {
            Rats = 0,
            // MaxLayeredCharactersOnScreen fully geared bearded characters, the rest bandits.
            Humanoids = 10,
        }

        [UnityTest]
        public IEnumerator WallDenseMap_250Units_FrameUnderCeiling()
        {
            return Measure(Crowd.Rats, TickFrameP99CeilingMs);
        }

        [UnityTest]
        public IEnumerator WallDenseMap_250Humanoids_FrameUnderCeiling()
        {
            return Measure(Crowd.Humanoids, HumanoidTickFrameP99CeilingMs);
        }

        /// <summary>
        /// The humanoid crowd, half of its characters with two swords instead of a sword and a shield, with 50 of its units, spread
        /// among the others and half of them characters in full gear, hitting each other at every swing: flashes, recoils, trails,
        /// stars, blood, dust and numbers all the time, under the crowd's p99 ceiling and <see cref="BrawlFrameCeilingMs"/>. Prints the same crowd's frames before the first hit, with the time of each part beside the brawl's, and
        /// the frame in which all 50 are hit at once (see <see cref="PrintFirstHits"/>). On the fullest screen without water: until
        /// 2026-12-24 it stood by the field's far pond, where <see cref="WallDenseMap_50Hitting_ByThePond_Printed"/> is now. This screen
        /// is lighter (its fixed cell's comment), so its times don't compare with those of before, and a lower one is no gain.
        /// </summary>
        [UnityTest]
        public IEnumerator WallDenseMap_50Hitting_FrameUnderCeiling()
        {
            return Measure(Crowd.Humanoids, HumanoidTickFrameP99CeilingMs, isBrawl: true, isDry: true);
        }

        /// <summary>
        /// The same brawl by the field's far pond, on the screen the other crowds have, fuller of props than any dry one. Printed only:
        /// since the pond is there its tick frames are over <see cref="FrameCeilingMs"/> in most runs at 1920×1080 (measurements.md), and
        /// Yura chose to watch it without a ceiling (2026-12-24).
        /// </summary>
        [UnityTest]
        public IEnumerator WallDenseMap_50Hitting_ByThePond_Printed()
        {
            return Measure(Crowd.Humanoids, null, isBrawl: true);
        }

        /// <summary>
        /// The brawl of <see cref="WallDenseMap_50Hitting_ByThePond_Printed"/>, then the same brawl with every bandit taunted, so
        /// a sign over 200 heads (Plan 06 M7). Prints both sets of frames, their draw calls and the time of each part, without a
        /// ceiling; that every bandit has its sign in every measured frame is asserted.
        /// </summary>
        [UnityTest]
        public IEnumerator WallDenseMap_50Hitting_WithSigns_Printed()
        {
            return Measure(Crowd.Humanoids, null, isBrawl: true, hasSigns: true);
        }

        /// <summary>
        /// The brawl of <see cref="WallDenseMap_50Hitting_ByThePond_Printed"/> in two planted meadows, each larger than any of the
        /// field's, one up the screen and one on its right (<see cref="PlantedMeadows"/>): frames with all the grass on the screen, the field's
        /// own too, and without any, in turn, at MaxZoom, where the strips are wide, and at the farthest zoom
        /// of the near ones, where the most of those are on the screen (some of the brawl is past it there); then the brawl's
        /// frames with it at MaxZoom. The game's own press works on all that grass (<see cref="GrassPress"/>) and rests while there is
        /// none, both asserted, so the difference is what the grass costs with its giving way. The times are only printed.
        /// </summary>
        [UnityTest, Timeout(InGrassTimeoutMs)]
        public IEnumerator WallDenseMap_50Hitting_InGrass_Printed()
        {
            return Measure(Crowd.Humanoids, null, isBrawl: true, isInGrass: true);
        }

        /// <summary>
        /// The brawl of <see cref="WallDenseMap_50Hitting_ByThePond_Printed"/> with the whole screen under water
        /// (<see cref="PlantedFord"/>): frames in which all 250 wade and splash, and frames in which the same water is covered, as under
        /// a bridge, and nobody does, in turn; first the frame in which they all wade for the first time. The times are only
        /// printed. What the difference says and what not: it is the net cost of the wading (<see cref="WaterSteps"/>), the shadows
        /// and the hits' dust it takes away already off; the graphics card also draws another water, since covered cells have no
        /// bed to see, so the camera render's part is not the wading's alone; 250 waders are far more than a ford ever holds; and
        /// the splashes stop at <see cref="PresentationConfig.SplashMax"/>. The brawl's own frames after the turns are on covered water.
        /// </summary>
        [UnityTest, Timeout(InGrassTimeoutMs)]
        public IEnumerator WallDenseMap_50Hitting_InAFord_Printed()
        {
            return Measure(Crowd.Humanoids, null, isBrawl: true, isInFord: true);
        }

        /// <summary>
        /// The brawl of <see cref="WallDenseMap_50Hitting_ByThePond_Printed"/> with <see cref="BurstsPerTick"/> bursts of the shipped
        /// Fireball in every tick among its units (<see cref="LandedBursts"/>: the pictures alone, so the hits stay the brawl's) and
        /// without them, in turns. The difference is what an area in parts costs, its sync and its drawing. Only printed.
        /// </summary>
        [UnityTest, Timeout(InGrassTimeoutMs)]
        public IEnumerator WallDenseMap_50Hitting_WithBursts_Printed()
        {
            return Measure(Crowd.Humanoids, null, isBrawl: true, hasBursts: true);
        }

        /// <summary>
        /// The humanoid crowd by the field's border, over the cell whose screen shows the most Walls, Decor and props past the
        /// map, of all the camera may stand over (<see cref="BorderScenery.FullestCell"/>; visual pass M3;
        /// <see cref="BigFieldTests"/> has the same place as it is played). The <see cref="ArrowCount"/> arrows fly here too.
        /// Printed only: no ceiling holds its times, and an average over <see cref="FrameCeilingMs"/> is Yura's to judge.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldBorder_250Humanoids_Printed()
        {
            return Measure(Crowd.Humanoids, null, isAtBorder: true);
        }

        /// <summary>
        /// The brawl of <see cref="WallDenseMap_50Hitting_ByThePond_Printed"/> on the screen of
        /// <see cref="FieldBorder_250Humanoids_Printed"/>, with its arrows. Printed only as well; that enough units react and
        /// enough effects are drawn is asserted.
        /// </summary>
        [UnityTest]
        public IEnumerator FieldBorder_50Hitting_Printed()
        {
            return Measure(Crowd.Humanoids, null, isBrawl: true, isAtBorder: true);
        }

        /// <param name="tickFrameP99CeilingMs">Null: no ceiling holds the times, they are only printed.</param>
        /// <param name="isDry">On the fullest screen without water, not on the fullest of all.</param>
        /// <param name="hasSigns">Of a brawl: every bandit is taunted, after a set of frames in which none is.</param>
        /// <param name="isInGrass">Of a brawl: it is in two planted meadows, after frames with all the grass and without any in turn.</param>
        /// <param name="isInFord">Of a brawl: water is all over the screen, after frames in which it is waded through and walked on in turn.</param>
        /// <param name="hasBursts">Of a brawl: after frames in which areas burst among its units and frames without any in turn.</param>
        private IEnumerator Measure(Crowd crowd, double? tickFrameP99CeilingMs, bool isBrawl = false, bool isAtBorder = false, bool isDry = false, bool hasSigns = false, bool isInGrass = false, bool isInFord = false, bool hasBursts = false)
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            var entityManager = _game.World.EntityManager;
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            yield return _game.StartFresh();
            _windBefore = _game.SetWind(WindChoice.Light);
            Time.timeScale = 1f;
            var location = _game.FindLocation(watched.Index);
            Assert.That(location.DefinitionId, Is.EqualTo(new ContentId(FieldKey)), "the watched location is the field");

            // Nobody fights, so all 250 stay; the test orders the units it spawned to walk instead.
            _game.SetDecisions(false);
            _decisionsOff = true;
            _locationIndex = watched.Index;
            // Nobody is wounded here, but the worst case draws every bar, as the setting Always does, or On Alt while Alt is held.
            _settings = container.Resolve<GameSettings>();
            _healthBarsBefore = _settings.HealthBars;
            _settings.HealthBars = HealthBarDisplay.Always;
            // A unit the AI was walking would keep its last order and could walk off screen: everyone stands first.
            StopAll(entityManager);
            var grid = _game.NavGrid(location);
            var random = new Random(1);
            _hero = FindCharacter(entityManager, watched.Index);
            _heroPlace = entityManager.GetComponentData<LocalTransform>(_hero);
            var characterCell = grid.ToCell(_heroPlace.Position.xy);

            // Zoomed out as far as a player can, then panned over the fixed cell among many props.
            _rig = container.Resolve<CameraRig>();
            var config = container.Resolve<PresentationConfig>();
            var scene = container.Resolve<PresentationScene>();
            var view = new MapScreen(scene, config, container.Resolve<IsoProjection>(), _rig);
            var drawnMap = container.Resolve<MapView>().Instance;
            Assert.That(drawnMap, Is.Not.Null, "the field's map is drawn");
            var map = drawnMap!;
            // The screen's aspect before anything reads what is on screen.
            _camera = scene.Camera;
            _camera.aspect = (float)_width / _height;
            using var frames = new RenderedFrames(_game, scene.Camera, _width, _height);
            _zoomBefore = _game.SetZoom(config.MaxZoom);
            yield return view.Settle(() => frames.Next(false));

            var reachable = WalkableCells(grid, characterCell);
            var offsets = view.CellOffsets();
            var border = new BorderScenery(map, _game.Outline(), grid.Size, _game.Tufts());
            var middle = isAtBorder ? border.FullestCell(offsets) : ManyProps(map, reachable, grid.Size, offsets, isDry);
            view.LookAt((float2)middle + 0.5f);
            yield return view.Settle(() => frames.Next(false));

            // LookAt repeats CameraRig.Pan's formula: the drag must have put the camera target over the chosen cell.
            Assert.That(view.MiddleCell, Is.EqualTo(middle), "the camera target is over the chosen cell");

            // Away from the screen's edges.
            var cells = reachable.Where(cell => view.Shows((float2)cell + 0.5f, ScreenMargin)).ToList();
            Assert.That(cells.Count, Is.GreaterThan(UnitCount), "the screen shows more walkable cells than units");
            SpawnOnScreen(entityManager, location, cells, view, grid, crowd, ref random);
            var characters = _spawned.Where(unit => entityManager.HasComponent<Character>(unit)).ToList();
            if (crowd == Crowd.Humanoids)
            {
                for (int i = 0; i < characters.Count; i++)
                {
                    _game.Dress(entityManager, characters[i], _gear);
                    if (isBrawl && HoldsTwoSwords(i))
                    {
                        _game.Dress(entityManager, characters[i], _twoSwords);
                    }
                }
            }

            // Every cell on screen, walls included (the walk cells are only the walkable ones).
            var screen = offsets.Select(offset => middle + offset).ToList();
            var cameraStart = scene.Camera.transform.position;
            int walls = CountTiles(map.Walls, screen);
            int decor = CountTiles(map.Decor, screen);
            int tufts = _game.Tufts().CountOn(screen);
            yield return _game.SettleMeadows();

            var projectiles = container.Resolve<ProjectileViews>();
            int fewestArrows = int.MaxValue;
            LaunchArrows(entityManager, ref random);
            var reactions = container.Resolve<HitReactions>();
            var effects = container.Resolve<HitEffects>();
            int fewestReacting = int.MaxValue;
            int fewestEffects = int.MaxValue;
            if (isBrawl)
            {
                ChooseBrawlers(entityManager);
                yield return PrintFirstHits(cells, grid, reactions, effects);
            }

            var units = container.Resolve<UnitViews>();
            var bandits = _spawned.Where(unit => !entityManager.HasComponent<Character>(unit)).ToList();
            int fewestSigns = int.MaxValue;
            if (hasSigns)
            {
                yield return PrintWithoutSigns(cells, grid, units);
            }

            if (isInGrass)
            {
                _meadows = new PlantedMeadows(map, _game.PaintedMap(), middle, container.Resolve<MeadowStrips>());
                yield return PrintGrassInTurns(cells, grid, _meadows, map);
                _game.SetZoom(config.GrassWideZoom - config.ZoomStep);
                yield return view.Settle(NextWithArrows);
                yield return PrintGrassInTurns(cells, grid, _meadows, map);
                _game.SetZoom(config.MaxZoom);
                yield return view.Settle(NextWithArrows);

                // Left alone they would land while the camera settles.
                IEnumerator NextWithArrows()
                {
                    KeepArrowsFlying(entityManager, ref random);
                    return frames.Next(false);
                }
            }

            if (isInFord)
            {
                _ford = new PlantedFord(map, _game.PaintedMap(), middle, container.Resolve<WaterSurface>());
                yield return PrintFordInTurns(cells, grid, _ford);
            }

            if (hasBursts)
            {
                yield return PrintBurstsInTurns(cells, grid, effects);
            }

            for (int frame = 0; frame < WarmUpFrames || frames.NeedsTickFrames(); frame++)
            {
                // Harness work inside the measured frames: new walk targets on screen for the units it spawned, then their (short) paths.
                if (frame % OrderFrames == 0)
                {
                    OrderWalks(entityManager, cells, grid, ref random);
                }

                KeepArrowsFlying(entityManager, ref random);
                if (isBrawl)
                {
                    HitInTurns(entityManager);
                }

                if (hasSigns)
                {
                    KeepTaunted(entityManager, bandits);
                }

                yield return frames.Next(frame >= WarmUpFrames);
                if (frame >= WarmUpFrames)
                {
                    fewestSigns = hasSigns ? Mathf.Min(fewestSigns, CountSigns(units)) : 0;
                    fewestArrows = math.min(fewestArrows, projectiles.Count);
                    fewestReacting = Mathf.Min(fewestReacting, reactions.ActiveCount);
                    fewestEffects = Mathf.Min(fewestEffects, effects.ActiveCount);
                }
            }

            // Left alone they would land in the details' frames below.
            RemoveArrows(entityManager);

            var frameMs = frames.FrameMs;
            int living = _game.Living(watched.Index).Length;
            int onScreen = CountOnScreen(entityManager, location, view, 0f);
            int fullyDrawn = CountFullyDrawn(units, characters);
            int twoSworded = CountTwoSworded(units, characters);
            int views = units.Visible.Count;
            int bars = CountHealthBars(units);
            var size = watched.Size;
            var tickMs = frames.TickFrameMs();
            double tickAverage = tickMs.Average();
            double tickP99 = frames.P99Ms(tickMs);
            double worst = frameMs.Max();
            // The measured frames start on an order frame (WarmUpFrames is a multiple of OrderFrames).
            Assert.That(WarmUpFrames % OrderFrames, Is.Zero, "the measured frames start on an order frame");
            int worstAfterOrder = frameMs.IndexOf(worst) % OrderFrames;
            TestContext.WriteLine($"[Perf] rendered field ({size.x}x{size.y} cells) at {frames.Width}x{frames.Height} pixels, zoomed out to {_rig.CurrentZoom} (MaxZoom) over {middle}: {screen.Count} cells on screen ({cells.Count} walkable ones away from its edges are the spawn and walk cells), with {walls} wall and {decor} decor tiles and {tufts} painted tufts; {onScreen} living units on screen at the end (the camera moved {Vector3.Distance(cameraStart, scene.Camera.transform.position):F2} world units since the spawn; {living} in the field, {views} views, {bars} with a health bar; at least {fewestArrows} arrows in the air; {Describe(crowd, characters.Count, fullyDrawn)}{(isBrawl ? $", {twoSworded} of them with two swords" : string.Empty)}), {frameMs.Count} frames, including the harness ordering the units it spawned a new walk on screen every {OrderFrames} frames: {frames.TickSplit()}; the worst frame came {worstAfterOrder} frames after a walk order; of it the camera render {frames.RenderReadings.Average:F2} ms (average), worst {frames.RenderReadings.Worst:F2} ms{frames.RenderReadings.Note}; {frames.Counters()}; {frames.CanvasTimes()}; {Overheads(crowd, frames)}{frames.WorstFrameSplit()}");
            float drift = Vector3.Distance(cameraStart, scene.Camera.transform.position);
            if (isAtBorder)
            {
                TestContext.WriteLine($"[Perf] that crowd stood by the field's border, over {border.CountOver(middle, offsets)}: printed only, no ceiling holds it");
            }

            if (isBrawl)
            {
                TestContext.WriteLine($"[Perf] the brawl of {BrawlUnits} units in it, each hit every {BrawlTicksBetweenHits} ticks, with {new DrawnMeadows(map).CountStripsSeen(scene.Camera)} strips of meadows on the screen: {fewestReacting}+ units flash or recoil and {fewestEffects}+ effects are drawn in every measured frame");
                TestContext.WriteLine($"[Perf] the brawl of {BrawlUnits} units: {frames.LargestTickMarkers()}");
            }

            if (hasSigns)
            {
                TestContext.WriteLine($"[Perf] the brawl with a sign over {fewestSigns}+ heads at {_width}x{_height} pixels: {frames.TickSplit()}; {frames.Counters()}; the frames also tick {bandits.Count} effects, so compare the draw calls and the parts' times with those of the brawl without signs, not the frame times");
            }

            if (isBrawl || isAtBorder)
            {
                TestContext.WriteLine($"[Perf] {Parts(frames)}");
            }
            else
            {
                // Before the asserts on the times, so a slow run still shows it.
                yield return PrintDetails(location, cells, characterCell, grid);
            }

            float margin = ScreenMargin * 2f * scene.Camera.orthographicSize * Mathf.Min(1f, scene.Camera.aspect);
            Assert.That(drift, Is.LessThan(margin), "the camera drifted less than the screen's margin since the spawn");
            Assert.That(onScreen, Is.GreaterThanOrEqualTo(UnitCount), "the units stayed on screen");
            if (crowd == Crowd.Humanoids)
            {
                Assert.That(characters.Count, Is.EqualTo(MaxLayeredCharactersOnScreen), "the humanoid crowd spawned exactly the characters' screen limit");
            }

            Assert.That(fullyDrawn, Is.EqualTo(characters.Count), "every spawned character draws its body, gear, hair and beard");
            Assert.That(twoSworded, Is.EqualTo(isBrawl ? Enumerable.Range(0, characters.Count).Count(HoldsTwoSwords) : 0), "characters drawn with two swords");
            Assert.That(views, Is.GreaterThanOrEqualTo(onScreen), "every unit on screen has a view");
            Assert.That(bars, Is.EqualTo(views), "every view shows its health bar");
            Assert.That(fewestArrows, Is.EqualTo(ArrowCount), "every arrow was in the air and drawn in every measured frame");
            _game.AssertBarShown();
            if (tickFrameP99CeilingMs is { } p99CeilingMs)
            {
                Assert.That(tickAverage, Is.LessThan(isBrawl ? BrawlFrameCeilingMs : FrameCeilingMs), "the average of the tick frames");
                Assert.That(tickP99, Is.LessThan(p99CeilingMs), "the p99 of the tick frames");
            }

            if (hasSigns)
            {
                Assert.That(fewestSigns, Is.EqualTo(bandits.Count), "every bandit has its sign in every measured frame");
            }

            if (isBrawl)
            {
                // After the times, so a floor set wrong never hides them.
                Assert.That(fewestReacting, Is.GreaterThanOrEqualTo(BrawlFewestReacting), "units flash or recoil in every measured frame");
                Assert.That(fewestEffects, Is.GreaterThanOrEqualTo(BrawlFewestEffects), "effects are drawn in every measured frame");
            }
        }

        /// <summary>What the parts of a tick frame and of any other frame take on average, for the printout.</summary>
        private string Parts(RenderedFrames frames)
        {
            var indices = Enumerable.Range(0, frames.FrameMs.Count).ToList();
            return $"parts of a tick frame: {PartsOf(indices.Where(i => frames.IsTickFrame[i]).ToList())}; of another frame: {PartsOf(indices.Where(i => !frames.IsTickFrame[i]).ToList())}";

            string PartsOf(List<int> measured)
            {
                var markers = new[] { "Pit.UnitViews.Sync", "Pit.ProjectileViews.Sync", "Pit.HitReactions.Sync", "Pit.HitEffects.Sync", "Pit.HitNumbers.Sync", "Pit.GrassPress.Sync", "Pit.Standers.Sync", "Pit.WaterSteps.Sync", "Default World Unity.Entities.FixedStepSimulationSystemGroup" };
                var times = markers.Select(name =>
                {
                    var readings = new MarkerReadings(measured.Select(i => (double?)frames.MarkerMsAt(i, name)));
                    return $"{name} {readings.Average:F3} ms (worst {readings.Worst:F3}){readings.Note}";
                });
                var render = new MarkerReadings(measured.Select(i => (double?)frames.RenderMs[i]));
                return $"{string.Join(", ", times)}, the camera render {render.Average:F2} ms (worst {render.Worst:F2}){render.Note}";
            }
        }

        /// <summary>Half of the brawl's units characters, half bandits, taken evenly from the whole crowd, in turns.</summary>
        private void ChooseBrawlers(EntityManager entityManager)
        {
            const int perSide = BrawlUnits / 2;
            var characters = _spawned.Where(unit => entityManager.HasComponent<Character>(unit)).ToList();
            var bandits = _spawned.Where(unit => !entityManager.HasComponent<Character>(unit)).ToList();
            Assert.That(Mathf.Min(characters.Count, bandits.Count), Is.GreaterThanOrEqualTo(perSide), "precondition: enough of both");
            for (int i = 0; i < perSide; i++)
            {
                _brawlers.Add(characters[i * characters.Count / perSide]);
                _brawlers.Add(bandits[i * bandits.Count / perSide]);
            }
        }

        /// <summary>
        /// The crowd's frames before any hit, walking as it does in the brawl, then the frame in which all of the brawl's units
        /// are hit at once, the first hits of this case, and the one that renders them: a flash, a trail and a star each, which
        /// reach the debris' limit, so no blood or dust.
        /// </summary>
        private IEnumerator PrintFirstHits(List<int2> cells, NavGridView grid, HitReactions reactions, HitEffects effects)
        {
            var entityManager = _game.World.EntityManager;
            var random = new Random(3);
            using var plain = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: PlainTickFrames);
            using var first = new RenderedFrames(_game, _camera!, _width, _height, FirstHitFrames);
            for (int frame = 0; frame < WarmUpFrames || plain.NeedsTickFrames(); frame++)
            {
                if (frame % OrderFrames == 0)
                {
                    OrderWalks(entityManager, cells, grid, ref random);
                }

                KeepArrowsFlying(entityManager, ref random);
                yield return plain.Next(frame >= WarmUpFrames);
            }

            Assert.That((reactions.ActiveCount, effects.ActiveCount), Is.EqualTo((0, 0)), "nobody is hit yet");
            for (int i = 0; i < _brawlers.Count; i++)
            {
                RequestHit(entityManager, i);
            }

            int reacting = 0;
            int drawn = 0;
            while (reacting == 0)
            {
                KeepArrowsFlying(entityManager, ref random);
                yield return first.Next(true);
                reacting = reactions.ActiveCount;
                drawn = effects.ActiveCount;
            }

            KeepArrowsFlying(entityManager, ref random);
            yield return first.Next(true);
            int shown = first.FrameMs.Count - 2;
            TestContext.WriteLine($"[Perf] the crowd before any hit at {_width}x{_height} pixels: {plain.TickSplit()}; {plain.Counters()}; {Parts(plain)}; the first hits, {_brawlers.Count} units at once ({reacting} flash, {drawn} effects): the frame that shows them {first.FrameMs[shown]:F2} ms, the next one, the first to render them, {first.FrameMs[shown + 1]:F2} ms (camera render {first.RenderMs[shown + 1]:F2} ms, SetPass calls {first.SetPassCalls[shown + 1]}); {first.FrameSplit("the frame that shows them", shown)}; {first.FrameSplit("the frame that renders them", shown + 1)}");
            Assert.That(reacting, Is.EqualTo(_brawlers.Count), "everyone flashes at once");
        }

        /// <summary>The brawl's frames without a sign, walking and hitting as it does with them, to compare those with.</summary>
        private IEnumerator PrintWithoutSigns(List<int2> cells, NavGridView grid, UnitViews units)
        {
            var entityManager = _game.World.EntityManager;
            var random = new Random(4);
            using var plain = new RenderedFrames(_game, _camera!, _width, _height);
            for (int frame = 0; frame < WarmUpFrames || plain.NeedsTickFrames(); frame++)
            {
                if (frame % OrderFrames == 0)
                {
                    OrderWalks(entityManager, cells, grid, ref random);
                }

                KeepArrowsFlying(entityManager, ref random);
                HitInTurns(entityManager);
                yield return plain.Next(frame >= WarmUpFrames);
            }

            TestContext.WriteLine($"[Perf] the brawl without signs at {_width}x{_height} pixels: {plain.TickSplit()}; {plain.Counters()}; {Parts(plain)}");
            Assert.That(CountSigns(units), Is.Zero, "nobody is taunted yet");
        }

        /// <summary>
        /// The brawl with bursts landing among its units and without any, in turns of <see cref="GrassTurnFrames"/> frames; a turn is
        /// measured from when the clips of the one before are over, or its own fill the screen.
        /// </summary>
        private IEnumerator PrintBurstsInTurns(List<int2> cells, NavGridView grid, HitEffects effects)
        {
            var entityManager = _game.World.EntityManager;
            var random = new Random(6);
            var skill = new ContentId(BurstSkill);
            var clip = _game.Container.Resolve<ContentAssetIndex>().AreaClip(skill);
            Assert.That(clip, Is.Not.Null, $"precondition: {BurstSkill} has a clip");
            int partCount = clip!.Strips.Length + (clip.Ground.Length > 0 ? 1 : 0);
            float settleSeconds = clip.Strips[0].Frames.Length / clip.FramesPerSecond + FordSettleMargin;
            _bursts = _game.World.CreateSystemManaged<LandedBursts>();
            (_bursts.Skill, _bursts.PerTick, _bursts.LocationIndex) = (skill, BurstsPerTick, _locationIndex);
            _bursts.Units.AddRange(_brawlers);
            _game.World.GetExistingSystemManaged<FixedStepSimulationSystemGroup>().AddSystemToUpdateList(_bursts);
            using var with = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: GrassTickFrames);
            using var without = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: GrassTickFrames);
            var effectsWith = new List<int>();
            var effectsWithout = new List<int>();
            int turnFrames = 0;
            // On the effects' own clock.
            float settled = Time.time + settleSeconds;
            for (int frame = 0; frame < WarmUpFrames || with.NeedsTickFrames() || without.NeedsTickFrames(); frame++)
            {
                if (frame % OrderFrames == 0)
                {
                    OrderWalks(entityManager, cells, grid, ref random);
                }

                if (turnFrames == GrassTurnFrames)
                {
                    _bursts.Enabled = !_bursts.Enabled;
                    turnFrames = 0;
                    settled = Time.time + settleSeconds;
                }

                bool isMeasured = frame >= WarmUpFrames && Time.time >= settled;
                turnFrames += isMeasured ? 1 : 0;
                KeepArrowsFlying(entityManager, ref random);
                HitInTurns(entityManager);
                yield return (_bursts.Enabled ? with : without).Next(isMeasured);
                if (isMeasured)
                {
                    (_bursts.Enabled ? effectsWith : effectsWithout).Add(effects.ActiveCount);
                }
            }

            RemoveBursts();
            // The brawl's own frames follow without a burst.
            for (float over = Time.time + settleSeconds; Time.time < over;)
            {
                KeepArrowsFlying(entityManager, ref random);
                yield return with.Next(false);
            }

            TestContext.WriteLine($"[Perf] the brawl with {BurstsPerTick} bursts of {BurstSkill} a tick, each in {partCount} parts, at {_width}x{_height} pixels, {effectsWith.Average():F0} effects at once (most {effectsWith.Max()}): {with.TickSplit()}; {with.Counters()}; {Parts(with)}");
            TestContext.WriteLine($"[Perf] and without, {effectsWithout.Average():F0} effects (most {effectsWithout.Max()}): {without.TickSplit()}; {without.Counters()}; {Parts(without)}");
            TestContext.WriteLine($"[Perf] the bursts take {with.TickFrameMs().Average() - without.TickFrameMs().Average():F2} ms of a tick frame, {with.OtherFrameMs().Average() - without.OtherFrameMs().Average():F2} ms of another, {with.RenderReadings.Average - without.RenderReadings.Average:F2} ms of the camera render; draw calls {with.DrawCalls.Average():F0} with them and {without.DrawCalls.Average():F0} without, SetPass calls {with.SetPassCalls.Average():F0} and {without.SetPassCalls.Average():F0}");
            Assert.That(effectsWith.Average() - effectsWithout.Average(), Is.GreaterThan(BurstsPerTick), "the bursts are drawn in the turns with them");
        }

        private void RemoveBursts()
        {
            if (_bursts == null)
            {
                return;
            }

            _game.World.GetExistingSystemManaged<FixedStepSimulationSystemGroup>().RemoveSystemFromUpdateList(_bursts);
            _game.World.DestroySystemManaged(_bursts);
            _bursts = null;
        }

        /// <summary>
        /// The brawl with all the water on the screen waded through and walked on in turns of <see cref="GrassTurnFrames"/> frames. It
        /// leaves the water covered.
        /// </summary>
        private IEnumerator PrintFordInTurns(List<int2> cells, NavGridView grid, PlantedFord ford)
        {
            var entityManager = _game.World.EntityManager;
            var random = new Random(5);
            var steps = _game.Container.Resolve<WaterSteps>();
            var effects = _game.Container.Resolve<HitEffects>();
            var splash = _game.Container.Resolve<PresentationConfig>().Splash;
            float settleSeconds = splash.Frames.Length / splash.FramesPerSecond + FordSettleMargin;
            ford.Fill(WaterDepth.Covered);
            yield return PrintFirstWading(entityManager, random, ford, steps);
            using var wading = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: GrassTickFrames);
            using var dry = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: GrassTickFrames);
            var splashes = new List<int>();
            var wadingEffects = new List<int>();
            var dryEffects = new List<int>();
            int fewestWading = int.MaxValue;
            int mostDryWading = 0;
            int mostDrySplashes = 0;
            bool isWaded = true;
            int turnFrames = 0;
            // On the splashes' own clock.
            float settled = Time.time + settleSeconds;
            for (int frame = 0; frame < WarmUpFrames || wading.NeedsTickFrames() || dry.NeedsTickFrames(); frame++)
            {
                if (frame % OrderFrames == 0)
                {
                    OrderWalks(entityManager, cells, grid, ref random);
                }

                if (turnFrames == GrassTurnFrames)
                {
                    isWaded = !isWaded;
                    ford.Fill(isWaded ? WaterDepth.Shallow : WaterDepth.Covered);
                    turnFrames = 0;
                    settled = Time.time + settleSeconds;
                }

                bool isMeasured = frame >= WarmUpFrames && Time.time >= settled;
                turnFrames += isMeasured ? 1 : 0;
                KeepArrowsFlying(entityManager, ref random);
                HitInTurns(entityManager);
                yield return (isWaded ? wading : dry).Next(isMeasured);
                if (!isMeasured)
                {
                    continue;
                }

                (isWaded ? wadingEffects : dryEffects).Add(effects.ActiveCount);
                if (isWaded)
                {
                    fewestWading = Mathf.Min(fewestWading, steps.WadingCount);
                    splashes.Add(steps.SplashCount);
                }
                else
                {
                    mostDryWading = Mathf.Max(mostDryWading, steps.WadingCount);
                    mostDrySplashes = Mathf.Max(mostDrySplashes, steps.SplashCount);
                }
            }

            ford.Fill(WaterDepth.Covered);
            TestContext.WriteLine($"[Perf] the brawl in a ford of {ford.CellCount} cells at {_width}x{_height} pixels, {fewestWading}+ units wading, {splashes.Average():F0} splashes at once (most {splashes.Max()}), {wadingEffects.Average():F0} hit effects: {wading.TickSplit()}; {wading.Counters()}; {Parts(wading)}");
            TestContext.WriteLine($"[Perf] and on the same water covered, with {dryEffects.Average():F0} hit effects: {dry.TickSplit()}; {dry.Counters()}; {Parts(dry)}");
            TestContext.WriteLine($"[Perf] the wading takes, less the shadows and the dust it takes away, {wading.TickFrameMs().Average() - dry.TickFrameMs().Average():F2} ms of a tick frame, {wading.OtherFrameMs().Average() - dry.OtherFrameMs().Average():F2} ms of another, {wading.RenderReadings.Average - dry.RenderReadings.Average:F2} ms of the camera render; draw calls {wading.DrawCalls.Average():F0} with it and {dry.DrawCalls.Average():F0} without, SetPass calls {wading.SetPassCalls.Average():F0} and {dry.SetPassCalls.Average():F0}; the brawl's frames below are on the covered water");
            Assert.That(fewestWading, Is.GreaterThan(UnitCount / 2), "the crowd wades");
            Assert.That(splashes.Max(), Is.GreaterThan(0), "and splashes");
            Assert.That((mostDryWading, mostDrySplashes), Is.EqualTo((0, 0)), "nobody wades on covered water, and no splash of the turn before is left");
        }

        /// <summary>The frame in which the whole crowd wades for the first time, when each view gets its patch and ring; the water is drawn anew in it too, so the marker tells what the wading takes.</summary>
        private IEnumerator PrintFirstWading(EntityManager entityManager, Random random, PlantedFord ford, WaterSteps steps)
        {
            const string Marker = "Pit.WaterSteps.Sync";
            using var first = new RenderedFrames(_game, _camera!, _width, _height, FirstHitFrames);
            // Whoever stood in the field's own ford has dried.
            for (int frame = 0; frame < WarmUpFrames; frame++)
            {
                KeepArrowsFlying(entityManager, ref random);
                yield return first.Next(false);
            }

            Assert.That(steps.WadingCount, Is.Zero, "nobody wades yet");
            ford.Fill(WaterDepth.Shallow);
            int shown = -1;
            while (steps.WadingCount == 0)
            {
                KeepArrowsFlying(entityManager, ref random);
                yield return first.Next(true);
                shown++;
            }

            int waders = steps.WadingCount;
            KeepArrowsFlying(entityManager, ref random);
            yield return first.Next(true);
            TestContext.WriteLine($"[Perf] the first wading, {waders} units at once at {_width}x{_height} pixels: {Marker} {first.MarkerMsAt(shown, Marker):F2} ms, in the next frame {first.MarkerMsAt(shown + 1, Marker):F2} ms; the frame, with the water drawn anew, {first.FrameMs[shown]:F2} ms, the next one {first.FrameMs[shown + 1]:F2} ms");
        }

        /// <summary>
        /// The brawl's frames with all the grass on the screen, planted and the field's own, and without any, in turn, so whatever
        /// else the PC does meets both alike. Asserts that the grass is pressed in the turns with it and nothing is worked out for
        /// it in the others.
        /// </summary>
        private IEnumerator PrintGrassInTurns(List<int2> cells, NavGridView grid, PlantedMeadows meadows, LocationMap map)
        {
            var entityManager = _game.World.EntityManager;
            var random = new Random(5);
            using var with = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: GrassTickFrames);
            using var without = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: GrassTickFrames);
            var config = _game.Container.Resolve<PresentationConfig>();
            float settleSeconds = config.GrassHoldSeconds + config.GrassRiseSeconds;
            var press = _game.Container.Resolve<GrassPress>();
            var pressed = new PressedPlaces(press);
            int framesWith = 0;
            int stepsWith = 0;
            int stepsWithout = 0;
            int mostPressed = 0;
            meadows.Show(true);
            int strips = new DrawnMeadows(map).CountStripsSeen(_camera!);
            Assert.That(strips, Is.GreaterThan(0), "the meadows are on the screen");
            bool isShown = true;
            int turnFrames = 0;
            float settled = Time.realtimeSinceStartup + settleSeconds;
            for (int frame = 0; frame < WarmUpFrames || with.NeedsTickFrames() || without.NeedsTickFrames(); frame++)
            {
                if (frame % OrderFrames == 0)
                {
                    OrderWalks(entityManager, cells, grid, ref random);
                }

                if (turnFrames == GrassTurnFrames)
                {
                    isShown = !isShown;
                    meadows.Show(isShown);
                    turnFrames = 0;
                    settled = Time.realtimeSinceStartup + settleSeconds;
                }

                bool isMeasured = frame >= WarmUpFrames && Time.realtimeSinceStartup >= settled;
                turnFrames += isMeasured ? 1 : 0;
                KeepArrowsFlying(entityManager, ref random);
                HitInTurns(entityManager);
                int steps = press.Steps;
                yield return (isShown ? with : without).Next(isMeasured);
                steps = press.Steps - steps;
                if (isShown)
                {
                    framesWith++;
                    stepsWith += steps;
                    mostPressed = Mathf.Max(mostPressed, pressed.Count());
                }
                else
                {
                    stepsWithout += steps;
                }
            }

            meadows.Show(true);
            TestContext.WriteLine($"[Perf] the brawl in two meadows of {meadows.CellCount} cells at {_width}x{_height} pixels and zoom {_camera!.orthographicSize}, {strips} strips on the screen, those of the field's own meadows among them, pressed in {stepsWith} of {framesWith} frames, by up to {mostPressed} stamps in the bins, in turn with all that grass: {with.TickSplit()}; {with.Counters()}; {Parts(with)}");
            TestContext.WriteLine($"[Perf] and without: {without.TickSplit()}; {without.Counters()}; {Parts(without)}");
            TestContext.WriteLine($"[Perf] the grass takes {with.TickFrameMs().Average() - without.TickFrameMs().Average():F2} ms of a tick frame, {with.OtherFrameMs().Average() - without.OtherFrameMs().Average():F2} ms of another, {with.RenderReadings.Average - without.RenderReadings.Average:F2} ms of the camera render; draw calls {with.DrawCalls.Average():F0} with it and {without.DrawCalls.Average():F0} without, SetPass calls {with.SetPassCalls.Average():F0} and {without.SetPassCalls.Average():F0}");
            // It rests in frames with a tick, but never twice in a row; a third leaves room for the frames around a turn.
            Assert.That(3 * stepsWith, Is.GreaterThanOrEqualTo(framesWith), "the grass is pressed anew in the turns with it");
            Assert.That(mostPressed, Is.GreaterThan(0), "somebody stands in it");
            Assert.That(stepsWithout, Is.Zero, "without the grass nothing is worked out for it");
        }

        /// <summary>
        /// Every one of the units holds a taunt of the first brawler: the effect alone, renewed each time a third of its time is
        /// over, so most frames have nothing to renew.
        /// </summary>
        private void KeepTaunted(EntityManager entityManager, List<Entity> units)
        {
            uint tick = Clock(entityManager).Tick;
            if (tick < _nextTauntTick)
            {
                return;
            }

            var taunted = new ContentId(TauntedKey);
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var content = ref contentQuery.GetSingleton<ContentDatabase>().Blob.Value;
            int ticks = content.Effects[content.FindEffect(taunted)].FullTicks;
            _nextTauntTick = tick + (uint)(ticks / 3);
            foreach (var unit in units)
            {
                var effects = entityManager.GetBuffer<ActiveEffect>(unit);
                effects.Clear();
                effects.Add(new ActiveEffect { EffectId = taunted, Source = _brawlers[0], RemainingTicks = ticks, Level = 1, PowerPercent = 100, AppliedTick = tick });
            }
        }

        /// <summary>The units drawn with a sign over their heads.</summary>
        private int CountSigns(UnitViews units)
        {
            int count = 0;
            foreach (var unit in units.Visible)
            {
                count += units.TryGetView(unit.Entity, out var view) && view.MarkRenderer != null && view.MarkRenderer.enabled ? 1 : 0;
            }

            return count;
        }

        /// <summary>In each new tick a tenth of the brawl's units is hit, each by the next one, which is of the other side.</summary>
        private void HitInTurns(EntityManager entityManager)
        {
            uint tick = Clock(entityManager).Tick;
            if (tick == _brawlTick)
            {
                return;
            }

            _brawlTick = tick;
            for (int i = 0; i < _brawlers.Count; i++)
            {
                // One of every ten in a row, each ten a turn later than the last, so as many in every tick and of both sides.
                if ((i + i / BrawlTicksBetweenHits) % BrawlTicksBetweenHits == tick % BrawlTicksBetweenHits)
                {
                    RequestHit(entityManager, i);
                }
            }
        }

        /// <summary>A hit for one point in the next tick; the unit is healed first, so nobody dies of it.</summary>
        private void RequestHit(EntityManager entityManager, int index)
        {
            var target = _brawlers[index];
            entityManager.SetComponentData(target, new Health { Current = BrawlUnits * StatRules.Point });
            var source = _brawlers[(index + 1) % _brawlers.Count];
            entityManager.AddComponentData(entityManager.CreateEntity(), new DamageRequest { Target = target, Source = source, Amount = StatRules.Point, IsCritical = _brawlHits++ % BrawlCritEvery == 0 });
        }

        private SimClock Clock(EntityManager entityManager)
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            return query.GetSingleton<SimClock>();
        }

        /// <summary>
        /// The field with its details on, after the measured frames: items strewn over the screen, the health bars set to On Alt,
        /// then left Alt held through the input, which in one frame shows every bar and as many names as the config allows.
        /// Prints that frame, the next one (the first to render them) and
        /// a short set of frames with them on, the units walking on; asserts what is shown, no time.
        /// </summary>
        private IEnumerator PrintDetails(Location location, List<int2> cells, int2 heroCell, NavGridView grid)
        {
            var entityManager = _game.World.EntityManager;
            var container = _game.Container;
            var labels = container.Resolve<LootLabels>();
            var details = container.Resolve<FieldDetails>();
            var units = container.Resolve<UnitViews>();
            int mostNames = container.Resolve<PresentationConfig>().LootLabelMax;
            var random = new Random(2);
            _settings!.HealthBars = HealthBarDisplay.KeyOnly;
            DropOnScreen(entityManager, location, cells.Where(cell => math.distance(cell, heroCell) > DropsClearOfHero).ToList(), grid, mostNames * DropsPerName, ref random);
            int dropped = _dropped.Count;
            _keyboard = new SimulatedKeyboard();
            // Made before the frames they measure, since making one takes long.
            using var first = new RenderedFrames(_game, _camera!, _width, _height, 2);
            using var held = new RenderedFrames(_game, _camera!, _width, _height, tickFrames: DetailsTickFrames);
            OrderWalks(entityManager, cells, grid, ref random);
            for (int frame = 0; frame < DetailsWarmUpFrames; frame++)
            {
                yield return first.Next(false);
            }

            int barsBefore = CountHealthBars(units);
            Assert.That((details.IsShown, labels.Count), Is.EqualTo((false, 0)), "no name without Alt");
            Assert.That(barsBefore, Is.Zero, "nor a bar");
            InputSystem.QueueStateEvent(_keyboard.Device, new KeyboardState(Key.LeftAlt));
            // The game reads the key at the start of the next frame, whose presentation builds the names: the frame to measure.
            yield return first.Next(false);
            Assert.That(labels.Count, Is.Zero, "the names come in the frame measured next");
            yield return first.Next(true);
            Assert.That(details.IsShown, Is.True, "Alt shows the details");
            Assert.That(labels.Count, Is.EqualTo(mostNames), "every name allowed is shown in that frame");
            int bars = CountHealthBars(units);
            int views = units.Visible.Count;
            yield return first.Next(true);

            yield return held.Next(false);
            int layouts = labels.Layouts;
            for (int frame = 0; held.NeedsTickFrames(); frame++)
            {
                if (frame % OrderFrames == 0)
                {
                    OrderWalks(entityManager, cells, grid, ref random);
                }

                yield return held.Next(true);
            }

            layouts = labels.Layouts - layouts;
            int names = labels.Count;
            int left = _dropped.Count(entityManager.Exists);
            TestContext.WriteLine($"[Perf] the same screen at {_width}x{_height} pixels with the details on (left Alt held), {dropped} items dropped on it: {names} names and {bars} health bars of {views} views ({barsBefore} without Alt); the frame that shows them {first.FrameMs[0]:F2} ms, the next one, the first to render them, {first.FrameMs[1]:F2} ms (camera render {first.RenderMs[1]:F2} ms); {first.FrameSplit("the frame that shows them", 0)}; then held, {held.FrameMs.Count} frames with {layouts} layouts of the names ({left} of the items still on the ground): {held.TickSplit()}; of it the camera render {held.RenderReadings.Average:F2} ms (average), worst {held.RenderReadings.Worst:F2} ms{held.RenderReadings.Note}; {held.Counters()}");
            Assert.That(bars, Is.EqualTo(views), "every view shows its health bar");
            Assert.That(names, Is.EqualTo(mostNames), "every name allowed is still shown");

            InputSystem.QueueStateEvent(_keyboard.Device, new KeyboardState());
            for (int frame = 0; frame < DetailsReleaseFrames; frame++)
            {
                yield return null;
            }

            Assert.That((details.IsShown, labels.Count), Is.EqualTo((false, 0)), "off again");
        }

        /// <summary>
        /// The humanoid case's VContainer update (the UI's and the dev tools' frame) and garbage
        /// collection per frame, for the printout; nothing for the rats.
        /// </summary>
        private string Overheads(Crowd crowd, RenderedFrames frames)
        {
            return crowd == Crowd.Rats
                ? string.Empty
                : $"{frames.MarkerTimes("VContainerUpdate", name => name == "VContainerUpdate")}; {frames.MarkerTimes("GC", name => name.StartsWith("GC."))}; ";
        }

        private string Describe(Crowd crowd, int characterCount, int fullyDrawn)
        {
            return crowd == Crowd.Rats
                ? "only the hero wears gear, the rest are rats and the zones' enemies"
                : $"{characterCount} spawned characters ({fullyDrawn} drawn with body, {_gear.Length} gear sheets, hair and beard; the limit is {MaxLayeredCharactersOnScreen}) and bandits for the rest, besides the hero and the zones' enemies";
        }

        /// <summary>How many of the characters' views show every humanoid layer, each with a sprite, and no helmet.</summary>
        private int CountFullyDrawn(UnitViews units, List<Entity> characters)
        {
            return characters.Count(character => units.TryGetView(character, out var view)
                && _humanoidLayers.All(layer => view.Renderers[(int)layer].enabled && view.Renderers[(int)layer].sprite != null)
                && !view.Renderers[(int)UnitLayer.Helmet].enabled);
        }

        /// <summary>In pairs, since every second character is a brawler: of those hit, some hold a sword and a shield, some two swords.</summary>
        private bool HoldsTwoSwords(int character) => character % 4 >= 2;

        /// <summary>How many of the characters are drawn with a body of the set of two weapons.</summary>
        private int CountTwoSworded(UnitViews units, List<Entity> characters)
        {
            var appearance = _game.Container.Resolve<ContentAssetIndex>().Appearance!;
            var bodies = new[] { appearance.MaleBody.Of(WeaponSet.Dual), appearance.FemaleBody.Of(WeaponSet.Dual) };
            return characters.Count(character => units.TryGetView(character, out var view) && bodies.Contains(view.Look));
        }

        private int CountHealthBars(UnitViews units)
        {
            return units.Visible.Count(unit => units.TryGetView(unit.Entity, out var view) && view.HealthBar.gameObject.activeInHierarchy);
        }

        /// <summary>
        /// The fixed cell of this screen's aspect, checked: its screen, all of it on the map, holds nearly as many wall and decor tiles
        /// (the sprites drawn one by one: the short tufts are not among them) as the fullest one over a reachable cell, every
        /// fourth on each axis.
        /// </summary>
        /// <param name="isDry">The fixed cell and the fullest one are those of the screens that show no water.</param>
        private int2 ManyProps(LocationMap map, List<int2> reachable, int2 size, List<int2> offsets, bool isDry)
        {
            var middle = isDry ? _dryMiddle : _middle;
            // The drawn map has other tiles where its waters are.
            var ground = _game.PaintedMap().Ground;
            var waters = new bool[size.x, size.y];
            var props = new bool[size.x, size.y];
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    var tile = new Vector3Int(x, y, 0);
                    props[x, y] = map.Walls.HasTile(tile) || map.Decor.HasTile(tile);
                    waters[x, y] = ground.GetTile<MapTile>(tile) is { } painted && painted.Water != WaterDepth.None;
                }
            }

            var low = new int2(offsets.Min(offset => offset.x), offsets.Min(offset => offset.y));
            var high = new int2(offsets.Max(offset => offset.x), offsets.Max(offset => offset.y));
            Assert.That(IsOnMap(middle), Is.True, $"the whole screen over {middle} is on the map");
            Assert.That(!isDry || IsDry(middle), Is.True, $"the screen over {middle} shows no water");
            int count = Count(middle);
            var fullest = reachable.Where(cell => cell.x % 4 == 0 && cell.y % 4 == 0 && IsOnMap(cell) && (!isDry || IsDry(cell))).OrderByDescending(Count).First();
            int most = Count(fullest);
            Assert.That(count, Is.GreaterThanOrEqualTo(LeastPropShare * most), $"the screen over {middle} is no longer among the field's fullest{(isDry ? " without water" : string.Empty)}: it holds {count} wall and decor tiles, the one over {fullest} {most}. Put {fullest} into this fixture's constructor and measure what the times are compared with over that cell too");
            return middle;

            bool IsOnMap(int2 cell)
            {
                return math.all(cell + low >= 0) && math.all(cell + high < size);
            }

            bool IsDry(int2 cell)
            {
                return !offsets.Any(offset => waters[cell.x + offset.x, cell.y + offset.y]);
            }

            int Count(int2 cell)
            {
                return offsets.Count(offset => props[cell.x + offset.x, cell.y + offset.y]);
            }
        }

        /// <summary>The living units of the location whose centers are on screen, at least <paramref name="margin"/> from its edges.</summary>
        private int CountOnScreen(EntityManager entityManager, Location location, MapScreen view, float margin)
        {
            return _game.Living(location.Index).Count(unit => view.Shows(entityManager.GetComponentData<LocalTransform>(unit).Position.xy - location.Origin, margin));
        }

        /// <summary>How many of the cells hold a tile of a tilemap (its cells are the grid's).</summary>
        private int CountTiles(Tilemap tilemap, List<int2> cells)
        {
            return cells.Count(cell => tilemap.HasTile(new Vector3Int(cell.x, cell.y, 0)));
        }

        /// <summary>A living character of the location (Quick start sends one hero).</summary>
        private Entity FindCharacter(EntityManager entityManager, int locationIndex)
        {
            foreach (var unit in _game.Living(locationIndex))
            {
                if (entityManager.HasComponent<Character>(unit))
                {
                    return unit;
                }
            }

            Assert.Fail("no living character in the field");
            return Entity.Null;
        }

        /// <summary>The walkable cells a unit standing on <paramref name="from"/> can walk to.</summary>
        private List<int2> WalkableCells(NavGridView grid, int2 from)
        {
            var cells = new List<int2>();
            for (int y = 0; y < grid.Size.y; y++)
            {
                for (int x = 0; x < grid.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    if (grid.AreConnected(from, cell))
                    {
                        cells.Add(cell);
                    }
                }
            }

            Assert.That(cells, Is.Not.Empty, "the hero stands on walkable ground");
            return cells;
        }

        /// <summary>
        /// Spawns rats, or <see cref="MaxLayeredCharactersOnScreen"/> characters spread among bandits (neither tied to a spawn
        /// slot nor, the characters, to a group), on random screen cells until 250 living units stand on screen, and
        /// remembers them for the tear-down and the walk orders. A character is a bare warrior
        /// (<see cref="CharacterFactory.Create"/>) with a bearded male look cycling through the content's men's hairstyles,
        /// beards and skin tones, placed as <see cref="EntryFormation"/> places one.
        /// </summary>
        private void SpawnOnScreen(EntityManager entityManager, Location location, List<int2> cells, MapScreen view, NavGridView grid, Crowd crowd, ref Random random)
        {
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var content = contentQuery.GetSingleton<ContentDatabase>().Blob;
            int enemyKind = content.Value.FindEnemy(new ContentId(crowd == Crowd.Rats ? EnemyKey : BanditKey));
            ref var characterClass = ref content.Value.Classes[content.Value.FindClass(new ContentId(ClassKey))];
            ref var looks = ref content.Value.Appearance;
            using var allocatorQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            using var libraryQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<ColliderLibraryEntry>());
            using var rulesQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>(), ComponentType.ReadOnly<DecisionRules>(), ComponentType.ReadOnly<LevelingRules>(), ComponentType.ReadOnly<StatRules>());
            var config = rulesQuery.GetSingleton<SimConfig>();
            var decisions = rulesQuery.GetSingleton<DecisionRules>();
            var stats = rulesQuery.GetSingleton<LevelingRules>().CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, 1);
            var statRules = rulesQuery.GetSingleton<StatRules>();
            var finalStats = statRules.CalculateFinalStats(stats, characterClass.CharacterStats, 1);
            var colliders = new ColliderLibraryEditor(entityManager.GetBuffer<ColliderLibraryEntry>(libraryQuery.GetSingletonEntity()));
            var characterCollider = colliders.GetUnitSphere(characterClass.BodyRadius, TeamKind.Players);
            var before = new HashSet<Entity>(_game.Living(location.Index));
            // Units already there count only away from the edges, like the spawn cells, so a small camera move keeps 250 on screen.
            int missing = UnitCount - CountOnScreen(entityManager, location, view, ScreenMargin);
            // A character every stride-th spawn until the limit is made, so the characters are spread among the bandits.
            int stride = math.max(1, missing / MaxLayeredCharactersOnScreen);
            int made = 0;
            try
            {
                for (int i = 0; i < missing; i++)
                {
                    var position = grid.ToWorld(cells[random.NextInt(cells.Count)]);
                    if (crowd == Crowd.Humanoids && made < MaxLayeredCharactersOnScreen && i % stride == 0)
                    {
                        var look = new Appearance
                        {
                            Body = BodyType.Male,
                            Hair = looks.MaleHairstyles[made % looks.MaleHairstyles.Length].Id,
                            Beard = looks.Beards[made % looks.Beards.Length].Id,
                            Skin = looks.SkinTones[made % looks.SkinTones.Length].Id,
                        };
                        made++;
                        ulong persistentId = allocatorQuery.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
                        using var commands = new EntityCommandBuffer(Allocator.Temp);
                        var character = new CharacterFactory(commands, content, statRules).Create(persistentId, new FixedString64Bytes($"crowd{i}"), ref characterClass, 1, stats, look, config, decisions);
                        new UnitFactory(commands).AddUnitComponents(character, location.Index, position, position, TeamKind.Players, characterClass.BodyRadius, characterCollider, finalStats.MaxHp, finalStats.MaxMana);
                        commands.Playback(entityManager);
                    }
                    else
                    {
                        _game.SpawnEnemy(enemyKind, location.Index, position);
                    }
                }
            }
            finally
            {
                // Also what a failed spawn left behind, for the tear-down.
                _spawned.AddRange(_game.Living(location.Index).Where(unit => !before.Contains(unit)));
            }

            Assert.That(CountOnScreen(entityManager, location, view, ScreenMargin), Is.GreaterThanOrEqualTo(UnitCount), "precondition: 250 units on screen");
        }

        /// <summary>
        /// Lays items on random cells of the screen, one each, cycling through the content's items, as the simulation's own
        /// drops are made but never to despawn, and remembers them for the tear-down.
        /// </summary>
        private void DropOnScreen(EntityManager entityManager, Location location, List<int2> cells, NavGridView grid, int count, ref Random random)
        {
            using var contentQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var items = ref contentQuery.GetSingleton<ContentDatabase>().Blob.Value.Items;
            using var allocatorQuery = entityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            using var groundQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<GroundItem>());
            using var before = groundQuery.ToEntityArray(Allocator.Temp);
            var lying = new HashSet<Entity>(before);
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            var factory = new GroundItemFactory(commands);
            for (int i = 0; i < count; i++)
            {
                ulong persistentId = allocatorQuery.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
                factory.Create(items[i % items.Length].Id, 1, location.Index, grid.ToWorld(cells[random.NextInt(cells.Count)]), persistentId, uint.MaxValue);
            }

            commands.Playback(entityManager);
            using var after = groundQuery.ToEntityArray(Allocator.Temp);
            _dropped.AddRange(after.Where(item => !lying.Contains(item)));
            Assert.That(_dropped.Count, Is.EqualTo(count), "precondition: every item was dropped");
        }

        /// <summary>Sends every unit this test spawned toward a random screen cell.</summary>
        private void OrderWalks(EntityManager entityManager, List<int2> cells, NavGridView grid, ref Random random)
        {
            foreach (var unit in _spawned)
            {
                var target = grid.ToWorld(cells[random.NextInt(cells.Count)]);
                entityManager.SetComponentData(unit, new MoveIntent { TargetPosition = target, StopDistance = 0f });
                entityManager.SetComponentEnabled<MoveIntent>(unit, true);
            }
        }

        /// <summary>
        /// Lets every arrow leave one of the units this test spawned after another; each gets its target at once from
        /// <see cref="KeepArrowsFlying"/>.
        /// </summary>
        private void LaunchArrows(EntityManager entityManager, ref Random random)
        {
            for (int i = 0; i < ArrowCount; i++)
            {
                var shooter = _spawned[i];
                _arrows.Add(_game.LaunchArrow(shooter, shooter, entityManager.GetComponentData<LocalTransform>(shooter).Position));
            }

            KeepArrowsFlying(entityManager, ref random);
        }

        /// <summary>Turns every arrow that comes near its target to another unit, far enough to fly on.</summary>
        private void KeepArrowsFlying(EntityManager entityManager, ref Random random)
        {
            foreach (var arrow in _arrows)
            {
                var projectile = entityManager.GetComponentData<Projectile>(arrow);
                var place = entityManager.GetComponentData<LocalTransform>(arrow).Position;
                while (math.distance(place, entityManager.GetComponentData<LocalTransform>(projectile.Target).Position) < ArrowTurnDistance)
                {
                    projectile.Target = _spawned[random.NextInt(_spawned.Count)];
                    projectile.TargetId = entityManager.GetComponentData<PersistentId>(projectile.Target).Value;
                    // A flight that ends on the old target would land the hit on the new one, however far.
                    projectile.LastStep = false;
                }

                entityManager.SetComponentData(arrow, projectile);
            }
        }

        private void RemoveArrows(EntityManager entityManager)
        {
            foreach (var arrow in _arrows)
            {
                if (entityManager.Exists(arrow))
                {
                    entityManager.DestroyEntity(arrow);
                }
            }

            _arrows.Clear();
        }

        /// <summary>Removes the arrows and units this test spawned, the items it dropped and the walk orders it gave the units that stay (their AI decides again).</summary>
        private void RemoveSpawnedAndOrders(EntityManager entityManager)
        {
            RemoveArrows(entityManager);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            foreach (var entity in _spawned.Concat(_dropped))
            {
                if (entityManager.Exists(entity))
                {
                    commands.DestroyEntity(entity);
                }
            }

            commands.Playback(entityManager);
            commands.Dispose();
            _spawned.Clear();
            _dropped.Clear();
            _brawlers.Clear();
            _nextTauntTick = 0;
            StopAll(entityManager);
        }

        /// <summary>Disables the walk order of every living unit of the location.</summary>
        private void StopAll(EntityManager entityManager)
        {
            foreach (var unit in _game.Living(_locationIndex))
            {
                if (entityManager.HasComponent<MoveIntent>(unit))
                {
                    entityManager.SetComponentEnabled<MoveIntent>(unit, false);
                }
            }
        }
    }
}
