using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// Who presses the tall grass (<see cref="GrassPressers"/>) and when it is worked out anew (<see cref="GrassPress"/>): the hero
    /// and "b" in the watched field, on a meadow of the test's own. How a stamp lives and is packed: <see cref="GrassStampsTests"/>;
    /// what the shader draws of it: PlantShaderTests and MeadowPictureTests (PlayMode).
    /// </summary>
    public sealed class GrassPressTests
    {
        private const float Blade = 22f / 64f;
        private const float TickSeconds = 0.1f;
        private const float Zoom = 5f;

        // Where a meadow of _patch cells at _patchStart, with the one around it that its edge may fray into, begins and ends in
        // the view root's space.
        private const float PatchLeft = 2f;
        private const float PatchTop = 5.25f;

        private readonly int2 _patch = new int2(3, 3);
        private readonly int2 _patchStart = new int2(11, 2);
        private readonly float2 _inPatch = new float2(12.5f, 3.5f);
        private readonly float2 _heroPlace = new float2(8.5f, 6.5f);
        private readonly float2 _otherPlace = new float2(3.5f, 6.5f);
        private SimTestWorld _sim = null!;
        private TestMaps _maps = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private LootViews _loot = null!;
        private HubWalkers _walkers = null!;
        private Standers _standers = null!;
        private GrassPress _press = null!;
        private Entity _hero;
        private Entity _other;
        private Entity _group;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _maps = new TestMaps();
            _rig = new PresentationRig();
            // One frame may take any time here.
            _rig.Config.MaxWindStep = 100f;
            _frame = new PresentationFrame(_sim, _rig);
            _loot = new LootViews(_sim.World, _frame.Watched, _frame.Projection, new LootViewFactory(_rig.Scene, _rig.Config), _rig.Assets, _rig.Destroyer);
            _walkers = _rig.CreateHubWalkers(_sim, _frame.Watched, _frame.Map, _rig.CreateRoster(_sim, _frame.Clock), _frame.Projection);
            _standers = _rig.CreateStanders(_frame.Units, _frame.Npcs, _walkers);
            var pressers = new GrassPressers(_standers, _frame.Units, _frame.Bodies, _loot, new SpriteFigures(), _rig.Config);
            _press = new GrassPress(_rig.Config, _rig.Scene, _frame.Watched, _frame.Clock, _rig.Meadows, pressers);
            _hero = _sim.Hire("hero", "warrior");
            _other = _sim.Hire("b", "warrior");
            _group = _sim.CreateGroup(_hero, _other);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _sim.Teleport(_hero, _heroPlace);
            _sim.Teleport(_other, _otherPlace);
            _sim.Tick();
            DrawMeadow(new int2(20, 20), new int2(0, 0));
            LookAt(_heroPlace);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _press?.Dispose();
            _walkers?.Dispose();
            _loot?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _maps?.Dispose();
            _sim?.Dispose();
        }

        /// <summary>On a map just entered nobody steps down into the grass.</summary>
        [Test]
        public void FirstFrame_WhoStandsThere_HasPressedIt()
        {
            Draw();

            Assert.That(LossAt(_heroPlace), Is.EqualTo(_rig.Config.GrassPressed).Within(0.01f));
            Assert.That(LossAt(_otherPlace), Is.EqualTo(_rig.Config.GrassPressed).Within(0.01f));
            Assert.That(LossAt(new float2(6f, 6.5f)), Is.Zero, "between them");
        }

        /// <summary>The shader reads the buffer from the first draw on, before anything was pressed, and after the last meadow has gone.</summary>
        [Test]
        public void NothingPressed_TheShadersWindowHasNoBins()
        {
            Assert.That(_press.Numbers.ToArray(), Is.EqualTo(new uint[BinStamps.HeaderNumbers]), "before the first frame");
            Assert.That(LossAt(_heroPlace), Is.Zero);

            Draw();
            Assert.That(LossAt(_heroPlace), Is.GreaterThan(0f), "precondition: pressed");
            LookAt(new float2(60f, 60f));
            Draw();

            Assert.That(_press.Numbers.ToArray(), Is.EqualTo(new uint[BinStamps.HeaderNumbers]), "no meadow on the screen");
        }

        /// <summary>Another map is watched and the camera has yet to jump there: it goes to its target after this frame's syncs.</summary>
        [Test]
        public void FirstFrame_CameraAboutToJump_PressedAtItsTarget()
        {
            LookAt(new float2(60f, 60f));
            _rig.Scene.CameraTarget.position = (Vector2)ViewOf(_heroPlace);

            Draw();

            Assert.That(LossAt(_heroPlace), Is.EqualTo(_rig.Config.GrassPressed).Within(0.01f));
        }

        [Test]
        public void Rat_PressedFlat_FartherTowardTheViewerThanUnderTheHero()
        {
            var place = new float2(5.5f, 3.5f);
            _sim.SpawnEnemy("rat", "field", place);
            _sim.Tick();
            Draw();

            Assert.That(LossAt(place), Is.EqualTo(_rig.Config.GrassFlat).Within(0.01f));
            var before = new float2(0f, -0.7f * Blade);
            Assert.That(LossIn(ViewOf(place) + before), Is.GreaterThan(0.5f * _rig.Config.GrassFlat), "before the rat");
            Assert.That(LossIn(ViewOf(_heroPlace) + before), Is.Zero, "before the hero, whose legs it covers");
        }

        [Test]
        public void Item_PressesFlat_GrassRisesOncePicked()
        {
            var place = new float2(6.5f, 9.5f);
            var item = _sim.DropItem("rat_tail", 1, "field", place);
            Draw();
            Assert.That(LossAt(place), Is.EqualTo(_rig.Config.GrassFlat).Within(0.05f));

            _sim.EntityManager.DestroyEntity(item);
            Draw();
            Draw(_rig.Config.GrassHoldSeconds + _rig.Config.GrassRiseSeconds + 0.01f);

            Assert.That(LossAt(place), Is.Zero);
        }

        [Test]
        public void EachKind_ReachesPastItsPicture_ByItsOwnReach()
        {
            var man = Body(BodyType.Male);
            var rat = _rig.Catalog.Assets.OfType<EnemyAsset>().First(enemy => enemy.name == "rat").Look;
            var picture = new Rect(1f, 2f, 0.5f, 0.25f);
            var pressers = new GrassPressers(_standers, _frame.Units, _frame.Bodies, _loot, new SpriteFigures(), _rig.Config);

            AssertReach(pressers.Standing(default, man, 0f), man.ShadowWidth, 0f, _rig.Config.GrassTallReach);
            AssertReach(pressers.Standing(default, rat, 0f), rat.ShadowWidth, 0f, _rig.Config.GrassLowReach);
            AssertReach(pressers.Body(default, picture), picture.width, picture.height, _rig.Config.GrassLowReach);
            AssertReach(pressers.Item(default, picture), picture.width, picture.height, _rig.Config.GrassLootReach);

            void AssertReach(PressStamp stamp, float width, float height, PressReach reach)
            {
                Assert.That(stamp.HalfWidth, Is.EqualTo(width / 2f + reach.Aside).Within(0.0001f));
                Assert.That(stamp.Behind, Is.EqualTo(height + reach.Behind).Within(0.0001f));
                Assert.That(stamp.Before, Is.EqualTo(reach.Before).Within(0.0001f));
            }
        }

        [Test]
        public void Body_PressesFlat_AsLongAsItLies()
        {
            Draw();
            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            Draw();
            Draw(3f);
            Assert.That(_frame.Bodies.Count, Is.EqualTo(1), "precondition");

            var lies = Lying();
            Assert.That(lies.width, Is.GreaterThan(lies.height), "precondition: it lies");
            foreach (float share in new[] { 0.1f, 0.5f, 0.9f })
            {
                Assert.That(LossIn(new float2(math.lerp(lies.xMin, lies.xMax, share), lies.yMin)), Is.EqualTo(_rig.Config.GrassFlat).Within(0.05f), $"at {share} of it");
            }

            Rect Lying()
            {
                foreach (var pair in _frame.Bodies)
                {
                    var bounds = new SpriteFigures().BoundsOf(pair.Value.Body.sprite);
                    float side = pair.Value.Layers.localScale.x;
                    float middle = pair.Value.Position.x + side * bounds.center.x;
                    return new Rect(middle - bounds.width / 2f, pair.Value.Position.y + bounds.yMin, bounds.width, bounds.height);
                }

                return default;
            }
        }

        [Test]
        public void Corpse_PressesFlat()
        {
            var place = new float2(5.5f, 3.5f);
            var rat = _sim.SpawnEnemy("rat", "field", place);
            _sim.Tick();
            Draw();
            _sim.RequestDamage(rat, 100000);
            _sim.Tick();
            Draw();
            Draw(0.5f);

            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition");
            Assert.That(LossAt(place), Is.EqualTo(_rig.Config.GrassFlat).Within(0.05f));
        }

        /// <summary>
        /// The grass would cover whoever is lower than the line and covers only the legs of who is taller. People and the dummy are taller, a
        /// beast is either. Nobody may stand right at the line, where a pixel more or less in its picture would change how the grass treats it.
        /// </summary>
        [Test]
        public void ShippedEnemies_StandOnTheirSideOfTheTallUnit()
        {
            const float margin = 0.04f;
            float tall = new ShippedPresentation().LoadConfig().GrassTallUnit;
            var heights = _rig.Catalog.Assets.OfType<EnemyAsset>().SelectMany(enemy => enemy.AllLooks.Select(look => (enemy.name, IsPerson: enemy.IsDummy || enemy.Kind == CreatureKind.Humanoid, look.MeasuredFrame.yMax))).ToList();

            Assert.That(heights, Has.Count.GreaterThanOrEqualTo(5));
            heights.Add(("a man", true, Body(BodyType.Male).MeasuredFrame.yMax));
            heights.Add(("a woman", true, Body(BodyType.Female).MeasuredFrame.yMax));
            var misplaced = heights.Where(body => body.yMax <= tall + margin && (body.IsPerson || body.yMax >= tall - margin));
            Assert.That(misplaced, Is.Empty);
        }

        [Test]
        public void VillageWalkers_PressAtTheirFeet()
        {
            using var stage = new VillageStage();
            stage.Sim.Hire("a", "warrior");
            stage.ShowHub();
            stage.Draw();
            Assert.That(stage.Walkers.Walkers.Select(walker => walker.IsVillager), Is.SupersetOf(new[] { true, false }), "precondition: villagers and a character");
            using var loot = CreateLoot(stage);
            var pressers = CreatePressers(stage, loot);
            using var stamps = new NativeList<PressStamp>(Allocator.Temp);

            pressers.Gather(new PressWindow(-60f, 60f), stamps);

            var feet = stage.Walkers.Walkers.Select(walker => (Vector2)walker.View.Position).ToList();
            var pressed = stamps.AsArray().ToArray();
            Assert.That(pressed.Select(stamp => (Vector2)stamp.Foot), Is.EquivalentTo(feet));
            Assert.That(pressed.Select(stamp => stamp.Key), Is.Unique);
            Assert.That(pressed.Select(stamp => stamp.Loss), Has.All.EqualTo(stage.Rig.Config.GrassPressed));
        }

        /// <summary>A villager's number is its place in the hub's list, a character's that of its entity; with one stamp for both, one of the two would stand in upright grass.</summary>
        [Test]
        public void VillagerAndCharacterWithTheSameNumber_StampsOfTheirOwn()
        {
            using var stage = new VillageStage();
            stage.ShowHub();
            var standers = stage.Rig.CreateStanders(stage.Frame.Units, stage.Frame.Npcs, stage.Walkers);
            var villager = stage.Walkers.Walkers.First(walker => walker.IsVillager);
            var character = new Walker(new Entity { Index = villager.Index, Version = 1 }, null, villager.Index, villager.View);

            Assert.That(standers.KeyOf(character), Is.Not.EqualTo(standers.KeyOf(villager)));
        }

        [Test]
        public void Panning_NothingIsPressedWhereNobodyStands()
        {
            Draw();
            var before = ViewOf(_heroPlace);
            for (int frame = 0; frame < 20; frame++)
            {
                _rig.Scene.Camera.transform.position += new Vector3(0.4f, 0.1f, 0f);
                _rig.Scene.CameraTarget.position = _rig.Scene.Camera.transform.position;
                Draw(0.016f);
                AssertOnlyUnitsPress();
            }

            Assert.That(math.distance(before, ViewOf(_heroPlace)), Is.Zero, "the hero stood");
        }

        /// <summary>Away and back in two frames: the hero has stood there all the time.</summary>
        [Test]
        public void CameraJumps_NoOldPressShows_WhoStandsThereHasPressed()
        {
            Draw();
            _sim.Teleport(_other, new float2(15.5f, 15.5f));
            LookAt(new float2(40f, 40f));
            _sim.Tick();
            Draw(0.016f);
            Assert.That(LossAt(_heroPlace), Is.Zero, "outside the window all grass stands");

            LookAt(new float2(12f, 12f));
            Draw(0.016f);

            Assert.That(LossAt(_heroPlace), Is.EqualTo(_rig.Config.GrassPressed).Within(0.01f));
            Assert.That(LossAt(new float2(15.5f, 15.5f)), Is.EqualTo(_rig.Config.GrassPressed).Within(0.01f));
            Assert.That(LossAt(_otherPlace), Is.Zero, "nobody stands there any more");
        }

        /// <summary>The frames with a tick are the longest ones.</summary>
        [Test]
        public void TickFrame_Rests_TheNextOneTakesBothFramesTime()
        {
            var place = new float2(6.5f, 9.5f);
            var item = _sim.DropItem("rat_tail", 1, "field", place);
            Draw(0.01f);
            Draw(0.01f);
            _sim.EntityManager.DestroyEntity(item);
            Draw(0.01f);
            int steps = _press.Steps;
            float pressed = LossAt(place);
            float seconds = (_rig.Config.GrassHoldSeconds + _rig.Config.GrassRiseSeconds) / 2f;

            _sim.Tick();
            Draw(seconds);
            Assert.That(_press.Steps, Is.EqualTo(steps), "rests");
            Assert.That(LossAt(place), Is.EqualTo(pressed), "and keeps what it had");

            _sim.Tick();
            Draw(seconds + 0.02f);
            Assert.That(_press.Steps, Is.EqualTo(steps + 1), "never twice in a row");
            Assert.That(LossAt(place), Is.Zero, "risen in the time of both");
        }

        [Test]
        public void NoMeadowOnTheScreen_NothingRuns()
        {
            DrawMeadow(new int2(3, 3), new int2(60, 60));

            Draw();
            Draw();

            Assert.That(_press.Steps, Is.Zero);
            Assert.That(LossAt(_heroPlace), Is.Zero);
        }

        /// <summary>On a screen with a meadow, most of a crowd stands beside it: no stamp is worked out for them.</summary>
        [Test]
        public void NobodyInTheGrass_NoStamp()
        {
            DrawMeadow(_patch, _patchStart);

            Draw();
            Draw();

            Assert.That(_press.Steps, Is.GreaterThan(0), "precondition: the meadow is on the screen");
            Assert.That(LossAt(_heroPlace), Is.Zero);
            Assert.That(LossAt(_otherPlace), Is.Zero);
        }

        /// <summary>The foot is outside, the patch reaches in.</summary>
        [Test]
        public void BesideTheMeadow_WhoseStampReachesIn_PressesItsEdge()
        {
            DrawMeadow(_patch, _patchStart);
            _sim.Teleport(_hero, PlaceOf(new float2(PatchLeft - 0.25f, 4f)));
            _sim.Tick();

            Draw();

            Assert.That(LossIn(new float2(PatchLeft + 0.02f, 4f)), Is.GreaterThan(0.1f));
        }

        /// <summary>Behind the last blades, which would cover it: they lie flat although only their height reaches from it to them.</summary>
        [Test]
        public void RatBehindTheMeadow_PressesTheBladesBeforeIt()
        {
            DrawMeadow(_patch, _patchStart);
            _sim.SpawnEnemy("rat", "field", PlaceOf(new float2(4f, PatchTop + _rig.Config.GrassLowReach.Before + 0.1f)));
            _sim.Tick();

            Draw();

            Assert.That(LossIn(new float2(4f, PatchTop - 0.01f)), Is.GreaterThan(0.1f));
        }

        [Test]
        public void WhoComesIntoTheMeadow_GrassGoesDownInAMoment()
        {
            DrawMeadow(_patch, _patchStart);
            Draw();
            _sim.Teleport(_hero, _inPatch);
            _sim.Tick();
            // The first one rests, as one with a tick.
            Draw(0.01f);
            Draw(0.01f);
            Assert.That(LossAt(_inPatch), Is.GreaterThan(0f).And.LessThan(0.5f * _rig.Config.GrassPressed), "on its way down");

            Draw(1f);

            Assert.That(LossAt(_inPatch), Is.EqualTo(_rig.Config.GrassPressed).Within(0.01f));
        }

        /// <summary>From one meadow to another: who stands in that one has stood there all the time, and who stands beside it presses nothing.</summary>
        [Test]
        public void CameraJumpsToAnotherMeadow_OnlyWhoStandsInItHasPressed()
        {
            var far = new int2(50, 50);
            DrawMeadow(_patch, far, _patchStart);
            _sim.Teleport(_hero, _inPatch);
            _sim.Tick();
            LookAt((float2)far + 1.5f);
            Draw();
            Assert.That(_press.Steps, Is.EqualTo(1), "precondition: a meadow is on the screen");
            Assert.That(LossAt(_inPatch), Is.Zero, "precondition: outside the window");

            LookAt(_inPatch);
            Draw(0.016f);

            Assert.That(LossAt(_inPatch), Is.EqualTo(_rig.Config.GrassPressed).Within(0.01f));
            Assert.That(LossAt(_otherPlace), Is.Zero);
        }

        /// <summary>The largest that stands or lies is packed as it is.</summary>
        [Test]
        public void ShippedFigures_FitWhatAStampHolds()
        {
            var config = new ShippedPresentation().LoadConfig();
            var figures = new SpriteFigures();
            var pressers = new GrassPressers(new Standers(_frame.Units, _frame.Npcs, _walkers, config), _frame.Units, _frame.Bodies, _loot, figures, config);
            float most = BinStamps.MostReach / config.ArtPixelsPerUnit;
            var looks = _rig.Catalog.Assets.OfType<EnemyAsset>().SelectMany(enemy => enemy.AllLooks).Concat(_rig.Assets.Appearance!.MaleBody.Sets.Concat(_rig.Assets.Appearance.FemaleBody.Sets).Select(body => body.Look));
            foreach (var look in looks)
            {
                foreach (var sprite in look.Die.Frames)
                {
                    AssertFits(pressers.Body(default, figures.BoundsOf(sprite)), sprite.name);
                }

                AssertFits(pressers.Standing(default, look, 0f), look.Idle.Frames[0].name);
            }

            void AssertFits(PressStamp stamp, string name)
            {
                Assert.That(math.max(stamp.HalfWidth, math.max(stamp.Behind, stamp.Before)), Is.LessThan(most), name);
            }
        }

        /// <summary>With all that lies and stands in a field; the village's walkers have their own.</summary>
        [Test]
        public void SteadyFrame_NoAllocation()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 3.5f));
            _sim.DropItem("rat_tail", 1, "field", new float2(6.5f, 9.5f));
            _sim.Tick();
            Draw();
            _sim.RequestDamage(_other, 100000);
            _sim.Tick();
            Draw();
            Draw(3f);
            _sim.RequestDamage(rat, 100000);
            _sim.Tick();
            Draw();
            Draw(0.016f);
            Assert.That(_frame.Bodies.Count, Is.EqualTo(1), "precondition: a body");
            Assert.That(_frame.Units.CorpseCount, Is.EqualTo(1), "precondition: a corpse");
            int steps = _press.Steps;

            Assert.That(() => _standers.Sync(), Is.Not.AllocatingGCMemory());
            Assert.That(() => _press.Sync(0.016f), Is.Not.AllocatingGCMemory());
            Assert.That(_press.Steps, Is.EqualTo(steps + 1), "precondition: it worked");
        }

        [Test]
        public void SteadyVillageFrame_NoAllocation()
        {
            using var stage = new VillageStage();
            stage.ShowHub();
            stage.Draw();
            using var loot = CreateLoot(stage);
            var pressers = CreatePressers(stage, loot);
            using var stamps = new NativeList<PressStamp>(512, Allocator.Persistent);
            pressers.Gather(new PressWindow(-60f, 60f), stamps);
            Assert.That(stamps.Length, Is.GreaterThan(0), "precondition: walkers");
            stamps.Clear();

            Assert.That(() => pressers.Gather(new PressWindow(-60f, 60f), stamps), Is.Not.AllocatingGCMemory());
        }

        private LootViews CreateLoot(VillageStage stage)
        {
            return new LootViews(stage.Sim.World, stage.Watched, stage.Frame.Projection, new LootViewFactory(stage.Rig.Scene, stage.Rig.Config), stage.Rig.Assets, stage.Rig.Destroyer);
        }

        /// <summary>For the walkers as they are drawn now.</summary>
        private GrassPressers CreatePressers(VillageStage stage, LootViews loot)
        {
            var standers = stage.Rig.CreateStanders(stage.Frame.Units, stage.Frame.Npcs, stage.Walkers);
            standers.Sync();
            return new GrassPressers(standers, stage.Frame.Units, stage.Frame.Bodies, loot, new SpriteFigures(), stage.Rig.Config);
        }

        private void AssertOnlyUnitsPress()
        {
            for (float x = 0.5f; x < 20f; x += 1f)
            {
                for (float y = 0.5f; y < 20f; y += 1f)
                {
                    var place = new float2(x, y);
                    // The field has rats of its own.
                    if (_frame.Units.Visible.All(unit => math.distance(place, unit.LocalPosition) > 1.5f))
                    {
                        Assert.That(LossAt(place), Is.Zero, $"{place}");
                    }
                }
            }
        }

        /// <summary>Meadows of knee-high grass, all as large, in place of the drawn map's.</summary>
        private void DrawMeadow(int2 cells, params int2[] starts)
        {
            var map = _maps.Create(new int2(70, 70));
            var grass = _maps.CreateMeadowTile("grass_tile", 70, 22);
            foreach (var start in starts)
            {
                for (int i = 0; i < cells.x * cells.y; i++)
                {
                    _maps.Paint(map.Decor, start + new int2(i % cells.x, i / cells.x), grass);
                }
            }

            _rig.Meadows.Draw(map);
        }

        /// <summary>A frame of the loop's order, without the map; the camera's own place comes after it.</summary>
        private void Draw(float seconds = TickSeconds)
        {
            _now += seconds;
            _frame.Watched.Refresh();
            _frame.Clock.Observe(_now);
            _frame.Events.Sync();
            _frame.Sync(_now);
            _loot.Sync();
            _standers.Sync();
            _press.Sync(seconds);
        }

        private void LookAt(float2 place)
        {
            var view = ViewOf(place);
            _rig.Scene.Camera.transform.position = new Vector3(view.x, view.y, -10f);
            _rig.Scene.Camera.orthographicSize = Zoom;
            _rig.Scene.FollowCamera.Lens.OrthographicSize = Zoom;
            _rig.Scene.CameraTarget.position = new Vector3(view.x, view.y, 0f);
        }

        private float2 ViewOf(float2 place)
        {
            return ((float3)_frame.Projection.ToView(place)).xy;
        }

        /// <summary>The place in the field drawn there.</summary>
        private float2 PlaceOf(float2 view)
        {
            return _frame.Projection.ToLocal(new Vector3(view.x, view.y, 0f));
        }

        private BodyLook Body(BodyType type)
        {
            var appearance = _rig.Assets.Appearance!;
            return (type == BodyType.Female ? appearance.FemaleBody : appearance.MaleBody).Of(WeaponSet.OneHanded)!;
        }

        private float LossAt(float2 place)
        {
            return LossIn(ViewOf(place));
        }

        private float LossIn(float2 root)
        {
            return Read().LossAt(root, Blade);
        }

        private PressedGrass Read()
        {
            return new PressedGrass(_press.Numbers, _rig.Config);
        }
    }
}
