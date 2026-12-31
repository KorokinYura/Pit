using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// What a charge and a knockback leave on the ground: a hero and a rat in the middle of the watched field, nobody deciding,
    /// each tick drawn once as it comes, so a view's drawn feet are where its unit stood a tick ago. A trail is found by the clip
    /// its sprite is of; one just left shows the clip's first frame.
    /// </summary>
    public sealed class MoveTrailsTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        // Longer than any effect plays.
        private const float ClearSeconds = 10f;
        private const float Near = 1e-3f;

        // Clear of the field's zone, whose rat a test's ticks bring.
        private readonly float2 _heroPlace = new float2(7.5f, 7.5f);
        private readonly float2 _ratPlace = new float2(12.5f, 7.5f);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private HitEffects _effects = null!;
        private MoveTrails _trails = null!;
        private HitEffectClips _clips = null!;
        private Entity _hero;
        private Entity _rat;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            var content = new BoarContent().Add(new ChargeContent().Add(new StunContent().Add(new TestContent().Create())));
            content.Locations.Find(location => location.Key == "field").SpawnZones.Clear();
            _sim = new SimTestWorld(content, decisions: false);
            _rig = new PresentationRig();
            _clips = _rig.Config.HitEffects;
            _frame = new PresentationFrame(_sim, _rig);
            _effects = new HitEffects(_frame.Events, _frame.Watched, _frame.Units, new HitWays(_frame.Units, _frame.Projection), _rig.Looks, _rig.Assets, _frame.Projection, _rig.Waters, _rig.Scene, _rig.Config, _rig.SortedSpriteMaterial, _rig.Destroyer);
            _trails = new MoveTrails(_sim.World, _frame.Watched, _frame.Clock, _frame.Units, _frame.Projection, _effects, _rig.Waters, _rig.Config);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.Teleport(_hero, _heroPlace);
            _rat = _sim.SpawnEnemy("rat", "field", _ratPlace);
            _sim.Tick();
            Draw(1f);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _effects?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _effects = null!;
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        /// <summary>
        /// Every way on the screen, clockwise from straight up: a streak at the runner's drawn feet as each step ends, the left
        /// side mirroring the right.
        /// </summary>
        [Test]
        public void Charging_LeavesStreaks_ForItsWay()
        {
            const int ways = 16;
            for (int way = 0; way < ways; way++)
            {
                _sim.Teleport(_hero, _heroPlace);
                _sim.Teleport(_rat, _heroPlace + 5f * OnTheGround(way * 360f / ways));
                StartCharge();
                NextTick();
                Assert.That(_effects.ActiveCount, Is.Zero, $"way {way}: no step is made yet");

                int drawn = way <= ways / 2 ? way : ways - way;
                for (int step = 0; step < 2; step++)
                {
                    var end = _sim.LocalPosition(_hero);
                    NextTick();
                    var streak = JustLeft(_clips.ChargeStreaks[drawn]).Single();
                    AssertAt(streak, end);
                    AssertAt(streak, FeetOf(_hero));
                    Assert.That(streak.flipX, Is.EqualTo(way > ways / 2), $"way {way}");
                    Assert.That(_effects.ActiveCount, Is.EqualTo(step + 1), $"way {way}: one a step");
                }

                _sim.EntityManager.SetComponentEnabled<Charge>(_hero, false);
                Clear();
            }
        }

        /// <summary>An enemy's charge looks as a character's does.</summary>
        [Test]
        public void ChargingEnemy_LeavesStreaks()
        {
            var boar = _sim.SpawnEnemy(BoarContent.Boar, "field", _heroPlace + new float2(5f, 0f));
            _sim.Teleport(_rat, _heroPlace + new float2(0f, 5f));
            NextTick();
            _sim.Tick();
            _sim.EntityManager.SetComponentData(boar, new Charge { Target = _hero, SkillId = new ContentId(BoarContent.Charge), Level = 1, EndTick = _sim.CurrentTick + 20 });
            _sim.EntityManager.SetComponentEnabled<Charge>(boar, true);
            Draw(TickSeconds);
            NextTick();

            var end = _sim.LocalPosition(boar);
            NextTick();

            var streak = _clips.ChargeStreaks.SelectMany(JustLeft).Single();
            AssertAt(streak, end);
        }

        /// <summary>The whole way and no more: the last step, in whose tick the blow starts, has its streak too.</summary>
        [Test]
        public void Charge_EveryStepAStreak_NoneBeforeOrAfter()
        {
            // The walk before it isn't the run's.
            _sim.Teleport(_hero, _heroPlace + new float2(0f, 0.25f));
            StartCharge();
            var ends = new List<float2>();
            var streaks = new List<Vector2>();
            var place = _sim.LocalPosition(_hero);
            for (int tick = 0; tick < 12; tick++)
            {
                NextTick();
                streaks.AddRange(_clips.ChargeStreaks.SelectMany(JustLeft).Select(streak => (Vector2)streak.transform.localPosition));
                var next = _sim.LocalPosition(_hero);
                if (math.distance(place, next) > 0.1f)
                {
                    ends.Add(next);
                }

                place = next;
            }

            Assert.That(_sim.EntityManager.IsComponentEnabled<Charge>(_hero), Is.False, "precondition: it arrived");
            Assert.That(ends, Has.Count.GreaterThan(2), "precondition");
            Assert.That(streaks, Has.Count.EqualTo(ends.Count));
            for (int i = 0; i < ends.Count; i++)
            {
                Assert.That(Vector2.Distance(streaks[i], _frame.Projection.ToView(ends[i])), Is.LessThan(Near), $"step {i}");
            }
        }

        /// <summary>Dust at the start of each step of the push, its last one and the only one of a short push too.</summary>
        [TestCase(0.5f, 1)]
        [TestCase(2f, 3)]
        public void Pushed_LeavesDust_NoStreaks(float distance, int steps)
        {
            Push(_rat, distance);
            NextTick();
            Assert.That(_effects.ActiveCount, Is.Zero, "it stands yet");

            for (int step = 0; step < steps; step++)
            {
                var start = _sim.LocalPosition(_rat);
                NextTick();
                var dust = JustLeft(_clips.PushDust).Single();
                AssertAt(dust, start);
                AssertAt(dust, FeetOf(_rat));
                Assert.That(dust.flipX, Is.False);
            }

            NextTick();
            Assert.That(JustLeft(_clips.PushDust), Is.Empty, "it stands again");
            Assert.That(_clips.ChargeStreaks.SelectMany(Shown), Is.Empty);
            AssertAt(Shown(_clips.PushDust)[0], _ratPlace, "the dust stays where it was left");
        }

        /// <summary>A stunned unit flies as any other.</summary>
        [Test]
        public void PushedWhileStunned_LeavesDust()
        {
            _sim.LandEffect(_rat, StunContent.Stunned);
            Push(_rat, 0.5f);
            NextTick();
            NextTick();

            Assert.That(JustLeft(_clips.PushDust), Has.Count.EqualTo(1));
        }

        /// <summary>A push breaks the charge off: from then on the hero leaves dust, though its charge ends only a tick later.</summary>
        [Test]
        public void PushedOffItsCharge_DustInsteadOfStreaks()
        {
            StartCharge();
            NextTick();
            Push(_hero, 2f);
            NextTick();
            Assert.That(_clips.ChargeStreaks.SelectMany(JustLeft).Count(), Is.EqualTo(1), "precondition: the step before");

            NextTick();
            Assert.That(JustLeft(_clips.PushDust), Has.Count.EqualTo(1));
            NextTick();
            Assert.That(JustLeft(_clips.PushDust), Has.Count.EqualTo(1));
            Assert.That(_clips.ChargeStreaks.SelectMany(JustLeft), Is.Empty, "no streak along the push");
        }

        [Test]
        public void MoveOrderOnItsCharge_StreaksGoOn()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            StartCharge();
            NextTick();

            // It makes the order a move in the order's own tick; off until then, so the hero does nothing else.
            _sim.EnableSystem<CharacterDecisionSystem>();
            _sim.OrderManualMove(_hero, _heroPlace - new float2(4f, 0f));
            Draw(TickSeconds);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Charge>(_hero), Is.True, "precondition: it runs on");
            var place = _sim.LocalPosition(_hero);

            NextTick();
            AssertAt(_clips.ChargeStreaks.SelectMany(JustLeft).Single(), place, "the step of the order's tick");
        }

        /// <summary>A stop ends the charge before the tick's movement: with a move order in the same tick the step is already the walk's.</summary>
        [Test]
        public void StoppedAndOrderedOnItsCharge_NoStreakForTheWalk()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            StartCharge();
            NextTick();
            var place = _sim.LocalPosition(_hero);

            _sim.EnableSystem<CharacterDecisionSystem>();
            _sim.Queue(new ManualStopRequest { Character = _hero });
            _sim.OrderManualMove(_hero, _heroPlace - new float2(4f, 0f));
            Draw(TickSeconds);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Charge>(_hero), Is.False, "precondition: the stop ended it");
            Assert.That(math.distance(_sim.LocalPosition(_hero), place), Is.GreaterThan(2f * _rig.Config.MoveThreshold), "precondition: it walks at once");
            AssertAt(_clips.ChargeStreaks.SelectMany(JustLeft).Single(), place, "the run's step");

            NextTick();
            Assert.That(_clips.ChargeStreaks.SelectMany(JustLeft), Is.Empty);
        }

        /// <summary>A stun lands after the tick's movement: the step it made in that tick was still the run's.</summary>
        [Test]
        public void StunnedOnItsCharge_LastStepHasItsStreak()
        {
            StartCharge();
            NextTick();
            _sim.LandEffect(_hero, StunContent.Stunned);
            Draw(TickSeconds);
            Assert.That(_sim.EntityManager.GetComponentData<Charge>(_hero).IsCancelled, Is.True, "precondition: the stun broke it off");
            var end = _sim.LocalPosition(_hero);

            NextTick();
            AssertAt(_clips.ChargeStreaks.SelectMany(JustLeft).Single(), end);
            NextTick();
            Assert.That(_clips.ChargeStreaks.SelectMany(JustLeft), Is.Empty, "it stands");
        }

        /// <summary>The whole move a frame sees is one step, however many ticks it took.</summary>
        [Test]
        public void TwoTicksInAFrame_OneTrail()
        {
            Push(_rat, 2f);
            NextTick();
            var start = _sim.LocalPosition(_rat);

            _sim.Tick(2);
            Draw(TickSeconds);

            Assert.That(_effects.ActiveCount, Is.EqualTo(1));
            AssertAt(JustLeft(_clips.PushDust).Single(), start);
        }

        /// <summary>Neither who stands, who walks, nor who is pushed against something and stays where it is.</summary>
        [Test]
        public void Stands_LeavesNothing()
        {
            _sim.EntityManager.SetComponentData(_rat, new Push { EndTick = _sim.CurrentTick + 4 });
            _sim.EntityManager.SetComponentEnabled<Push>(_rat, true);
            for (int tick = 0; tick < 4; tick++)
            {
                _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(0.25f, 0f));
                NextTick();
                Assert.That(_effects.ActiveCount, Is.Zero, $"tick {tick}");
            }
        }

        [Test]
        public void Trails_UnderUnits()
        {
            StartCharge();
            Push(_rat, 2f);
            for (int tick = 0; tick < 3; tick++)
            {
                NextTick();
            }

            var trails = _clips.ChargeStreaks.Append(_clips.PushDust).SelectMany(Shown).ToList();
            Assert.That((trails.Count, _effects.ActiveCount), Is.EqualTo((4, 4)), "precondition: two of each");
            foreach (var trail in trails)
            {
                Assert.That((trail.sortingLayerName, trail.sortingOrder), Is.EqualTo((_rig.Config.GroundLayer, _rig.Config.AimOrder)));
            }

            Assert.That(_rig.Config.AimOrder, Is.LessThan(_rig.Config.LootOrder).And.LessThan(_rig.Config.ShadowOrder), "under loot and shadows");
        }

        [Test]
        public void Limit_DebrisMax()
        {
            _rig.Config.HitDebrisMax = 1;
            Push(_hero, 2f);
            Push(_rat, 2f);
            NextTick();
            NextTick();
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));

            NextTick();
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "no more while it plays");
        }

        /// <summary>
        /// Blood and trails take each other's places: a push whose first step is drawn in a tick, and in the next one the pushed
        /// one is hit (a star, blood and dust) in the middle of its second.
        /// </summary>
        [TestCase(2, 2, 0, Description = "the trail and the star fill it: no blood")]
        [TestCase(4, 4, 1, Description = "the blow's three and the first trail fill it: no second trail")]
        public void Limit_SharedWithBlood(int most, int active, int blood)
        {
            _rig.Config.HitDebrisMax = most;
            Push(_rat, 2f);
            NextTick();
            NextTick();
            Assert.That(_effects.ActiveCount, Is.EqualTo(1), "precondition: the first trail");

            _sim.RequestDamage(_rat, 1, source: _hero);
            NextTick();

            Assert.That((_effects.ActiveCount, Shown(_clips.PushDust).Count, _clips.Blood.SelectMany(Shown).Count()), Is.EqualTo((active, 1, blood)));
        }

        /// <summary>Neither what lies there nor the step under way comes along to another location or the hub.</summary>
        [Test]
        public void WatchedLocationChanges_Cleared([Values] bool toHub)
        {
            var otherGroup = _sim.CreateGroup(_sim.Hire("other", "warrior"));
            _sim.SendGroup(otherGroup, "arena");
            NextTick();
            StartCharge();
            Push(_rat, 2f);
            NextTick();
            NextTick();
            Assert.That(_effects.ActiveCount, Is.EqualTo(2), "precondition: a streak and dust");

            _sim.Observe(toHub ? Entity.Null : otherGroup);
            for (int tick = 0; tick < 3; tick++)
            {
                NextTick();
                Assert.That(_effects.ActiveCount, Is.Zero, $"tick {tick}");
            }
        }

        /// <summary>A unit pushed in a location nobody watches.</summary>
        [Test]
        public void OtherLocation_LeavesNothing()
        {
            var other = _sim.SpawnEnemy("rat", "arena", new float2(5.5f, 5.5f));
            _sim.Tick();
            Push(other, 2f);
            for (int tick = 0; tick < 3; tick++)
            {
                NextTick();
                Assert.That(_effects.ActiveCount, Is.Zero, $"tick {tick}");
            }
        }

        /// <summary>One that dies on its flight leaves no more.</summary>
        [Test]
        public void KilledOnItsFlight_NoMoreDust()
        {
            Push(_rat, 2f);
            NextTick();
            NextTick();
            Assert.That(Shown(_clips.PushDust), Has.Count.EqualTo(1), "precondition");

            _sim.RequestDamage(_rat, 100000);
            NextTick();
            NextTick();

            Assert.That(JustLeft(_clips.PushDust), Is.Empty);
            Assert.That(Shown(_clips.PushDust), Has.Count.EqualTo(1));
        }

        /// <summary>No dry dust and no streaks on water: whoever is pushed or charges there splashes (WaterStepsTests).</summary>
        [Test]
        public void InTheShallows_NothingLeft()
        {
            using var maps = new TestMaps();
            Flood(maps, 0, 20);
            Assert.That(_rig.Waters.TryGetShallow(_ratPlace, out _), Is.True, "precondition: water");
            var (hero, rat) = (_sim.LocalPosition(_hero), _sim.LocalPosition(_rat));
            StartCharge();
            Push(_rat, 2f);
            for (int tick = 0; tick < 4; tick++)
            {
                NextTick();
                Assert.That(_effects.ActiveCount, Is.Zero, $"tick {tick}");
            }

            Assert.That(math.distance(_sim.LocalPosition(_hero), hero), Is.GreaterThan(1f), "precondition: it ran");
            Assert.That(math.distance(_sim.LocalPosition(_rat), rat), Is.GreaterThan(1f), "precondition: it flew");
        }

        /// <summary>A streak reaches over its whole step, so a step half in the water leaves none.</summary>
        [Test]
        public void StepOverTheShore_NoStreak([Values] bool isLandingInWater)
        {
            using var maps = new TestMaps();
            // The hero runs along +x from the middle of its cell; water from the next cell on, or up to there.
            int shore = (int)math.floor(_heroPlace.x) + 1;
            Flood(maps, isLandingInWater ? shore : 0, isLandingInWater ? 20 : shore);
            StartCharge();
            int crossed = 0;
            bool isStep = false;
            bool isWet = false;
            for (int tick = 0; tick < 4; tick++)
            {
                NextTick();
                // A streak comes a tick after its step.
                int streaks = _clips.ChargeStreaks.Sum(clip => JustLeft(clip).Count);
                Assert.That(streaks, Is.EqualTo(isStep && !isWet ? 1 : 0), $"tick {tick}");
                Assert.That(_frame.Units.TryGetView(_hero, out var view), Is.True, "it is drawn");
                bool startsWet = _rig.Waters.TryGetShallow(view!.Previous, out _);
                bool endsWet = _rig.Waters.TryGetShallow(view.Current, out _);
                isStep = math.distance(view.Previous, view.Current) > 0.1f;
                isWet = startsWet || endsWet;
                crossed += startsWet != endsWet ? 1 : 0;
            }

            Assert.That(crossed, Is.EqualTo(1), "precondition: a step over the shore");
        }

        /// <summary>A config without the clips: nothing is left, nothing fails.</summary>
        [Test]
        public void UnfinishedClips_NothingShown()
        {
            _clips.ChargeStreaks = new SpriteClip[0];
            _clips.PushDust = new SpriteClip();
            _trails = new MoveTrails(_sim.World, _frame.Watched, _frame.Clock, _frame.Units, _frame.Projection, _effects, _rig.Waters, _rig.Config);
            StartCharge();
            Push(_rat, 2f);
            for (int tick = 0; tick < 3; tick++)
            {
                NextTick();
            }

            Assert.That(_effects.ActiveCount, Is.Zero);
        }

        [Test]
        public void NoAllocationsWarm()
        {
            // The same once before: its views are in the pool and the lists have grown.
            Run(isChecked: false);
            Clear();
            _sim.Teleport(_hero, _heroPlace);
            _sim.Teleport(_rat, _ratPlace);

            Run(isChecked: true);
            _now += 0.01f;
            _frame.Observe(_now);
            Assert.That(() => _trails.Sync(_now), Is.Not.AllocatingGCMemory(), "a frame without a new tick");

            void Run(bool isChecked)
            {
                StartCharge();
                Push(_rat, 2f);
                for (int tick = 0; tick < 3; tick++)
                {
                    _sim.Tick();
                    _now += TickSeconds;
                    _frame.Observe(_now);
                    _frame.Sync(_now);
                    _effects.Sync(_now);
                    if (isChecked)
                    {
                        Assert.That(() => _trails.Sync(_now), Is.Not.AllocatingGCMemory(), $"tick {tick}");
                    }
                    else
                    {
                        _trails.Sync(_now);
                    }
                }

                Assert.That(_clips.ChargeStreaks.SelectMany(Shown).Count(), Is.GreaterThan(1), "precondition: streaks");
                Assert.That(Shown(_clips.PushDust), Has.Count.GreaterThan(1), "precondition: dust");
                // No blow at its end: the rat is there for the next run.
                _sim.EntityManager.SetComponentEnabled<Charge>(_hero, false);
            }
        }

        /// <summary>Shallows in place of the drawn map's waters, in the rows of cells from x up to <paramref name="end"/>.</summary>
        private void Flood(TestMaps maps, int x, int end)
        {
            var map = maps.Create(new int2(20, 20));
            var shallow = maps.CreateWaterTile("shallow_tile", WaterDepth.Shallow, maps.CreateWaterLook("marsh"), maps.GroundTile);
            for (int cell = x; cell < end; cell++)
            {
                for (int y = 0; y < 20; y++)
                {
                    maps.Paint(map.Ground, new int2(cell, y), shallow);
                }
            }

            var ground = new GroundTiles();
            ground.Read(map.Ground);
            _rig.Waters.Draw(map, ground);
            _rig.Waters.Finish();
        }

        /// <summary>The hero starts a charge at the rat in a new tick, as SkillExecutionSystem starts one, and the tick is drawn.</summary>
        private void StartCharge()
        {
            _sim.Tick();
            _sim.EntityManager.SetComponentData(_hero, new Charge { Target = _rat, SkillId = new ContentId(ChargeContent.Charge), Level = 1, EndTick = _sim.CurrentTick + 20 });
            _sim.EntityManager.SetComponentEnabled<Charge>(_hero, true);
            Draw(TickSeconds);
        }

        /// <summary>A push up the ground's y that lands in the next tick, as a skill's hit would.</summary>
        private void Push(Entity unit, float distance)
        {
            _sim.Queue(new PushRequest { Target = unit, Direction = new float2(0f, 1f), Distance = distance });
        }

        private void NextTick()
        {
            _sim.Tick();
            Draw(TickSeconds);
        }

        /// <summary>Whatever is on its way ends, and every effect plays out.</summary>
        private void Clear()
        {
            for (int i = 0; i < 3; i++)
            {
                _sim.Tick();
                Draw(ClearSeconds);
            }

            Assert.That(_effects.ActiveCount, Is.Zero, "precondition: nothing left");
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        private void Draw(float seconds)
        {
            _now += seconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
            _effects.Sync(_now);
            _trails.Sync(_now);
        }

        /// <summary>The way along the ground that goes this way on the screen, in degrees clockwise from straight up.</summary>
        private float2 OnTheGround(float screenDegrees)
        {
            var axes = _frame.Projection.Axes();
            math.sincos(math.radians(screenDegrees), out float right, out float up);
            var toScreen = new float2x2(axes.AlongX, axes.AlongY);
            return math.normalize(math.mul(math.inverse(toScreen), new float2(right, up)));
        }

        private Vector2 FeetOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetViewPosition(unit, out var feet), Is.True, "it is drawn");
            return feet;
        }

        /// <summary>The effects of the clip drawn now: right under the view root, where units have no renderer.</summary>
        private List<SpriteRenderer> Shown(SpriteClip clip)
        {
            var shown = new List<SpriteRenderer>();
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent<SpriteRenderer>(out var renderer) && clip.Frames.Contains(renderer.sprite))
                {
                    shown.Add(renderer);
                }
            }

            return shown;
        }

        /// <summary>Those of them left in this frame: two frames of the clip pass in a tick.</summary>
        private List<SpriteRenderer> JustLeft(SpriteClip clip)
        {
            return Shown(clip).Where(renderer => renderer.sprite == clip.Frames[0]).ToList();
        }

        private void AssertAt(SpriteRenderer trail, float2 localPlace, string what = "")
        {
            AssertAt(trail, (Vector2)_frame.Projection.ToView(localPlace), what);
        }

        private void AssertAt(SpriteRenderer trail, Vector2 place, string what = "")
        {
            Assert.That(Vector2.Distance(trail.transform.localPosition, place), Is.LessThan(Near), $"{trail.transform.localPosition} is at {place} {what}");
        }
    }
}
