using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Cinemachine;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class CameraRigTests
    {
        // The test content's locations in order: field, cellar, arena, hub.
        private const int CellarIndex = 1;

        private const float FrameSeconds = 0.01f;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private IsoProjection _projection = null!;
        private UnitViews _units = null!;
        private Bodies _bodies = null!;
        private Selection _selection = null!;
        private CameraRig _camera = null!;
        private Entity _hero;
        private readonly System.Collections.Generic.List<Object> _created = new System.Collections.Generic.List<Object>();
        // The field's outline, a rectangle until a test rounds it.
        private LocationEdges _fieldEdges = null!;
        private BlobAssetReference<ContentBlob> _rebaked;
        private float _now = 100f;
        // How long the camera's next frames are, in real time, and how fast the game goes in them.
        private float _frame;
        private float _speed;
        // What was expected of the last frame's picture before the camera moved.
        private Rect _screenAhead;

        [SetUp]
        public void CreateWorld()
        {
            // One fixture object runs all the tests.
            _frame = FrameSeconds;
            _speed = 1f;
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            // Off identity, so a view position (view root space) and the target position (world space) differ.
            _rig.Scene.ViewRoot.position = new Vector3(3f, -2f, 0f);
            _rig.Scene.ViewRoot.localScale = new Vector3(2f, 2f, 1f);
            // Damped, as the follow camera of Main.unity.
            _rig.Scene.FollowCamera.gameObject.AddComponent<CinemachinePositionComposer>();
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _units = _rig.CreateUnitViews(_sim, _watched, _clock, _projection, out _bodies);
            _selection = new Selection(_sim.World, _watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            _camera = new CameraRig(_rig.Scene, _rig.Config, _selection, _units, _watched, _projection, PlainLocations());
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _bodies.Dispose();
            _rig.Dispose();
            _sim.Dispose();
            if (_rebaked.IsCreated)
            {
                _rebaked.Dispose();
            }

            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Sync_TargetFollowsSelectedView()
        {
            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick();
            Draw(alpha: 1f);
            _sim.Tick();

            Draw(alpha: 0.5f);

            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");
            Assert.That(_units.TryGetViewPosition(_hero, out var viewPosition), Is.True);
            var expected = _rig.Scene.ViewRoot.TransformPoint(viewPosition);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, view at {expected}");
            Assert.That(Vector3.Distance(viewPosition, expected), Is.GreaterThan(0.1f), "precondition: the view root is not at identity");
        }

        [Test]
        public void NoSelection_TargetStays()
        {
            Draw(alpha: 1f);
            var followed = _rig.Scene.CameraTarget.position;
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");

            // The lone hero dies in the field: the watch stays on it, with nobody to select.
            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            Draw(alpha: 1f);

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(followed));
        }

        [Test]
        public void EnterHubView_CameraAtEntry_NotFollowing()
        {
            _sim.Tick();
            Draw(alpha: 1f);
            Assert.That(_camera.IsFollowing, Is.True, "precondition: following the hero in the field");

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(alpha: 1f);

            Assert.That(_watched.IsHub, Is.True, "precondition: the hub view");
            AssertTargetAtHubEntry();
            Assert.That(_camera.IsFollowing, Is.False, "the camera is free in the village");

            _camera.Follow();
            Draw(alpha: 1f);

            Assert.That(_camera.IsFollowing, Is.False, "Follow does nothing in the village");
            AssertTargetAtHubEntry();
        }

        [Test]
        public void HubView_SelectionChange_DoesNotFollow()
        {
            var resting = _sim.Hire("resting", "warrior");
            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(alpha: 1f);
            _camera.Pan(new Vector2(40f, -20f));
            var panned = _rig.Scene.CameraTarget.position;

            Assert.That(_selection.TrySelect(resting), Is.True, "precondition: a character in the hub is selected");
            Draw(alpha: 1f);

            Assert.That(_camera.IsFollowing, Is.False);
            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(panned), "the camera stays where the player put it");
        }

        [Test]
        public void Zoom_StartsAtDefault()
        {
            Assert.That(_camera.CurrentZoom, Is.EqualTo(_rig.Config.DefaultZoom));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(_rig.Config.DefaultZoom));
        }

        [Test]
        public void Zoom_ChangesByStep()
        {
            _camera.Zoom(2f);

            float expected = _rig.Config.DefaultZoom + 2f * _rig.Config.ZoomStep;
            Assert.That(_camera.CurrentZoom, Is.EqualTo(expected));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(expected));
        }

        [Test]
        public void Zoom_Clamped()
        {
            _camera.Zoom(100f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(_rig.Config.MaxZoom));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(_rig.Config.MaxZoom));

            _camera.Zoom(-100f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(_rig.Config.MinZoom));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(_rig.Config.MinZoom));
        }

        [Test]
        public void Pan_DetachesAndMovesTargetAgainstDrag()
        {
            // Far from the map's edges, so nothing stops the pan.
            DrawHeroInTheMiddle();
            Assert.That(_camera.IsFollowing, Is.True, "precondition: following at the start");
            _rig.Config.PanSpeed = 2f;
            _rig.Scene.Camera.orthographicSize = 6f;
            var camera = _rig.Scene.Camera;
            Assert.That(camera.pixelHeight, Is.EqualTo(720), "precondition: the camera renders 720 pixels high");
            var start = _rig.Scene.CameraTarget.position;

            _camera.Pan(new Vector2(90f, 0f));

            // 90 pixels of a 720-pixel-high view that shows 2 × 6 world units, at twice the speed.
            float expectedShift = 90f * 2f * 6f / 720f * 2f;
            var expected = start - new Vector3(expectedShift, 0f, 0f);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, expected {expected}");
            Assert.That(_camera.IsFollowing, Is.False);
        }

        [Test]
        public void Panned_SyncLeavesTargetWhereItIs()
        {
            Draw(alpha: 1f);
            _camera.Pan(new Vector2(40f, -20f));
            var panned = _rig.Scene.CameraTarget.position;

            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick(3);
            Draw(alpha: 1f);

            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(panned));
        }

        [Test]
        public void Follow_SyncReturnsToSelectedView()
        {
            Draw(alpha: 1f);
            _camera.Pan(new Vector2(40f, -20f));

            _camera.Follow();
            Draw(alpha: 1f);

            Assert.That(_camera.IsFollowing, Is.True);
            AssertTargetOnView(_hero);
        }

        [Test]
        public void SelectionChanged_FollowsAgain()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            Draw(alpha: 1f);
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");
            _camera.Pan(new Vector2(40f, -20f));

            // Watching another group selects its character.
            _sim.Observe(otherGroup);
            Draw(alpha: 1f);

            Assert.That(_selection.Selected, Is.EqualTo(other));
            Assert.That(_camera.IsFollowing, Is.True);
            AssertTargetOnView(other);
        }

        /// <summary>One edge of the 20x20 field at a time, the other axis untouched.</summary>
        [TestCase(-30f, 0f)]
        [TestCase(30f, 0f)]
        [TestCase(0f, -30f)]
        [TestCase(0f, 30f)]
        public void Pan_PastAnEdge_StopsAtIt(float x, float y)
        {
            DrawHeroInTheMiddle();
            var start = TargetLocal();

            PanBy(new float2(x, y));

            AssertTargetAt(math.clamp(start + new float2(x, y), float2.zero, _watched.Size));
            Assert.That(_camera.IsFollowing, Is.False);

            Draw(alpha: 1f);

            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "the picture's middle is at the edge too");
        }

        /// <summary>The field's corners are rounded: straight at one the camera stops at its arc, and along it the camera slides.</summary>
        [Test]
        public void Pan_IntoACutCorner_StopsAtTheArc()
        {
            _fieldEdges.SideRadius = 8f;
            _fieldEdges.EndRadius = 3f;
            DrawHeroInTheMiddle();
            var outline = _fieldEdges.OutlineOf(_watched.Size);

            PanBy(new float2(0f, 8f) - TargetLocal() + new float2(-40f, 52f));

            // The left corner's arc, its center 8 cells from both sides; past it at 45 degrees from there.
            var center = new float2(8f, _watched.Size.y - 8f);
            Assert.That(outline.Distance(TargetLocal()), Is.EqualTo(0f).Within(1e-3f), $"on the outline, at {TargetLocal()}");
            Assert.That(math.distance(TargetLocal(), center), Is.EqualTo(8f).Within(1e-3f), "on the arc");

            PanBy(new float2(-3f, -3f));

            Assert.That(outline.Distance(TargetLocal()), Is.EqualTo(0f).Within(1e-3f), "along it");
            Assert.That(TargetLocal().y, Is.LessThan(17f), "it slid");
        }

        /// <summary>A unit may still stand past an arc; the camera goes with it there.</summary>
        [Test]
        public void HeroInACutCorner_FollowedThere()
        {
            _fieldEdges.SideRadius = 8f;
            _sim.Teleport(_hero, new float2(0.7f, 19.3f));
            _sim.Tick();

            Draw(alpha: 1f);

            Assert.That(_fieldEdges.OutlineOf(_watched.Size).Distance(TargetLocal()), Is.GreaterThan(1f), "precondition: past the arc");
            AssertTargetOnView(_hero);
        }

        /// <summary>A drag that starts while the followed unit stands past an arc moves the picture by the drag only: no jump, and no way farther out.</summary>
        [Test]
        public void Pan_FromPastTheArc_NoJump_NoFartherOut()
        {
            _fieldEdges.SideRadius = 8f;
            _sim.Teleport(_hero, new float2(0.7f, 19.3f));
            _sim.Tick();
            Draw(alpha: 1f);
            var start = TargetLocal();
            Assert.That(_fieldEdges.OutlineOf(_watched.Size).Distance(start), Is.GreaterThan(1f), "precondition: past the arc");

            // One small step toward the map.
            var step = new float2(0.1f, -0.1f);
            PanBy(step);
            AssertTargetAt(start + step);

            // Straight out from the arc's center, (8, 12): it stays as far out as it is.
            var center = new float2(8f, _watched.Size.y - 8f);
            float farthest = math.distance(TargetLocal(), center);
            PanBy(new float2(-30f, 30f));
            Assert.That(math.distance(TargetLocal(), center), Is.EqualTo(farthest).Within(1e-3f), $"no farther out, at {TargetLocal()}");

            // Once over the map it is held at the outline again.
            PanBy(new float2(5f, -5f));
            PanBy(new float2(-30f, 30f));
            Assert.That(math.distance(TargetLocal(), center), Is.EqualTo(8f).Within(1e-3f), $"on the arc, at {TargetLocal()}");
        }

        [Test]
        public void Pan_AlongAnEdge_Slides()
        {
            DrawHeroInTheMiddle();
            var start = TargetLocal();

            PanBy(new float2(-30f, 3f));
            PanBy(new float2(-1f, 2f));

            AssertTargetAt(new float2(0f, start.y + 5f));
        }

        [Test]
        public void Pan_BackFromTheEdge_MovesAtOnce()
        {
            DrawHeroInTheMiddle();
            var start = TargetLocal();
            PanBy(new float2(-30f, 0f));

            PanBy(new float2(2f, 0f));

            AssertTargetAt(new float2(2f, start.y));
        }

        [Test]
        public void HubView_PanStopsAtTheVillagesEdge()
        {
            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(alpha: 1f);
            Assert.That(_watched.IsHub, Is.True, "precondition: the hub view");

            PanBy(new float2(3f, 30f));

            AssertTargetAt(new float2(_watched.Entry.x + 3f, _watched.Size.y));
        }

        [Test]
        public void NoMap_PanFree()
        {
            Assert.That(_watched.IsLocation || _watched.IsHub, Is.False, "precondition: nothing is drawn yet");
            var start = TargetLocal();

            PanBy(new float2(-30f, 40f));

            AssertTargetAt(start + new float2(-30f, 40f));
        }

        /// <summary>The hero's group is followed in the field; the group watched next lies wiped out in the cellar.</summary>
        [Test]
        public void LocationChange_NobodyAlive_CameraAtTheBody()
        {
            var body = new float2(8.5f, 3.5f);
            var wiped = WipedInCellar(body);
            DrawHeroInTheMiddle();

            _sim.Observe(wiped);
            Draw(alpha: 1f);

            Assert.That(_watched.Index, Is.EqualTo(CellarIndex), "precondition: the cellar is watched");
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null), "precondition: nobody is alive there");
            AssertTargetAt(body);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "the picture is there at once");

            PanBy(new float2(-4f, 2f));
            Draw(alpha: 1f);

            AssertTargetAt(body + new float2(-4f, 2f));
        }

        /// <summary>The members died far apart: the camera is over a body, not over the empty ground between them.</summary>
        [Test]
        public void LocationChange_BodiesApart_CameraAtTheFirstMembers()
        {
            var first = new float2(9.5f, 8.5f);
            var wiped = WipedInCellar(first, new float2(2.5f, 9.5f));
            DrawHeroInTheMiddle();

            _sim.Observe(wiped);
            Draw(alpha: 1f);

            Assert.That(_bodies.Count, Is.EqualTo(2), "precondition: both bodies are drawn");
            AssertTargetAt(first);
        }

        /// <summary>The group's first member lies dead in the cellar, the second is alive there: the living one is followed.</summary>
        [Test]
        public void LocationChange_FirstMemberDead_CameraOnTheLivingOne()
        {
            var fallen = _sim.Hire("fallen", "warrior");
            var living = _sim.Hire("living", "warrior");
            var group = _sim.CreateGroup(fallen, living);
            _sim.SendGroup(group, "cellar");
            _sim.Teleport(fallen, new float2(8.5f, 3.5f));
            _sim.Teleport(living, new float2(2.5f, 9.5f));
            _sim.RequestDamage(fallen, 100000);
            _sim.Tick();
            DrawHeroInTheMiddle();

            _sim.Observe(group);
            Draw(alpha: 1f);

            Assert.That(_bodies.Count, Is.EqualTo(1), "precondition: the dead member's body is drawn");
            Assert.That(_selection.Selected, Is.EqualTo(living), "precondition: the living member is selected");
            AssertTargetOnView(living);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "the picture is there at once");
        }

        /// <summary>
        /// Recalled and sent on between two frames, the group keeps its selected character: the place the player panned to
        /// was the other map's, so the camera follows again.
        /// </summary>
        [Test]
        public void LocationChange_SameSelected_PannedCameraFollowsAgain()
        {
            DrawHeroInTheMiddle();
            PanBy(new float2(8f, 8f));
            var group = _watched.Group;

            _sim.Recall(group);
            _sim.SendGroup(group, "cellar");
            _sim.Observe(group);
            Draw(alpha: 1f);

            Assert.That(_watched.Index, Is.EqualTo(CellarIndex), "precondition: the cellar is watched");
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the same character is selected");
            Assert.That(_camera.IsFollowing, Is.True);
            AssertTargetOnView(_hero);
        }

        [Test]
        public void HubViewToLocation_NobodyAlive_CameraAtTheBody()
        {
            var body = new float2(8.5f, 3.5f);
            var wiped = WipedInCellar(body);
            _sim.Observe(Entity.Null);
            Draw(alpha: 1f);
            PanBy(new float2(4f, 5f));
            Assert.That(_watched.IsHub, Is.True, "precondition: the hub view");

            _sim.Observe(wiped);
            Draw(alpha: 1f);

            Assert.That(_watched.Index, Is.EqualTo(CellarIndex), "precondition: the cellar is watched");
            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null), "precondition: nobody is alive there");
            AssertTargetAt(body);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "the picture is there at once");
        }

        /// <summary>The camera of a smaller map never shows a middle left over from the last one.</summary>
        [Test]
        public void LocationChange_LivingHero_PictureOnItAtOnce()
        {
            var (other, group) = LivingInCellar();
            DrawHeroInTheMiddle();

            _sim.Observe(group);
            Draw(alpha: 1f);

            Assert.That(_selection.Selected, Is.EqualTo(other), "precondition: the cellar's character is selected");
            AssertTargetOnView(other);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f));
        }

        /// <summary>A switch while the camera still glides to a character newly selected in the field.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void PlaceChange_InTheMiddleOfAGlide_PictureOnTargetAtOnce(bool isToHub)
        {
            var (_, cellarGroup) = LivingInCellar();
            var (_, fieldGroup) = LivingInField();
            DrawHeroInTheMiddle();
            _sim.Observe(fieldGroup);
            Draw(alpha: 1f);
            Assert.That(PictureOffTarget(), Is.GreaterThan(1f), "precondition: the camera glides");

            _sim.Observe(isToHub ? Entity.Null : cellarGroup);
            Draw(alpha: 1f);

            Assert.That(isToHub ? _watched.IsHub : _watched.Index == CellarIndex, Is.True, "precondition: another place is watched");
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f));
        }

        /// <summary>With no glide times the follow camera's damping alone brings the camera there.</summary>
        [Test]
        public void SelectionChanged_NoGlideTimes_Damped()
        {
            var (other, group) = LivingInField();
            DrawHeroInTheMiddle();
            var start = Picture();

            _sim.Observe(group);
            Draw(alpha: 1f);

            AssertTargetOnView(other);
            float whole = Vector2.Distance(start, _rig.Scene.CameraTarget.position);
            Assert.That(PictureOffTarget(), Is.GreaterThan(0.5f * whole).And.LessThan(whole), "on its way");

            for (int frame = 0; frame < 5f / FrameSeconds; frame++)
            {
                Draw(alpha: 1f);
            }

            Assert.That(PictureOffTarget(), Is.LessThan(0.05f), "and there in the end");
        }

        [TestCase(0f, 0.2f)]
        [TestCase(25f, 0.3f)]
        [TestCase(50f, 0.4f)]
        [TestCase(100f, 0.6f)]
        [TestCase(300f, 0.6f)]
        public void GlideTimes_LongerTheFartherAway(float cells, float expected)
        {
            var times = new GlideTimes { NearSeconds = 0.2f, FarSeconds = 0.6f, FarDistance = 100f };
            Assert.That(times.SecondsFor(cells), Is.EqualTo(expected).Within(1e-5f));
        }

        [Test]
        public void SelectionChanged_GlidesInItsTime_SlowAtBothEnds()
        {
            var (other, group) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.2f);
            var start = Picture();

            _sim.Observe(group);
            var steps = PictureSteps(20);

            AssertTargetOnView(other);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "the camera is there with its target");
            float whole = Vector2.Distance(start, Picture());
            Assert.That(steps.Sum(), Is.EqualTo(whole).Within(0.01f * whole), "straight there");
            Assert.That(steps.Take(10).Sum(), Is.EqualTo(0.5f * whole).Within(0.02f * whole), "half the way in half the time");
            Assert.That(steps[0], Is.LessThan(0.2f * steps[9]), "slow at the start");
            Assert.That(steps[19], Is.LessThan(0.2f * steps[10]), "and at the end");
            Assert.That(PictureSteps(5).Max(), Is.LessThan(1e-3f), "nothing left to catch up");
        }

        /// <summary>The end of the glide is no event: the camera goes on after the walking character as it does without a glide.</summary>
        [Test]
        public void Glide_ToAWalkingCharacter_EndsInTheFollowing()
        {
            var (other, group) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.1f);
            Assert.That(_units.TryGetViewPosition(other, out var start), Is.True, "precondition: drawn before the glide");
            _sim.OrderMove(other, new float2(18.5f, 16.5f));
            _sim.Tick(2);
            _sim.Observe(group);
            for (int frame = 0; frame < 10; frame++)
            {
                _sim.Tick();
                Draw(alpha: 1f);
                Assert.That(_selection.Selected, Is.EqualTo(other), "precondition: the other one is selected");
            }

            AssertTargetOnView(other);
            float walkedInTheGlide = Vector2.Distance(_rig.Scene.ViewRoot.TransformPoint(start), _rig.Scene.CameraTarget.position);
            Assert.That(PictureOffTarget(), Is.LessThan(walkedInTheGlide), "it trails no more than the character's own way");
            for (int frame = 0; frame < 10; frame++)
            {
                var target = _rig.Scene.CameraTarget.position;
                var picture = Picture();
                _sim.Tick();
                Draw(alpha: 1f);

                AssertTargetOnView(other);
                var walked = (Vector2)(_rig.Scene.CameraTarget.position - target);
                Assert.That(walked.magnitude, Is.GreaterThan(0.01f), "precondition: it still walks");
                var step = Picture() - picture;
                Assert.That(step.magnitude, Is.LessThan(walked.magnitude + 1e-3f), "never faster than the character");
                Assert.That(Vector2.Dot(step, walked), Is.GreaterThan(0f), "and never back");
            }
        }

        /// <summary>The camera trails a hero who walks; in a paused game nothing but the glide could take that up.</summary>
        [Test]
        public void PausedGame_GlidesAllTheWay()
        {
            var (other, group) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.1f);
            _sim.OrderMove(_hero, new float2(10.5f, 2.5f));
            for (int frame = 0; frame < 5; frame++)
            {
                _sim.Tick();
                Draw(alpha: 1f);
            }

            Assert.That(PictureOffTarget(), Is.GreaterThan(0.1f), "precondition: the camera trails the hero");
            _speed = 0f;
            _sim.Observe(group);
            Assert.That(PictureSteps(1)[0], Is.LessThan(1f), "from where it looked");
            PictureSteps(9);

            AssertTargetOnView(other);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f));
        }

        [Test]
        public void SelectionChanged_InTheMiddleOfAGlide_GoesOnFromThere()
        {
            var (_, group) = LivingInField();
            DrawHeroInTheMiddle();
            var heroGroup = _watched.Group;
            GlideFor(0.2f);
            _sim.Observe(group);
            float fastest = PictureSteps(10).Max();

            _sim.Observe(heroGroup);
            var steps = PictureSteps(20);

            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: back to the hero");
            Assert.That(steps.Max(), Is.LessThan(fastest), "no jump: half the way in the same time");
            AssertTargetOnView(_hero);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f));
        }

        [Test]
        public void Pan_InTheMiddleOfAGlide_EndsIt()
        {
            var (_, group) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.2f);
            _sim.Observe(group);
            PictureSteps(10);
            var before = TargetLocal();

            PanBy(new float2(1f, 0f));

            AssertTargetAt(before + new float2(1f, 0f));
            PictureSteps(1);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "the picture went with it");
            Assert.That(PictureSteps(5).Max(), Is.LessThan(1e-3f), "and stays");
            Assert.That(_camera.IsFollowing, Is.False);
        }

        /// <summary>Also when both come between two frames.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void FollowAfterAPan_GlidesBack(bool isDrawnBetween)
        {
            DrawHeroInTheMiddle();
            GlideFor(0.2f);
            PanBy(new float2(6f, 0f));
            if (isDrawnBetween)
            {
                Draw(alpha: 1f);
            }

            float whole = Vector2.Distance(Picture(), _rig.Scene.ViewRoot.TransformPoint(HeroView()));
            _camera.Follow();
            var steps = PictureSteps(20);

            Assert.That(whole, Is.GreaterThan(1f), "precondition: away from the hero");
            Assert.That(steps[0], Is.LessThan(0.05f * whole), "no jump");
            Assert.That(steps.Max(), Is.LessThan(0.1f * whole));
            AssertTargetOnView(_hero);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f));
        }

        [Test]
        public void SelectedDies_GlidesToTheNextMember()
        {
            var next = _sim.Hire("next", "warrior");
            var fallen = _sim.Hire("fallen", "warrior");
            var group = _sim.CreateGroup(fallen, next);
            _sim.SendGroup(group, "field");
            _sim.Teleport(fallen, new float2(4.5f, 10.5f));
            _sim.Teleport(next, new float2(14.5f, 10.5f));
            _sim.Observe(group);
            Draw(alpha: 1f);
            Assert.That(_selection.Selected, Is.EqualTo(fallen), "precondition: the first member is selected");
            GlideFor(0.2f);
            var start = Picture();

            _sim.RequestDamage(fallen, 100000);
            _sim.Tick();
            var steps = PictureSteps(20);

            Assert.That(_selection.Selected, Is.EqualTo(next));
            AssertTargetOnView(next);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f));
            Assert.That(steps.Max(), Is.LessThan(0.1f * Vector2.Distance(start, Picture())), "no jump");
        }

        /// <summary>The nearest zoom and the whole way in one frame, so the step is longer than half the screen: what it shows was expected all the same.</summary>
        [Test]
        public void FarGlide_AtTheNearestZoom_ShowsOnlyWhatWasExpected()
        {
            var (_, group) = LivingInField();
            DrawHeroInTheMiddle();
            _rig.Scene.Camera.orthographicSize = _rig.Config.MinZoom;
            _rig.Scene.FollowCamera.Lens.OrthographicSize = _rig.Config.MinZoom;
            GlideFor(FrameSeconds);
            var half = _rig.Scene.ScreenRect().size * 0.5f;
            _sim.Observe(group);
            float longest = 0f;
            for (int frame = 0; frame < 5; frame++)
            {
                Vector2 before = _rig.Scene.ViewRoot.InverseTransformPoint(Picture());
                Draw(alpha: 1f);

                Vector2 middle = _rig.Scene.ViewRoot.InverseTransformPoint(Picture());
                longest = Mathf.Max(longest, Mathf.Abs(middle.x - before.x));
                Assert.That(_screenAhead.xMin, Is.LessThan(middle.x - half.x + 1e-3f), $"frame {frame}");
                Assert.That(_screenAhead.yMin, Is.LessThan(middle.y - half.y + 1e-3f), $"frame {frame}");
                Assert.That(_screenAhead.xMax, Is.GreaterThan(middle.x + half.x - 1e-3f), $"frame {frame}");
                Assert.That(_screenAhead.yMax, Is.GreaterThan(middle.y + half.y - 1e-3f), $"frame {frame}");
            }

            Assert.That(longest, Is.GreaterThan(half.x), "precondition: a step over half a screen");
        }

        /// <summary>The place cuts, not the change of the character: the way of a glide on the last map means nothing here.</summary>
        [Test]
        public void SameCharacter_InAnotherPlace_CutInTheMiddleOfAGlide()
        {
            DrawHeroInTheMiddle();
            var group = _watched.Group;
            PanBy(new float2(6f, 0f));
            GlideFor(0.2f);
            _camera.Follow();
            PictureSteps(5);
            _sim.Recall(group);
            _sim.Tick();
            _sim.SendGroup(group, "cellar");
            _sim.Observe(group);
            _sim.Tick();

            Draw(alpha: 1f);

            Assert.That(_watched.Index, Is.EqualTo(CellarIndex), "precondition: the cellar is watched");
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the same character");
            AssertTargetOnView(_hero);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "at once");
        }

        /// <summary>The map gets smaller under a gliding camera: it goes on from its edge, not from where the glide was.</summary>
        [Test]
        public void Rebake_SmallerInTheMiddleOfAGlide_GoesOnFromTheEdge()
        {
            var (_, group) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.2f);
            _sim.Observe(group);
            PictureSteps(10);
            var before = TargetLocal();
            Assert.That(before.y, Is.GreaterThan(9.5f), "precondition: past the smaller map");

            Rebake(9);
            _frame = 0f;
            Draw(alpha: 1f);

            Assert.That(_watched.Changed, Is.True, "precondition: the content was replaced");
            AssertTargetAt(math.min(before, 9f));
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f));
        }

        /// <summary>Between two places the camera cuts, under the dark.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void PlaceChange_WithGlideTimes_Cuts(bool isInAGlide)
        {
            var (inCellar, cellarGroup) = LivingInCellar();
            var (_, fieldGroup) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.2f);
            if (isInAGlide)
            {
                _sim.Observe(fieldGroup);
                PictureSteps(10);
            }

            _sim.Observe(cellarGroup);
            Draw(alpha: 1f);

            Assert.That(_watched.Index, Is.EqualTo(CellarIndex), "precondition: the cellar is watched");
            AssertTargetOnView(inCellar);
            Assert.That(PictureOffTarget(), Is.LessThan(1e-3f), "at once");
        }

        /// <summary>A frame in which much of the map comes into view may be a long one.</summary>
        [Test]
        public void LongFrame_MovesAGlideByItsMostStep()
        {
            var (_, group) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.2f);
            _rig.Config.MaxFadeStep = 0.02f;
            var start = Picture();
            _frame = 1f;
            _sim.Observe(group);

            PictureSteps(5);
            float half = Vector2.Distance(start, Picture());
            PictureSteps(5);

            Assert.That(half, Is.EqualTo(0.5f * Vector2.Distance(start, Picture())).Within(0.02f), "five of ten steps");
        }

        /// <summary>The shake is put on after the camera's place, so a glide that starts in one starts without it.</summary>
        [Test]
        public void Glide_StartsWithoutTheShake()
        {
            var (_, group) = LivingInField();
            DrawHeroInTheMiddle();
            GlideFor(0.2f);
            _rig.Scene.CameraOffset.Offset = new Vector3(0.5f, 0f, 0f);
            Draw(alpha: 1f);
            var start = (Vector2)_rig.Scene.CameraTarget.position;

            _sim.Observe(group);
            _frame = 0f;
            Draw(alpha: 1f);

            Assert.That(Vector2.Distance(start, _rig.Scene.CameraTarget.position), Is.LessThan(1e-3f));
            Assert.That(PictureOffTarget(), Is.EqualTo(0.5f).Within(1e-3f), "the shake goes on over it");
        }

        /// <summary>The field is baked again during play, as large as it was or smaller, under a camera the player panned.</summary>
        [TestCase(20)]
        [TestCase(9)]
        public void Rebake_PannedCamera_StaysOverTheMap(int size)
        {
            DrawHeroInTheMiddle();
            PanBy(new float2(8f, 8f));
            var panned = TargetLocal();

            Rebake(size);
            Draw(alpha: 1f);

            Assert.That(_watched.Changed, Is.True, "precondition: the content was replaced");
            Assert.That(_watched.Size, Is.EqualTo(new int2(size, size)), "precondition: the new size is read");
            AssertTargetAt(math.min(panned, size));
            Assert.That(_camera.IsFollowing, Is.False);
        }

        private void AssertTargetOnView(Entity unit)
        {
            Assert.That(_units.TryGetViewPosition(unit, out var viewPosition), Is.True);
            var expected = _rig.Scene.ViewRoot.TransformPoint(viewPosition);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, view at {expected}");
        }

        /// <summary>The test content's locations as assets with sharp corners (the shipped ones are rounded for their own, bigger maps).</summary>
        private ContentAssetIndex PlainLocations()
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            _created.Add(catalog);
            foreach (var key in new[] { "field", "cellar", "hub" })
            {
                var location = ScriptableObject.CreateInstance<LocationAsset>();
                location.name = key;
                _created.Add(location);
                catalog.Assets.Add(location);
                if (key == "field")
                {
                    _fieldEdges = location.Edges;
                }
            }

            return new ContentAssetIndex(catalog);
        }

        /// <summary>
        /// A group whose members, in its order, lie dead at these places in the cellar; hired last to first, so the
        /// group's order is not the world's.
        /// </summary>
        private Entity WipedInCellar(params float2[] places)
        {
            var members = new Entity[places.Length];
            for (int i = places.Length - 1; i >= 0; i--)
            {
                members[i] = _sim.Hire($"fallen {i}", "warrior");
            }

            var group = _sim.CreateGroup(members);
            _sim.SendGroup(group, "cellar");
            for (int i = 0; i < places.Length; i++)
            {
                _sim.Teleport(members[i], places[i]);
                _sim.RequestDamage(members[i], 100000);
            }

            _sim.Tick();
            return group;
        }

        private (Entity Character, Entity Group) LivingInCellar()
        {
            return Living("cellar", new float2(8.5f, 3.5f));
        }

        private (Entity Character, Entity Group) LivingInField()
        {
            return Living("field", new float2(3.5f, 16.5f));
        }

        private (Entity Character, Entity Group) Living(string locationKey, float2 localPosition)
        {
            var character = _sim.Hire(locationKey, "warrior");
            var group = _sim.CreateGroup(character);
            _sim.SendGroup(group, locationKey);
            _sim.Teleport(character, localPosition);
            return (character, group);
        }

        /// <summary>Replaces the content entity, as a re-bake does, with a field of this size.</summary>
        private void Rebake(int fieldSize)
        {
            var content = new TestContent().Create();
            var field = content.Locations[0];
            field.Size = new int2(fieldSize, fieldSize);
            // Its zone lies outside the smaller map.
            field.SpawnZones.Clear();
            _rebaked = new ContentBlobBuilder().Build(content);
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _sim.EntityManager.DestroyEntity(query.GetSingletonEntity());
            var entity = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(entity, new ContentDatabase { Blob = _rebaked });
        }

        /// <summary>The middle of the follow camera's picture.</summary>
        private Vector2 Picture()
        {
            return _rig.Scene.FollowCamera.State.GetFinalPosition();
        }

        /// <summary>How far the picture's middle is from the target, in world units.</summary>
        private float PictureOffTarget()
        {
            return Vector2.Distance(Picture(), _rig.Scene.CameraTarget.position);
        }

        /// <summary>From now on a glide takes this long, near or far.</summary>
        private void GlideFor(float seconds)
        {
            _rig.Config.CameraGlide = new GlideTimes { NearSeconds = seconds, FarSeconds = seconds, FarDistance = 100f };
        }

        /// <summary>Draws so many frames; how far the picture moved in each.</summary>
        private float[] PictureSteps(int frames)
        {
            var steps = new float[frames];
            for (int frame = 0; frame < frames; frame++)
            {
                var before = Picture();
                Draw(alpha: 1f);
                steps[frame] = Vector2.Distance(before, Picture());
            }

            return steps;
        }

        private Vector3 HeroView()
        {
            Assert.That(_units.TryGetViewPosition(_hero, out var viewPosition), Is.True);
            return viewPosition;
        }

        /// <summary>The hero stands in the middle of the field and the camera follows it there.</summary>
        private void DrawHeroInTheMiddle()
        {
            _sim.Teleport(_hero, new float2(10.5f, 7.5f));
            _sim.Tick();
            Draw(alpha: 1f);
            Assert.That(_camera.IsFollowing, Is.True, "precondition: following the hero");
            Assert.That(math.distance(TargetLocal(), new float2(10.5f, 7.5f)), Is.LessThan(0.5f), "precondition: the camera is over the hero, in the middle of the field");
        }

        /// <summary>Drags the ground so that a free camera would move by this much, in the location's cells.</summary>
        private void PanBy(float2 localStep)
        {
            var view = _projection.ToView(localStep) - _projection.ToView(float2.zero);
            var step = _rig.Scene.ViewRoot.TransformVector(view);
            var camera = _rig.Scene.Camera;
            float worldPerPixel = 2f * camera.orthographicSize / camera.pixelHeight * _rig.Config.PanSpeed;
            _camera.Pan(new Vector2(-step.x, -step.y) / worldPerPixel);
        }

        /// <summary>The camera target's place on the map, in the location's cells.</summary>
        private float2 TargetLocal()
        {
            return _projection.ToLocal(_rig.Scene.ViewRoot.InverseTransformPoint(_rig.Scene.CameraTarget.position));
        }

        private void AssertTargetAt(float2 expected)
        {
            Assert.That(math.distance(TargetLocal(), expected), Is.LessThan(1e-3f), $"target at {TargetLocal()}, expected {expected}");
        }

        /// <summary>The hub's entry, where a group stands when it comes back, under the camera.</summary>
        private void AssertTargetAtHubEntry()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var locations = ref query.GetSingleton<ContentDatabase>().Blob.Value.Locations;
            var entry = float2.zero;
            for (int i = 0; i < locations.Length; i++)
            {
                if (locations[i].IsHub)
                {
                    entry = locations[i].EntryPosition;
                }
            }

            var expected = _rig.Scene.ViewRoot.TransformPoint(_projection.ToView(entry));
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, the hub's entry at {expected}");
        }

        /// <summary>One frame in the loop's order, at a fixed alpha of the newest tick.</summary>
        private void Draw(float alpha)
        {
            // TestConfig runs 10 ticks per second.
            _now += 1f;
            _watched.Refresh();
            _clock.Observe(_now);
            _units.Sync(_now + alpha * 0.1f);
            _selection.Sync();
            _camera.Sync(_frame);
            _screenAhead = _rig.Scene.NextScreenRect(_watched.Changed, FrameSeconds * _speed);
            _rig.Scene.FollowCamera.InternalUpdateCameraState(Vector3.up, FrameSeconds * _speed);
        }
    }
}
