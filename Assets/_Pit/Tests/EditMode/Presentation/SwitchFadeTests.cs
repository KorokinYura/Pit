using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Group = Pit.Sim.Roster.Group;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The fade from one watched place to another, frame by frame, with steps of its own instead of the frames' real time, and with
    /// empty pictures: what is asserted is whether a picture or the live field is up, and how dark.
    /// </summary>
    public sealed class SwitchFadeTests
    {
        // A quarter of the way out, an eighth of the way back; powers of two, so the steps add up exactly.
        private const float Step = 1f / 32f;
        private const float OutSeconds = 4 * Step;
        private const float InSeconds = 8 * Step;
        private const float Near = 1e-4f;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private FakeCameraRenderer _renderer = null!;
        private FieldCurtain _curtain = null!;
        private SwitchFade _fade = null!;
        private Entity _inField;
        private Entity _inCellar;
        private BlobAssetReference<ContentBlob> _replacement;

        /// <summary>The village is watched and drawn, one group is out in the field and one in the cellar.</summary>
        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _rig.Config.MaxFadeStep = Step;
            _watched = new WatchedLocation(_sim.World);
            _renderer = new FakeCameraRenderer();
            _curtain = new FieldCurtain(_rig.Scene, _rig.Destroyer, _renderer);
            _fade = new SwitchFade(_sim.World, _watched, _curtain, _rig.Config);
            _inField = SendTo("field");
            _inCellar = SendTo("cellar");
            _sim.Observe(Entity.Null);
            _sim.Tick();
            Frame();
            Assert.That(_watched.IsHub, Is.True, "precondition: the village is watched");
            _rig.Config.LocationFade = new FadeTimes { OutSeconds = OutSeconds, InSeconds = InSeconds };
            _rig.Config.VillageFade = _rig.Config.LocationFade;
        }

        [TearDown]
        public void DisposeWorld()
        {
            // Emptied too: after a set-up that failed halfway the rest would be the last test's, disposed already.
            _curtain?.Dispose();
            _curtain = null!;
            _rig?.Dispose();
            _rig = null!;
            _sim?.Dispose();
            _sim = null!;
            if (_replacement.IsCreated)
            {
                _replacement.Dispose();
            }

            _replacement = default;
        }

        [Test]
        public void NoSwitch_NothingShownNothingAllocated()
        {
            Frame();

            AssertIdle();
            Assert.That(() => _fade.Sync(Step), Is.Not.AllocatingGCMemory());
        }

        /// <summary>The whole fade: the old picture darkens, one black frame, one black frame with the new map, the new place lights up.</summary>
        [Test]
        public void Switch_DarkensThenOpensInTheBlackThenLightsUp()
        {
            Watch(_inField);

            foreach (float darkness in new[] { 0.25f, 0.5f, 0.75f, 1f })
            {
                Frame();
                Assert.That(_fade.Darkness, Is.EqualTo(darkness).Within(Near));
                Assert.That(_fade.HoldsMap, Is.True, "the new map waits, the first black frame too");
                AssertPictureUp();
            }

            Frame();
            Assert.That(_fade.HoldsMap, Is.False, "the new map is drawn");
            Assert.That(_fade.Darkness, Is.EqualTo(1f), "under full black");
            AssertVeil(1f);

            for (int i = 1; i < 8; i++)
            {
                Frame();
                Assert.That(_fade.Darkness, Is.EqualTo(1f - (i / 8f)).Within(Near));
                Assert.That(_rig.Scene.Camera.cullingMask, Is.Not.Zero, "the live field is drawn");
            }

            Frame();
            AssertIdle();
        }

        /// <summary>The frame the new map is built in is long; so may the first one be. Neither jumps over the fade.</summary>
        [Test]
        public void LongFrame_MovesByTheMostOneFrameMay()
        {
            Watch(_inField);

            Frame(seconds: 5f);

            Assert.That(_fade.Darkness, Is.EqualTo(0.25f).Within(Near));
        }

        [Test]
        public void NoTime_Stays()
        {
            Watch(_inField);
            Frame();

            Frame(seconds: 0f);

            Assert.That(_fade.Darkness, Is.EqualTo(0.25f).Within(Near));
        }

        [Test]
        public void BetweenVillageAndLocation_VillageTimes_EitherWay()
        {
            _rig.Config.VillageFade = new FadeTimes { OutSeconds = 2 * Step, InSeconds = 2 * Step };

            Watch(_inField);
            Frame();
            Assert.That(_fade.Darkness, Is.EqualTo(0.5f).Within(Near), "out of the village");
            Finish();

            Watch(Entity.Null);
            Frame();
            Assert.That(_fade.Darkness, Is.EqualTo(0.5f).Within(Near), "into the village");
        }

        [Test]
        public void BetweenLocations_LocationTimes()
        {
            Watch(_inField);
            Finish();
            _rig.Config.VillageFade = new FadeTimes { OutSeconds = 10f, InSeconds = 10f };

            Watch(_inCellar);
            Frame();

            Assert.That(_fade.Darkness, Is.EqualTo(0.25f).Within(Near));
        }

        [Test]
        public void AnotherGroupInTheSameLocation_NoFade()
        {
            var second = SendTo("field");
            Watch(_inField);
            Finish();

            Watch(second);
            Frame();

            Assert.That(_watched.Group, Is.EqualTo(second), "precondition: the other group is watched");
            AssertIdle();
        }

        /// <summary>The place is the same though its map is drawn anew: <see cref="WatchedLocation.Changed"/> alone is no switch.</summary>
        [Test]
        public void ContentReadAgain_NoFade()
        {
            var content = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _sim.EntityManager.DestroyEntity(content.GetSingletonEntity());
            _replacement = new ContentBlobBuilder().Build(new TestContent().Create());
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new ContentDatabase { Blob = _replacement });

            Frame();

            Assert.That(_watched.Changed, Is.True, "precondition: read again");
            AssertIdle();
        }

        [Test]
        public void SwitchWhileDarkening_GoesOnToTheNewest()
        {
            Watch(_inField);
            Frame();
            Frame();

            Watch(_inCellar);
            Frame();

            Assert.That(_fade.Darkness, Is.EqualTo(0.75f).Within(Near), "not from the start again");
            Assert.That(_fade.HoldsMap, Is.True);
            AssertPictureUp();
            Frame();
            Frame();
            Assert.That(_fade.HoldsMap, Is.False, "the place between never shows");
        }

        /// <summary>Back to where it came from before it was dark: it still goes through the dark, its map is gone.</summary>
        [Test]
        public void SwitchBackWhileDarkening_StillThroughTheDark()
        {
            Watch(_inField);
            Frame();

            Watch(Entity.Null);
            Frame();

            Assert.That(_fade.Darkness, Is.EqualTo(0.5f).Within(Near));
            Assert.That(_fade.HoldsMap, Is.True);
        }

        [Test]
        public void SwitchInTheFirstBlackFrame_OpensAtOnce()
        {
            Watch(_inField);
            for (int i = 0; i < 4; i++)
            {
                Frame();
            }

            Watch(_inCellar);
            Frame();

            Assert.That(_fade.HoldsMap, Is.False, "black was on the screen already");
            AssertVeil(1f);
        }

        [Test]
        public void SwitchWhileLighting_DarkensFromWhereItIs()
        {
            Watch(_inField);
            for (int i = 0; i < 9; i++)
            {
                Frame();
            }

            Assert.That(_fade.Darkness, Is.EqualTo(0.5f).Within(Near), "precondition: half lit");

            Watch(_inCellar);
            Frame();

            Assert.That(_fade.Darkness, Is.EqualTo(0.75f).Within(Near));
            AssertPictureUp();
        }

        [Test]
        public void ManySwitches_NeverLighterOnTheWayAndEndsLit()
        {
            float before = 0f;
            for (int i = 0; i < 4; i++)
            {
                Watch(i % 2 == 0 ? _inField : _inCellar);
                Frame();
                Assert.That(_fade.Darkness, Is.GreaterThan(before));
                before = _fade.Darkness;
            }

            Finish();
            Assert.That(_watched.Index, Is.EqualTo(IndexOf(_inCellar)), "the newest");
            Assert.That(_renderer.Drawn, Is.EqualTo(1), "the place it left; those between were never seen");
        }

        /// <summary>Both times 0: today's cut, and no picture is taken for it.</summary>
        [Test]
        public void NoTimes_Cut()
        {
            _rig.Config.VillageFade = default;

            Watch(_inField);
            Frame();

            AssertIdle();
        }

        /// <summary>A cut to black on the way out still has its black frame before the long one.</summary>
        [Test]
        public void NoTimeOut_BlackAtOnceThenOpens()
        {
            _rig.Config.VillageFade = new FadeTimes { OutSeconds = 0f, InSeconds = InSeconds };

            Watch(_inField);
            Frame();
            Assert.That(_fade.Darkness, Is.EqualTo(1f));
            Assert.That(_renderer.Drawn, Is.Zero, "nothing to darken, so no picture is taken");
            Assert.That(_fade.HoldsMap, Is.True);

            Frame();
            Assert.That(_fade.HoldsMap, Is.False);
        }

        /// <summary>The game's start: the screen was black, so the first place comes out of the dark, its map at once.</summary>
        [Test]
        public void FirstPlace_OutOfTheDark()
        {
            using var sim = new SimTestWorld(decisions: false);
            var watched = new WatchedLocation(sim.World);
            using var curtain = new FieldCurtain(_rig.Scene, _rig.Destroyer, _renderer);
            var fade = new SwitchFade(sim.World, watched, curtain, _rig.Config);
            watched.Refresh();
            fade.Sync(Step);
            Assert.That(fade.IsRunning, Is.False, "nothing is watched before the first tick");

            sim.Tick();
            watched.Refresh();
            fade.Sync(Step);

            Assert.That(fade.Darkness, Is.EqualTo(1f));
            Assert.That(fade.HoldsMap, Is.False);
        }

        /// <summary>The new place's first frame is black still, so another switch then only opens the newer one.</summary>
        [Test]
        public void SwitchWhileOpening_OpensTheNewest()
        {
            Watch(_inField);
            for (int i = 0; i < 5; i++)
            {
                Frame();
            }

            Assert.That(_fade.Darkness, Is.EqualTo(1f), "precondition: the new map's first frame");
            Assert.That(_fade.HoldsMap, Is.False, "precondition: the new map's first frame");

            Watch(_inCellar);
            Frame();

            Assert.That(_fade.HoldsMap, Is.False);
            AssertVeil(1f);
            Assert.That(_renderer.Drawn, Is.EqualTo(1), "no picture of black");
        }

        /// <summary>The fade switched off, or a pair of places that has none, in the middle of a fade: nothing of it is left.</summary>
        [Test]
        public void CutWhileDarkening_EndsTheFade()
        {
            Watch(_inField);
            Frame();
            Assert.That(_fade.IsRunning, Is.True, "precondition: on its way");
            _rig.Config.LocationFade = default;

            Watch(_inCellar);
            Frame();

            AssertIdle();
        }

        /// <summary>The pipeline breaks: said once, and the fade goes on through plain black to the new place.</summary>
        [Test]
        public void PictureFails_GoesOnThroughBlack()
        {
            _renderer.Fails = true;
            Watch(_inField);
            LogAssert.Expect(LogType.Exception, new Regex(FakeCameraRenderer.Failure));

            Frame();

            Assert.That(_fade.HoldsMap, Is.True);
            Assert.That(Image().color, Is.EqualTo(Color.black));
            Finish();
        }

        /// <summary>
        /// In the editor changed content is gone for a while, and another place can't be read then. It gets dark and stays so: the
        /// darkness doesn't jump when the place is there.
        /// </summary>
        [Test]
        public void ContentMissing_BlackUntilThePlaceIsRead()
        {
            Watch(_inField);
            Finish();
            var content = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _sim.EntityManager.DestroyEntity(content.GetSingletonEntity());
            // The simulation needs the content for its ticks, so the watch moves without one.
            var observed = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<ObservedGroup>());
            observed.SetSingleton(new ObservedGroup { Group = _inCellar });

            Frame();
            Assert.That(_watched.IsLocation || _watched.IsHub, Is.False, "precondition: no place can be read");
            Assert.That(_fade.Darkness, Is.EqualTo(0.25f).Within(Near));
            for (int i = 0; i < 20; i++)
            {
                Frame();
            }

            Assert.That(_fade.Darkness, Is.EqualTo(1f));
            Assert.That(_fade.HoldsMap, Is.True);

            _replacement = new ContentBlobBuilder().Build(new TestContent().Create());
            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), new ContentDatabase { Blob = _replacement });
            Frame();

            Assert.That(_watched.IsLocation, Is.True, "precondition: the place is read");
            Assert.That(_fade.HoldsMap, Is.False);
            AssertVeil(1f);
            Finish();
        }

        /// <summary>
        /// The first tick watches the village before the save is loaded, and the place the save watches is only asked for by the load:
        /// the village is never lit on the way.
        /// </summary>
        [Test]
        public void SaveWatchesALocation_BlackUntilItIsWatched()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hold = sim.EntityManager.CreateEntity(typeof(CommandHold));
            var watched = new WatchedLocation(sim.World);
            using var curtain = new FieldCurtain(_rig.Scene, _rig.Destroyer, _renderer);
            var fade = new SwitchFade(sim.World, watched, curtain, _rig.Config);
            var group = sim.CreateGroup(sim.Hire("saved", "warrior"));
            sim.SendGroup(group, "field");
            sim.Tick();
            Assert.That(sim.EntityManager.CreateEntityQuery(typeof(CommandHold)).IsEmpty, Is.False, "precondition: still loading");

            for (int i = 0; i < 20; i++)
            {
                Draw();
                Assert.That(fade.Darkness, Is.EqualTo(1f), "while it loads");
                Assert.That(fade.HoldsMap, Is.True, "no map of a village that is left at once");
            }

            Assert.That(watched.IsHub, Is.True, "precondition: the village until then");
            sim.EntityManager.DestroyEntity(hold);
            Draw();
            Draw();
            Assert.That(fade.HoldsMap, Is.True, "loaded, but no tick has taken the watch yet");

            sim.Observe(group);
            Draw();

            Assert.That(watched.IsLocation, Is.True, "precondition: the saved watch");
            Assert.That(fade.Darkness, Is.EqualTo(1f));
            Assert.That(fade.HoldsMap, Is.False);

            void Draw()
            {
                watched.Refresh();
                fade.Sync(Step);
            }
        }

        /// <summary>Loaded, and the save watches nothing: the village itself comes out of the dark.</summary>
        [Test]
        public void SaveWatchesTheVillage_LitATickAfterTheLoad()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hold = sim.EntityManager.CreateEntity(typeof(CommandHold));
            var watched = new WatchedLocation(sim.World);
            using var curtain = new FieldCurtain(_rig.Scene, _rig.Destroyer, _renderer);
            var fade = new SwitchFade(sim.World, watched, curtain, _rig.Config);
            sim.Tick();
            watched.Refresh();
            fade.Sync(Step);
            sim.EntityManager.DestroyEntity(hold);
            watched.Refresh();
            fade.Sync(Step);
            Assert.That(fade.HoldsMap, Is.True, "precondition: no tick since the load");

            sim.Tick();
            watched.Refresh();
            fade.Sync(Step);

            Assert.That(fade.HoldsMap, Is.False);
            Assert.That(fade.Darkness, Is.EqualTo(1f));
        }

        private Entity SendTo(string locationKey)
        {
            var group = _sim.CreateGroup(_sim.Hire(locationKey, "warrior"));
            _sim.SendGroup(group, locationKey);
            _sim.Tick();
            return group;
        }

        private int IndexOf(Entity group)
        {
            var location = _sim.EntityManager.GetComponentData<Group>(group).Location;
            return _sim.EntityManager.GetComponentData<Location>(location).Index;
        }

        /// <summary>As the player's click: watched from the next tick on.</summary>
        private void Watch(Entity group)
        {
            _sim.Observe(group);
            _sim.Tick();
        }

        private void Frame(float seconds = Step)
        {
            _watched.Refresh();
            _fade.Sync(seconds);
        }

        private void Finish()
        {
            for (int i = 0; i < 100 && (i == 0 || _fade.IsRunning); i++)
            {
                Frame();
            }

            AssertIdle();
        }

        private void AssertIdle()
        {
            Assert.That(_fade.IsRunning, Is.False);
            Assert.That(_fade.HoldsMap, Is.False);
            Assert.That(_fade.Darkness, Is.Zero);
            Assert.That(_curtain.IsShown, Is.False);
            Assert.That(_curtain.Picture == null, Is.True);
            Assert.That(_rig.Scene.Camera.cullingMask, Is.Not.Zero);
        }

        /// <summary>The curtain covers the field whole: nothing of the new place shows through.</summary>
        private void AssertPictureUp()
        {
            Assert.That(_curtain.IsShown, Is.True);
            Assert.That(Image().color.a, Is.EqualTo(1f));
            Assert.That(_rig.Scene.Camera.cullingMask, Is.Zero, "and the camera draws nothing under it");
        }

        private void AssertVeil(float alpha)
        {
            Assert.That(_curtain.IsShown, Is.True);
            Assert.That(Image().color, Is.EqualTo(new Color(0f, 0f, 0f, alpha)));
            Assert.That(_rig.Scene.Camera.cullingMask, Is.Not.Zero);
        }

        private RawImage Image()
        {
            var image = _rig.Scene.GetComponentInChildren<RawImage>(true);
            return image != null ? image : throw new InvalidOperationException("the curtain has an image");
        }
    }
}
