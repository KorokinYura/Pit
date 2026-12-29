using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Presentation.Village;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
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
    /// What the shallows do under feet: a hero and a rat in the watched field, nobody deciding, on waters of the test's own, a ford of
    /// many cells and a bridge beside it. Each tick is drawn once as it comes, so a unit is drawn where it stood a tick ago. What a
    /// push and a charge no longer leave there: MoveTrailsTests; the whole frame's order: PresentationLoopTests.
    /// </summary>
    public sealed class WaterStepsTests
    {
        // TestConfig runs 10 ticks per second: longer than a splash's first frame, shorter than the splash.
        private const float TickSeconds = 0.1f;
        // Longer than any splash plays.
        private const float ClearSeconds = 10f;
        private const float Near = 1e-4f;
        // The way a walk makes in a tick here (cells), well over the least step.
        private const float StepLength = 0.4f;

        private readonly int2 _fordStart = new int2(4, 4);
        private readonly int2 _fordEnd = new int2(12, 9);
        private readonly int2 _bridgeEnd = new int2(12, 11);
        // The nearest cell of the land that juts into the ford when it has a corner.
        private readonly int2 _corner = new int2(9, 8);
        private readonly float2 _inFord = new float2(5.5f, 5.5f);
        private readonly float2 _onBridge = new float2(8.5f, 10.5f);
        private readonly float2 _ashore = new float2(1.5f, 5.5f);
        private readonly float2 _farAshore = new float2(16.5f, 14.5f);

        private SimTestWorld _sim = null!;
        private TestMaps _maps = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private HubWalkers _walkers = null!;
        private Standers _standers = null!;
        private WaterSteps _steps = null!;
        private WaterLook _marsh = null!;
        private Entity _hero;
        private Entity _rat;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            var content = new ChargeContent().Add(new StunContent().Add(new TestContent().Create()));
            content.Locations.Find(location => location.Key == "field").SpawnZones.Clear();
            _sim = new SimTestWorld(content, decisions: false);
            _maps = new TestMaps();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _walkers = _rig.CreateHubWalkers(_sim, _frame.Watched, _frame.Map, _rig.CreateRoster(_sim, _frame.Clock), _frame.Projection);
            _standers = _rig.CreateStanders(_frame.Units, _frame.Npcs, _walkers);
            _steps = _rig.CreateWaterSteps(_frame.Watched, _standers, _frame.Projection);
            _marsh = _maps.CreateWaterLook("marsh");
            DrawFord(_rig);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.Teleport(_hero, _ashore);
            _rat = _sim.SpawnEnemy("rat", "field", _farAshore);
            _sim.Tick();
            Draw(1f);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _steps?.Dispose();
            _walkers?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _maps?.Dispose();
            _sim?.Dispose();
        }

        /// <summary>The patch and the ring are over every layer of the unit, at its lower sole, in the water's colors; the shadow is gone.</summary>
        [Test]
        public void InTheFord_RingAroundTheFeet_NoShadow()
        {
            StandAt(_hero, _inFord);

            var view = ViewOf(_hero);
            var wade = view.Wade!;
            Assert.That((wade.IsShown, wade.Root.activeInHierarchy, view.Shadow.enabled), Is.EqualTo((true, true, false)));
            Assert.That(wade.Root.transform.parent, Is.SameAs(view.Layers.parent), "in the layers' sorting group, not mirrored with them");
            int top = view.Renderers.Max(renderer => renderer.sortingOrder);
            Assert.That((wade.Patch.sortingOrder, wade.Ring.sortingOrder), Is.EqualTo((top + 1, top + 2)));
            Assert.That(wade.Ring.color, Is.EqualTo(_marsh.Foam));
            var drawn = wade.Patch.color * _rig.Config.WadeGray;
            var shallows = _rig.Waters.ColorOfShallows(_marsh);
            Assert.That(Vector3.Distance(new Vector3(drawn.r, drawn.g, drawn.b), new Vector3(shallows.r, shallows.g, shallows.b)), Is.LessThan(Near), "its gray looks like the shallows");
            Assert.That(wade.Patch.color.a, Is.EqualTo(_rig.Config.WadeCover).Within(Near));
            Assert.That(wade.Root.transform.lossyScale, Is.EqualTo(view.Root.transform.lossyScale), "as big as it is drawn");
            float lowest = view.Look!.Walk.Frames.Max(frame => frame.pivot.y / frame.pixelsPerUnit);
            Assert.That(lowest, Is.GreaterThan(0f), "precondition: a person steps to the front of its middle");
            Assert.That(wade.Root.transform.localPosition.y, Is.EqualTo(-lowest).Within(Near), "under the foot that comes nearest to the viewer");
            AssertPlays(wade, _rig.Config.Wade);
        }

        [Test]
        public void AshoreOrOnTheBridge_Nothing([Values] bool isOnBridge)
        {
            StandAt(_hero, _inFord);
            Assert.That(IsWading(_hero), Is.True, "precondition");

            StandAt(_hero, isOnBridge ? _onBridge : _ashore);

            Assert.That((IsWading(_hero), ViewOf(_hero).Shadow.enabled, _steps.WadingCount), Is.EqualTo((false, true, 0)));
            for (int i = 0; i < 6; i++)
            {
                Walk(_hero, new float2(StepLength, 0f) * (i % 2 == 0 ? 1f : -1f));
                Assert.That(_steps.SplashCount, Is.Zero, "it splashes in water only");
            }
        }

        /// <summary>Under the far shore the patch would lie on the bank and the grass; at the near one there is only water behind it.</summary>
        [Test]
        public void AtTheShore_WadesWhereThePatchIsInTheWater([Values] bool isFar)
        {
            var place = new float2(isFar ? _fordEnd.x + 0.9f : _fordStart.x + 0.6f, 6.5f);
            Assert.That(_rig.Waters.TryGetShallow(place, out _), Is.True, "precondition: a shallow cell");

            StandAt(_hero, place);

            Assert.That((IsWading(_hero), ViewOf(_hero).Shadow.enabled), Is.EqualTo((!isFar, isFar)));
        }

        /// <summary>A far shore runs slantwise: it is enough that one end of the patch's top row would lie on the land, the right or the left one.</summary>
        [Test]
        public void AtASlantingShore_OneEndOnTheLand_Dry([Values] bool isRight)
        {
            DrawFord(_rig, hasBridge: false);
            StandAt(_hero, _inFord);
            Assert.That(IsWading(_hero), Is.True, "precondition");
            float aside = _standers.BodyOf(ViewOf(_hero).Look!).HalfWidth;
            var along = isRight ? new float2(1f, 0f) : new float2(0f, 1f);
            var place = isRight ? new float2(_fordEnd.x - 1f, 6.5f) : new float2(8.5f, _fordEnd.y - 1f);
            for (int i = 0; i < 100 && IsDrawnOverFeet(place, isRight ? aside : -aside); i++)
            {
                place += along * 0.02f;
            }

            Assert.That(_rig.Waters.TryGetShallow(place, out _), Is.True, "precondition: a shallow cell");
            Assert.That((IsDrawnOverFeet(place, 0f), IsDrawnOverFeet(place, isRight ? -aside : aside)), Is.EqualTo((true, true)), "precondition: only that end");

            StandAt(_hero, place);

            Assert.That(IsWading(_hero), Is.False);
        }

        /// <summary>A corner of land that points down the screen: both ends of the patch's top row would lie in the water, its middle on the land. Of a
        /// rat whose patch comes a person's height over its place, not over its soles, higher than a person's own.</summary>
        [Test]
        public void UnderACornerOfLand_OnlyTheMiddleOnIt_Dry()
        {
            DrawFord(_rig, hasBridge: false, hasCorner: true);
            float height = _rig.Config.Wade.Height + SolesOf(_rat);
            _rig.Config.Wade = new WadeClips { Patch = _rig.CreateClip(4, sunk: 1f - height), Ring = _rig.CreateClip(4) };
            _rig.Config.SmallWade = _rig.Config.Wade;
            Rebuild();
            StandAt(_rat, _inFord);
            Assert.That(IsWading(_rat), Is.True, "precondition");
            float aside = _standers.BodyOf(ViewOf(_rat).Look!).HalfWidth;
            // Straight up the screen both axes go on alike.
            var place = (float2)_corner - 1.5f;
            for (int i = 0; i < 100 && IsDrawnOverFeet(place, 0f, _rat); i++)
            {
                place += 0.02f;
            }

            Assert.That(_rig.Waters.TryGetShallow(place, out _), Is.True, "precondition: a shallow cell");
            Assert.That((IsDrawnOverFeet(place, -aside, _rat), IsDrawnOverFeet(place, 0f, _rat), IsDrawnOverFeet(place, aside, _rat)), Is.EqualTo((true, false, true)), "precondition: only the middle");

            StandAt(_rat, place);

            Assert.That(IsWading(_rat), Is.False);
        }

        /// <summary>The splashes go by the cell alone: along the far shore, where the patch has no room, they come as in the middle.</summary>
        [Test]
        public void AlongTheFarShore_NoRing_ButSplashes()
        {
            StandAt(_hero, new float2(_fordEnd.x + 0.9f, 4.5f));
            int most = 0;
            for (int i = 0; i < 6; i++)
            {
                Walk(_hero, new float2(0f, StepLength));
                most = Mathf.Max(most, _steps.SplashCount);
                Assert.That((IsWading(_hero), ViewOf(_hero).Shadow.enabled), Is.EqualTo((false, true)), $"step {i}");
            }

            Assert.That(most, Is.GreaterThan(0));
        }

        /// <summary>Who lost its ring to the far shore gets it back only after a while with room for it, without a break; a pause holds that time.</summary>
        [Test]
        public void RingLostAtTheFarShore_BackAfterAWhile()
        {
            var under = new float2(_fordEnd.x + 0.9f, 6.5f);
            var free = under - new float2(1.5f, 0f);
            Assert.That(math.distance(under, free), Is.LessThan(_rig.Config.SnapDistance), "precondition: no jump");
            float wait = _rig.Config.WadeReturnSeconds;
            StandAt(_hero, free);
            Assert.That(IsWading(_hero), Is.True, "precondition");

            DrawAt(under, 0f);
            Assert.That(IsWading(_hero), Is.False);
            DrawAt(free, wait * 0.8f);
            Assert.That(IsWading(_hero), Is.False, "not at once");
            DrawAt(under, 0f);
            DrawAt(free, wait * 0.8f);
            for (int i = 0; i < 20; i++)
            {
                Draw(0f);
            }

            Assert.That(IsWading(_hero), Is.False, "the time begins anew, and stands in a pause");
            Draw(wait * 0.4f);
            Assert.That(IsWading(_hero), Is.True);

            // One frame there, however the simulation stands: the view's place decides.
            void DrawAt(float2 place, float seconds)
            {
                _now += seconds;
                DrawUnits();
                ViewOf(_hero).Position = _frame.Projection.ToView(place);
                _standers.Sync();
                _steps.Sync(_now);
            }
        }

        /// <summary>Only the shore's edge makes it wait: who comes from the land, jumps out from under the bank or is new has its ring at once.</summary>
        [Test]
        public void ComesFromLandOrJumps_RingAtOnce([Values] bool isJump)
        {
            StandAt(_hero, new float2(_fordEnd.x - 0.6f, 6.5f));
            Assert.That(IsWading(_hero), Is.True, "precondition");
            StandAt(_hero, isJump ? new float2(_fordEnd.x + 0.9f, 6.5f) : _ashore);
            Assert.That(IsWading(_hero), Is.False, "precondition");

            _sim.Teleport(_hero, _inFord);
            for (int i = 0; i < 3 && !IsWading(_hero); i++)
            {
                _sim.Tick();
                Draw(TickSeconds);
                bool isThere = Vector3.Distance(ViewOf(_hero).Position, _frame.Projection.ToView(_inFord)) < Near;
                Assert.That(IsWading(_hero), Is.EqualTo(isThere), $"frame {i}");
            }

            Assert.That(IsWading(_hero), Is.True);
        }

        /// <summary>In the tick that brings it to the water a unit is still drawn ashore.</summary>
        [Test]
        public void Wading_WhereItIsDrawn_NotWhereTheSimulationHasIt()
        {
            var edge = new float2(_fordStart.x - 0.1f, 5.5f);
            StandAt(_hero, edge);

            Walk(_hero, new float2(StepLength, 0f));
            Assert.That(_sim.LocalPosition(_hero).x, Is.GreaterThan(_fordStart.x), "precondition: it is in the water");
            Assert.That(IsWading(_hero), Is.False, "drawn at the start of its step");

            Walk(_hero, float2.zero);
            Assert.That(IsWading(_hero), Is.True);
        }

        [Test]
        public void Rat_WaterOfItsSize_SplashesLess()
        {
            StandAt(_rat, _inFord);
            AssertPlays(ViewOf(_rat).Wade!, _rig.Config.SmallWade);
            Assert.That(ViewOf(_rat).Wade!.Root.transform.localPosition, Is.EqualTo(new Vector3(0f, -SolesOf(_rat), 0f)), "at its soles");

            for (int i = 0; i < 4; i++)
            {
                Walk(_rat, new float2(StepLength, 0f));
            }

            Assert.That(Splashes(), Is.Not.Empty);
            Assert.That(Splashes().Select(splash => splash.sprite), Is.SubsetOf(_rig.Config.SmallSplash.Frames));
        }

        /// <summary>One each time the way drawn since the last one makes a stride; under one foot, then under the other, in front of the unit.</summary>
        [Test]
        public void Walking_ASplashPerStride()
        {
            StandAt(_hero, _inFord);
            var places = new List<Vector3>();
            float way = 0f;
            for (int i = 0; i < 6; i++)
            {
                // What is drawn now is the step before.
                way += i == 0 ? 0f : StepLength;
                Walk(_hero, new float2(StepLength, 0f));
                foreach (var splash in Splashes().Where(splash => splash.sprite == _rig.Config.Splash.Frames[0]))
                {
                    places.Add(splash.transform.localPosition - ViewOf(_hero).Position);
                    Assert.That(splash.color, Is.EqualTo(_marsh.Foam));
                    Assert.That((splash.sortingLayerName, splash.spriteSortPoint), Is.EqualTo((_rig.Config.UnitLayer, SpriteSortPoint.Pivot)));
                }

                Assert.That(places, Has.Count.EqualTo((int)(way / _rig.Config.SplashStride)), $"after {way} cells");
            }

            Assert.That(places, Has.Count.EqualTo(2), "precondition: both feet");
            float aside = _rig.Config.SplashAside;
            Assert.That(places.Select(place => Mathf.Abs(place.x)), Has.All.EqualTo(aside).Within(Near));
            Assert.That(places[0].x, Is.EqualTo(-places[1].x).Within(Near));
            Assert.That(places.Select(place => place.y), Has.All.LessThan(0f), "sorted over who makes it");
        }

        /// <summary>A splash plays out where it was left.</summary>
        [Test]
        public void Splash_StaysAndEnds()
        {
            StandAt(_hero, _inFord);
            WalkUntilSplash();
            var place = Splashes().Single().transform.localPosition;

            Walk(_hero, new float2(0.1f, 0f));
            Assert.That(Splashes().Single().transform.localPosition, Is.EqualTo(place));
            Assert.That(Splashes().Single().sprite, Is.Not.SameAs(_rig.Config.Splash.Frames[0]), "it plays");

            Draw(ClearSeconds);
            Assert.That(_steps.SplashCount, Is.Zero);
        }

        /// <summary>Also for who is jostled in a crowd, however long: that is no step.</summary>
        [Test]
        public void Standing_RingOnly([Values] bool isJostled)
        {
            StandAt(_hero, _inFord);
            for (int i = 0; i < 60; i++)
            {
                Walk(_hero, isJostled ? new float2(i % 2 == 0 ? 0.03f : -0.03f, 0f) : float2.zero);
                Assert.That((IsWading(_hero), _steps.SplashCount), Is.EqualTo((true, 0)), $"tick {i}");
            }
        }

        /// <summary>A jump, as of a unit put elsewhere, is no way through the water.</summary>
        [Test]
        public void Jump_NoSplash()
        {
            StandAt(_hero, _inFord);
            var far = _inFord + new float2(5f, 2f);
            Assert.That(math.distance(far, _inFord), Is.GreaterThan(_rig.Config.SnapDistance), "precondition");

            Walk(_hero, far - _inFord);
            Assert.That((IsWading(_hero), _steps.SplashCount), Is.EqualTo((true, 0)));
            Assert.That(Vector3.Distance(ViewOf(_hero).Position, _frame.Projection.ToView(far)), Is.LessThan(Near), "precondition: it is drawn there at once");

            Walk(_hero, float2.zero);
            Assert.That(_steps.SplashCount, Is.Zero, "nor a tick later");
        }

        /// <summary>A pushed unit keeps the frozen clip it had, stunned or not, so only its way tells that it moves.</summary>
        [Test]
        public void Pushed_Splashes([Values] bool isStunned)
        {
            StandAt(_rat, _inFord);
            if (isStunned)
            {
                _sim.LandEffect(_rat, StunContent.Stunned);
            }

            _sim.Queue(new PushRequest { Target = _rat, Direction = new float2(1f, 0f), Distance = 2f });
            int most = 0;
            for (int i = 0; i < 5; i++)
            {
                _sim.Tick();
                Draw(TickSeconds);
                most = Mathf.Max(most, _steps.SplashCount);
                Assert.That(ViewOf(_rat).Clip, Is.Not.EqualTo(UnitClip.Walk), "precondition: it doesn't walk");
            }

            Assert.That(_sim.LocalPosition(_rat).x, Is.GreaterThan(_inFord.x + 1f), "precondition: it flew");
            Assert.That(most, Is.GreaterThan(0));
        }

        [Test]
        public void Charging_Splashes()
        {
            StandAt(_rat, _inFord + new float2(5f, 0f));
            StandAt(_hero, _inFord);
            _sim.EntityManager.SetComponentData(_hero, new Charge { Target = _rat, SkillId = new ContentId(ChargeContent.Charge), Level = 1, EndTick = _sim.CurrentTick + 20 });
            _sim.EntityManager.SetComponentEnabled<Charge>(_hero, true);
            int most = 0;
            for (int i = 0; i < 4; i++)
            {
                _sim.Tick();
                Draw(TickSeconds);
                most = Mathf.Max(most, _steps.SplashCount);
            }

            Assert.That(_sim.LocalPosition(_hero).x, Is.GreaterThan(_inFord.x + 1f), "precondition: it ran");
            Assert.That(most, Is.GreaterThan(0));
        }

        /// <summary>A walk clip frozen by a stun is no walk: jostled on, the unit stands.</summary>
        [Test]
        public void FrozenInAStep_JostledOn_NoSplash()
        {
            StandAt(_hero, _inFord);
            Walk(_hero, new float2(StepLength, 0f));
            _sim.LandEffect(_hero, StunContent.Stunned);
            Walk(_hero, float2.zero);
            Walk(_hero, float2.zero);
            Draw(ClearSeconds);
            Assert.That((ViewOf(_hero).Clip, ViewOf(_hero).FrozenAt.HasValue), Is.EqualTo((UnitClip.Walk, true)), "precondition: frozen in its step");
            for (int i = 0; i < 40; i++)
            {
                _sim.LandEffect(_hero, StunContent.Stunned);
                Walk(_hero, new float2(i % 2 == 0 ? 0.03f : -0.03f, 0f));
                Assert.That((ViewOf(_hero).FrozenAt.HasValue, _steps.SplashCount), Is.EqualTo((true, 0)), $"tick {i}");
            }
        }

        /// <summary>A way that is a step in one tick is none when several ticks made it.</summary>
        [Test]
        public void SlowWayOfSeveralTicksInOneFrame_NoSplash()
        {
            StandAt(_rat, _inFord);
            float least = _rig.Config.MoveThreshold;
            for (int i = 0; i < 20; i++)
            {
                // Two thirds of a step a tick, three ticks a frame.
                _sim.Teleport(_rat, _sim.LocalPosition(_rat) + new float2(2f * least * (i / 5 % 2 == 0 ? 1f : -1f), 0f));
                _sim.Tick();
                _sim.Tick();
                _sim.Tick();
                Draw(3f * TickSeconds);
                Assert.That(ViewOf(_rat).StepTicks, Is.EqualTo(3u), "precondition");
                Assert.That(_steps.SplashCount, Is.Zero, $"frame {i}");
            }
        }

        /// <summary>The presentation's time stands: the splashes and the ring too, and no new one comes, however many frames are drawn.</summary>
        [Test]
        public void Paused_NothingNewNothingMoves()
        {
            StandAt(_hero, _inFord);
            WalkUntilSplash();
            var ring = ViewOf(_hero).Wade!.Ring.sprite;
            var splash = Splashes().Single().sprite;

            for (int i = 0; i < 20; i++)
            {
                Draw(0f);
            }

            Assert.That(Splashes().Single().sprite, Is.SameAs(splash));
            Assert.That(ViewOf(_hero).Wade!.Ring.sprite, Is.SameAs(ring));
        }

        [Test]
        public void Ring_Plays()
        {
            StandAt(_hero, _inFord);
            var seen = new HashSet<Sprite>();
            for (int i = 0; i < 20; i++)
            {
                Draw(0.05f);
                seen.Add(ViewOf(_hero).Wade!.Ring.sprite);
            }

            Assert.That(seen, Is.EquivalentTo(_rig.Config.Wade.Ring.Frames));
        }

        [Test]
        public void LocationChanges_AllGone()
        {
            StandAt(_hero, _inFord);
            WalkUntilSplash();
            var other = _sim.CreateGroup(_sim.Hire("other", "warrior"));
            _sim.SendGroup(other, "arena");
            _sim.Observe(other);

            _sim.Tick();
            Draw(TickSeconds);

            Assert.That(_frame.Watched.Changed, Is.True, "precondition");
            Assert.That((_steps.SplashCount, Splashes().Count, _steps.WadingCount), Is.EqualTo((0, 0, 0)));
        }

        /// <summary>What lies in the shallows lies as on the ground: a corpse and a character's body.</summary>
        [Test]
        public void Dying_RingGone()
        {
            StandAt(_hero, _inFord);
            StandAt(_rat, _inFord + new float2(3f, 0f));
            Assert.That(_steps.WadingCount, Is.EqualTo(2), "precondition");
            var ratView = ViewOf(_rat);

            _sim.RequestDamage(_hero, 100000);
            _sim.RequestDamage(_rat, 100000);
            _sim.Tick();
            Draw(TickSeconds);

            Assert.That(_frame.Units.Corpses, Is.EqualTo(new[] { ratView }), "precondition: the rat fell");
            Assert.That((ratView.Wade!.IsShown, ratView.Shadow.enabled), Is.EqualTo((false, false)), "and has no shadow either");
            Assert.That(_frame.Bodies.TryGetViewOf(_hero, out var body), Is.True, "precondition: the hero's body lies");
            Assert.That(body!.Wade is { IsShown: true }, Is.False);
            Assert.That(_steps.WadingCount, Is.Zero);
        }

        [Test]
        public void ViewThatWaded_HasItsShadowInItsNextLife()
        {
            StandAt(_rat, _inFord);
            var view = ViewOf(_rat);
            _sim.RequestDamage(_rat, 100000);
            _sim.Tick();
            Draw(TickSeconds);
            Draw(ClearSeconds);
            Draw(TickSeconds);
            Assert.That(_frame.Units.CorpseCount, Is.Zero, "precondition: its corpse is gone");

            var next = _sim.SpawnEnemy("rat", "field", _farAshore);
            _sim.Tick();
            Draw(TickSeconds);

            Assert.That(ViewOf(next), Is.SameAs(view), "precondition: the same view");
            Assert.That((view.Shadow.enabled, IsWading(next)), Is.EqualTo((true, false)));
        }

        [Test]
        public void SplashMax_NoMoreAtOnce()
        {
            _rig.Config.SplashMax = 1;
            StandAt(_hero, _inFord);
            StandAt(_rat, _inFord + new float2(0f, 2f));
            int most = 0;
            for (int i = 0; i < 8; i++)
            {
                _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(StepLength, 0f));
                Walk(_rat, new float2(StepLength, 0f));
                most = Mathf.Max(most, _steps.SplashCount);
            }

            Assert.That(most, Is.EqualTo(1));
        }

        /// <summary>Without the water of its size a unit is drawn as ashore, nothing fails; the other sizes wade.</summary>
        [Test]
        public void RingNotFilledIn_ShadowStays_OthersWade()
        {
            _rig.Config.Wade.Ring = new SpriteClip();
            Rebuild();

            StandAt(_hero, _inFord);
            StandAt(_rat, _inFord + new float2(0f, 2f));
            WalkOn(_hero);

            Assert.That((IsWading(_hero), ViewOf(_hero).Shadow.enabled, _steps.SplashCount), Is.EqualTo((false, true, 0)));
            Assert.That(IsWading(_rat), Is.True);
        }

        [Test]
        public void SplashNotFilledIn_RingOnly()
        {
            _rig.Config.Splash = new SpriteClip();
            Rebuild();

            StandAt(_hero, _inFord);
            WalkOn(_hero);

            Assert.That((IsWading(_hero), _steps.SplashCount), Is.EqualTo((true, 0)));
        }

        /// <summary>A wide beast's patch is another one; the size is read where the look is, not where the unit is first seen.</summary>
        [Test]
        public void WideBeast_WideWater()
        {
            _rig.Config.WideWadeFrom = 0.01f;

            StandAt(_rat, _inFord);
            AssertPlays(ViewOf(_rat).Wade!, _rig.Config.WideWade);

            _rig.Config.WideWadeFrom = 10f;
            Draw(0f);
            AssertPlays(ViewOf(_rat).Wade!, _rig.Config.SmallWade);
            Assert.That(ViewOf(_rat).Wade!.Root.transform.localPosition, Is.EqualTo(new Vector3(0f, -SolesOf(_rat), 0f)), "at its soles");
        }

        /// <summary>A map without shallows: whoever waded on the one before is dry, and nothing is looked at after that.</summary>
        [Test]
        public void MapWithoutShallows_Dry()
        {
            StandAt(_hero, _inFord);

            _rig.Waters.Clear();
            Draw(TickSeconds);

            Assert.That((_rig.Waters.HasShallow, IsWading(_hero), ViewOf(_hero).Shadow.enabled, _steps.WadingCount), Is.EqualTo((false, false, true, 0)));
        }

        /// <summary>Walking through the ford to and fro, splashes starting and ending, the hero over the shore too, once the pool has filled.</summary>
        [Test]
        public void WarmFrames_NoAllocation()
        {
            StandAt(_hero, new float2(_fordStart.x - 1.5f, _inFord.y));
            StandAt(_rat, _inFord + new float2(0f, 2f));
            int started = 0;
            int ashore = 0;
            for (int i = 0; i < 40; i++)
            {
                float way = i / 10 % 2 == 0 ? StepLength : -StepLength;
                _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(way, 0f));
                _sim.Teleport(_rat, _sim.LocalPosition(_rat) + new float2(way, 0f));
                _sim.Tick();
                _now += TickSeconds;
                DrawUnits();
                if (i < 20)
                {
                    _standers.Sync();
                    _steps.Sync(_now);
                    continue;
                }

                Assert.That(() => _standers.Sync(), Is.Not.AllocatingGCMemory(), $"tick {i}");
                Assert.That(() => _steps.Sync(_now), Is.Not.AllocatingGCMemory(), $"tick {i}");
                ashore += IsWading(_hero) ? 0 : 1;
                started += Splashes().Count(splash => splash.sprite == _rig.Config.Splash.Frames[0]);
            }

            Assert.That(started, Is.GreaterThan(2), "precondition: splashes started");
            Assert.That(ashore, Is.InRange(1, 19), "precondition: the hero went in and out");
        }

        /// <summary>The village's walkers wade too; a view given back, as of a character sent out, starts ashore.</summary>
        [Test]
        public void VillageWalker_Wades_ItsViewGoesBackDry()
        {
            using var stage = new VillageStage();
            var character = stage.Sim.Hire("a", "warrior");
            stage.ShowHub();
            DrawFord(stage.Rig);
            var standers = stage.Rig.CreateStanders(stage.Frame.Units, stage.Frame.Npcs, stage.Walkers);
            using var steps = stage.Rig.CreateWaterSteps(stage.Watched, standers, stage.Frame.Projection);
            var walker = stage.WalkerOf(character);
            stage.Place(walker, _inFord);

            standers.Sync();
            steps.Sync(stage.Now);
            Assert.That((walker.View.Wade is { IsShown: true }, walker.View.Shadow.enabled), Is.EqualTo((true, false)));

            stage.Sim.SendGroup(stage.Sim.CreateGroup(character), "field");
            stage.Sim.Tick();
            stage.Draw(0f);
            Assert.That(stage.HasWalker(character), Is.False, "precondition: it left");
            Assert.That((walker.View.Wade!.IsShown, walker.View.Shadow.enabled), Is.EqualTo((false, true)));
            standers.Sync();
            steps.Sync(stage.Now);
            Assert.That(walker.View.Wade!.IsListed, Is.False, "forgotten");

            // The next one to come takes the view from the pool.
            var other = stage.Sim.HireAfterStarter("b", "warrior");
            stage.Sim.Tick();
            stage.Draw(0f);
            var back = stage.WalkerOf(stage.Sim.FindCharacter("starter"));
            var next = stage.WalkerOf(other);
            Assert.That(ReferenceEquals(back.View, walker.View) || ReferenceEquals(next.View, walker.View), Is.True, "precondition: the same view");
            stage.Place(back, _ashore);
            stage.Place(next, _inFord);
            standers.Sync();
            steps.Sync(stage.Now);
            Assert.That((back.View.Shadow.enabled, back.View.Wade is { IsShown: true }), Is.EqualTo((true, false)));
            Assert.That((next.View.Shadow.enabled, next.View.Wade is { IsShown: true }), Is.EqualTo((false, true)));
        }

        /// <summary>
        /// A ford of shallow cells, with a bridge along its upper side or without, in place of the waters the rig drew; with a corner,
        /// land juts into it from its upper side.
        /// </summary>
        private void DrawFord(PresentationRig rig, bool hasBridge = true, bool hasCorner = false)
        {
            var map = _maps.Create(new int2(20, 20));
            var shallow = _maps.CreateWaterTile("shallow_tile", WaterDepth.Shallow, _marsh, _maps.GroundTile);
            var covered = _maps.CreateWaterTile("covered_tile", WaterDepth.Covered, _marsh, _maps.GroundTile);
            for (int y = _fordStart.y; y <= (hasBridge ? _bridgeEnd : _fordEnd).y; y++)
            {
                for (int x = _fordStart.x; x <= _bridgeEnd.x; x++)
                {
                    if (hasCorner && math.all(new int2(x, y) >= _corner & new int2(x, y) <= _corner + 1))
                    {
                        continue;
                    }

                    _maps.Paint(map.Ground, new int2(x, y), y <= _fordEnd.y ? shallow : covered);
                }
            }

            var ground = new GroundTiles();
            ground.Read(map.Ground);
            rig.Waters.Draw(map, ground);
            rig.Waters.Finish();
        }

        /// <summary>Puts a unit there and lets it stand until its view does: a short way is drawn a tick later.</summary>
        private void StandAt(Entity unit, float2 place)
        {
            _sim.Teleport(unit, place);
            for (int i = 0; i < 3; i++)
            {
                _sim.Tick();
                Draw(TickSeconds);
            }

            // What it splashed on its way here.
            Draw(ClearSeconds);
            Assert.That(_steps.SplashCount, Is.Zero, "precondition");
        }

        /// <summary>A tick in which the unit makes this step; the view makes it in the next one.</summary>
        private void Walk(Entity unit, float2 step)
        {
            _sim.Teleport(unit, _sim.LocalPosition(unit) + step);
            _sim.Tick();
            Draw(TickSeconds);
        }

        private void WalkUntilSplash()
        {
            for (int i = 0; i < 6 && _steps.SplashCount == 0; i++)
            {
                Walk(_hero, new float2(StepLength, 0f));
            }

            Assert.That(_steps.SplashCount, Is.EqualTo(1), "precondition: a splash");
        }

        /// <summary>A frame of the loop's order, without the map, whose waters are the test's.</summary>
        private void Draw(float seconds)
        {
            _now += seconds;
            DrawUnits();
            _standers.Sync();
            _steps.Sync(_now);
        }

        private void DrawUnits()
        {
            _frame.Watched.Refresh();
            _frame.Clock.Observe(_now);
            _frame.Events.Sync();
            _frame.Sync(_now);
        }

        private UnitView ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, "it is drawn");
            return view!;
        }

        private bool IsWading(Entity unit) => ViewOf(unit).Wade is { IsShown: true };

        /// <summary>Whether water is drawn where a human's patch would end over these feet, so far to the side of them.</summary>
        private bool IsDrawnOverFeet(float2 feet, float x, Entity? unit = null)
        {
            var axes = _frame.Projection.Axes();
            return _rig.Waters.IsDrawnAt(axes.ToLocal(axes.PlaceOf(feet) + new Vector3(x, _rig.Config.Wade.Height - SolesOf(unit ?? _hero), 0f)));
        }

        private float SolesOf(Entity unit) => _standers.BodyOf(ViewOf(unit).Look!).Soles;

        /// <summary>The config's clips are read when the steps are made.</summary>
        private void Rebuild()
        {
            _steps.Dispose();
            _steps = _rig.CreateWaterSteps(_frame.Watched, _standers, _frame.Projection);
        }

        /// <summary>Far enough for a splash.</summary>
        private void WalkOn(Entity unit)
        {
            for (int i = 0; i < 4; i++)
            {
                Walk(unit, new float2(StepLength, 0f));
            }
        }

        private void AssertPlays(UnitWade wade, WadeClips clips)
        {
            Assert.That(clips.Patch.Frames, Does.Contain(wade.Patch.sprite));
            Assert.That(clips.Ring.Frames, Does.Contain(wade.Ring.sprite));
            Assert.That(System.Array.IndexOf(clips.Patch.Frames, wade.Patch.sprite), Is.EqualTo(System.Array.IndexOf(clips.Ring.Frames, wade.Ring.sprite)), "in step");
        }

        private List<SpriteRenderer> Splashes()
        {
            var splashes = new List<SpriteRenderer>();
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.name == "Splash")
                {
                    splashes.Add(child.GetComponent<SpriteRenderer>());
                }
            }

            return splashes;
        }
    }
}
