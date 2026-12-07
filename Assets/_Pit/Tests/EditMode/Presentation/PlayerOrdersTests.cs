using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class PlayerOrdersTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private RecordingCommandSender _commands = null!;
        private FakePointerOverUi _ui = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private IsoProjection _projection = null!;
        private UnitViews _units = null!;
        private Selection _selection = null!;
        private CameraRig _camera = null!;
        private PlayerOrders _orders = null!;
        private Entity _a;
        private Entity _b;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _commands = new RecordingCommandSender();
            _ui = new FakePointerOverUi();
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _units = new UnitViews(_sim.World, _watched, _projection, _clock, new UnitViewFactory(_rig.Scene, _rig.Config), _rig.Looks, _rig.Layers, _rig.Animator, new Corpses(_sim.World, _watched, _projection, _clock, _rig.Animator, _rig.Layers, _rig.Config), _rig.Config, _rig.Destroyer);
            _selection = new Selection(_sim.World, _watched);
            _camera = new CameraRig(_rig.Scene, _rig.Config, _selection, _units);
            var pointer = new WorldPointer(_rig.Scene, _projection, _watched, _units);
            var characterOrders = new CharacterOrders(_sim.World, _commands, _watched);
            _orders = new PlayerOrders(pointer, _ui, _selection, characterOrders, _camera, _units, _projection, _rig.Config);

            _a = _sim.Hire("a", "warrior");
            _b = _sim.Hire("b", "warrior");
            var group = _sim.CreateGroup(_a, _b);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.Teleport(_b, new float2(4.5f, 1.5f));
            // Orders reach only characters under manual control; the tests of autobattle switch one back.
            _sim.SetControlMode(_a, ControlMode.Manual);
            _sim.SetControlMode(_b, ControlMode.Manual);
            _sim.Tick();
            _rig.Scene.Camera.transform.position = new Vector3(0f, 0f, -10f);
            _rig.Scene.Camera.orthographicSize = 12f;
            Draw();
            Assert.That(_selection.Selected, Is.EqualTo(_a), "precondition: a is selected");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void ClickGround_MovesSelection()
        {
            var target = new float2(5.5f, 6.5f);

            _orders.Click(GroundOnScreen(target));

            Assert.That(_commands.Sent.Count, Is.EqualTo(1), string.Join("; ", _commands.Sent));
            Assert.That(_commands.Sent[0].Kind, Is.EqualTo(SentCommandKind.Move));
            Assert.That(_commands.Sent[0].Character, Is.EqualTo(_a));
            Assert.That(math.distance(_commands.Sent[0].Position, _watched.Origin + target), Is.LessThan(1e-3f));
        }

        [Test]
        public void AutoCharacter_GroundClickEnemyClickAndArrowsSendNothing()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.SetControlMode(_a, ControlMode.Auto);
            Draw();

            _orders.Click(GroundOnScreen(new float2(5.5f, 6.5f)));
            _orders.Click(BodyCenterOnScreen(rat));
            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);

            Assert.That(_commands.Sent, Is.Empty, string.Join("; ", _commands.Sent));
        }

        [Test]
        public void AutoCharacter_ClickOwnCharacterSelects()
        {
            _sim.SetControlMode(_b, ControlMode.Auto);
            Draw();

            _orders.Click(BodyCenterOnScreen(_b));

            Assert.That(_selection.Selected, Is.EqualTo(_b));
            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void ClickEnemy_AttacksWithSelection()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.Tick();
            Draw();

            _orders.Click(BodyCenterOnScreen(rat));

            var attacks = Sent(SentCommandKind.Attack);
            Assert.That(attacks.Length, Is.EqualTo(1), string.Join("; ", _commands.Sent));
            Assert.That(attacks[0].Character, Is.EqualTo(_a));
            Assert.That(attacks[0].Target, Is.EqualTo(rat));
            Assert.That(Sent(SentCommandKind.Move), Is.Empty);
        }

        [Test]
        public void PointerOverUi_NoRequest()
        {
            _ui.IsOver = true;

            _orders.Click(GroundOnScreen(new float2(5.5f, 6.5f)));
            _orders.Click(BodyCenterOnScreen(_b));

            Assert.That(_commands.Sent, Is.Empty);
            Assert.That(_selection.Selected, Is.EqualTo(_a), "a click over the UI selects nothing");
        }

        [Test]
        public void PointerBlockers_AnyBlockerBlocks()
        {
            // No EventSystem in an EditMode test: only the added blockers can block.
            var blockers = new PointerBlockers(new EventSystemPointer());
            Assert.That(blockers.IsPointerOverUi(), Is.False, "no blockers");

            blockers.Add(new FakePointerOverUi());
            Assert.That(blockers.IsPointerOverUi(), Is.False, "a blocker that is not under the pointer");

            blockers.Add(new FakePointerOverUi { IsOver = true });
            Assert.That(blockers.IsPointerOverUi(), Is.True);
        }

        [Test]
        public void HubView_ClickSendsNothing()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 12.5f));
            _sim.Tick();
            Draw();
            var ratOnScreen = BodyCenterOnScreen(rat);
            var heroOnScreen = BodyCenterOnScreen(_b);

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw();
            _orders.Click(GroundOnScreen(new float2(5.5f, 6.5f)));
            _orders.Click(ratOnScreen);
            _orders.Click(heroOnScreen);
            _orders.ToggleAuto();
            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void NoSelection_GroundClickSendsNothing()
        {
            // A frame without the selection's sync: the watched location is drawn and nothing is selected yet.
            var orders = CreateOrders(new Selection(_sim.World, _watched));

            orders.Click(GroundOnScreen(new float2(5.5f, 6.5f)));

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void ClickOwnCharacter_SelectsWithoutRequests()
        {
            _orders.Click(BodyCenterOnScreen(_b));

            Assert.That(_selection.Selected, Is.EqualTo(_b));
            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void ClickOwnCharacter_FollowsAgain()
        {
            _camera.Pan(new Vector2(50f, 0f));
            Assert.That(_camera.IsFollowing, Is.False, "precondition: the camera was panned away");

            _orders.Click(BodyCenterOnScreen(_a));

            Assert.That(_camera.IsFollowing, Is.True);
            Assert.That(_selection.Selected, Is.EqualTo(_a));
            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void ClickOtherGroupsCharacter_NotSelected()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "field");
            _sim.Teleport(stranger, new float2(6.5f, 6.5f));
            _sim.Tick();
            Draw();

            _orders.Click(BodyCenterOnScreen(stranger));

            Assert.That(_selection.Selected, Is.EqualTo(_a));
            var moves = Sent(SentCommandKind.Move);
            Assert.That(moves.Length, Is.EqualTo(1), string.Join("; ", _commands.Sent));
            Assert.That(moves[0].Character, Is.EqualTo(_a));
            Assert.That(Sent(SentCommandKind.Attack), Is.Empty);
        }

        [Test]
        public void Steer_SendsOneMovePerTickAndStopsOnRelease()
        {
            var start = FindVisible(_a).LocalPosition;
            // Screen up is local (1, 1) in the isometric projection.
            var step = new float2(0.70710677f, 0.70710677f) * _rig.Config.SteerDistance;

            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.up, isNewTick: false);
            _orders.Steer(Vector2.up, isNewTick: true);

            var moves = Sent(SentCommandKind.Move);
            Assert.That(moves.Length, Is.EqualTo(2), string.Join("; ", _commands.Sent));
            foreach (var move in moves)
            {
                Assert.That(move.Character, Is.EqualTo(_a));
                Assert.That(math.distance(move.Position, _watched.Origin + start + step), Is.LessThan(1e-3f), $"moved to {move.Position}");
            }

            _orders.Steer(Vector2.zero, isNewTick: false);

            Assert.That(Sent(SentCommandKind.Move).Length, Is.EqualTo(2), "the stop waits for the next tick, so it is alone in its tick");

            _orders.Steer(Vector2.zero, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);

            moves = Sent(SentCommandKind.Move);
            Assert.That(moves.Length, Is.EqualTo(3), "one stop after the release");
            Assert.That(moves[2].Character, Is.EqualTo(_a));
            Assert.That(math.distance(moves[2].Position, _watched.Origin + start), Is.LessThan(1e-3f), "the stop is at the latest position");
        }

        [Test]
        public void Steer_HeldAgainBeforeTheStop_KeepsWalking()
        {
            var start = FindVisible(_a).LocalPosition;
            var step = new float2(0.70710677f, 0.70710677f) * _rig.Config.SteerDistance;

            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: false);
            _orders.Steer(Vector2.up, isNewTick: true);

            var moves = Sent(SentCommandKind.Move);
            Assert.That(moves.Length, Is.EqualTo(2), string.Join("; ", _commands.Sent));
            Assert.That(math.distance(moves[1].Position, _watched.Origin + start + step), Is.LessThan(1e-3f), "a steer move, not a stop");
        }

        [Test]
        public void Steer_SelectionChangesWhileHeld_StopsTheSteeredCharacter()
        {
            var startA = FindVisible(_a).LocalPosition;
            var startB = FindVisible(_b).LocalPosition;
            var step = new float2(0.70710677f, 0.70710677f) * _rig.Config.SteerDistance;
            _orders.Steer(Vector2.up, isNewTick: true);

            Assert.That(_selection.TrySelect(_b), Is.True);
            _orders.Steer(Vector2.up, isNewTick: false);
            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);

            var moves = Sent(SentCommandKind.Move);
            Assert.That(moves.Length, Is.EqualTo(4), string.Join("; ", _commands.Sent));
            Assert.That(moves[0].Character, Is.EqualTo(_a));
            Assert.That(moves[1].Character, Is.EqualTo(_a), "a, steered before, is stopped");
            Assert.That(math.distance(moves[1].Position, _watched.Origin + startA), Is.LessThan(1e-3f));
            Assert.That(moves[2].Character, Is.EqualTo(_b), "then the new selection walks");
            Assert.That(math.distance(moves[2].Position, _watched.Origin + startB + step), Is.LessThan(1e-3f));
            Assert.That(moves[3].Character, Is.EqualTo(_b), "the release stops b, the one steered last");
            Assert.That(math.distance(moves[3].Position, _watched.Origin + startB), Is.LessThan(1e-3f));
        }

        [Test]
        public void Steer_SwitchedToAutoWhileHeld_NoStop()
        {
            _orders.Steer(Vector2.up, isNewTick: true);
            Assert.That(Sent(SentCommandKind.Move).Length, Is.EqualTo(1), "precondition: a steer move");

            _sim.SetControlMode(_a, ControlMode.Auto);
            Draw();
            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);

            Assert.That(Sent(SentCommandKind.Move).Length, Is.EqualTo(1), "autobattle owns the character now: " + string.Join("; ", _commands.Sent));
        }

        [Test]
        public void Steer_SwitchedToManualWhileHeld_Walks()
        {
            _sim.SetControlMode(_a, ControlMode.Auto);
            Draw();
            _orders.Steer(Vector2.up, isNewTick: true);
            Assert.That(_commands.Sent, Is.Empty, "precondition: no steer move on autobattle");

            _sim.SetControlMode(_a, ControlMode.Manual);
            Draw();
            _orders.Steer(Vector2.up, isNewTick: true);
            _orders.Steer(Vector2.zero, isNewTick: true);

            var moves = Sent(SentCommandKind.Move);
            Assert.That(moves.Length, Is.EqualTo(2), "a steer move, then the stop: " + string.Join("; ", _commands.Sent));
            Assert.That(moves[0].Character, Is.EqualTo(_a));
            Assert.That(moves[1].Character, Is.EqualTo(_a));
        }

        [Test]
        public void ToggleAuto_SendsTheOtherMode()
        {
            _orders.ToggleAuto();
            _sim.SetControlMode(_a, ControlMode.Auto);
            _orders.ToggleAuto();

            Assert.That(_commands.Sent.Count, Is.EqualTo(2));
            Assert.That(_commands.Sent[0].Kind, Is.EqualTo(SentCommandKind.ControlMode));
            Assert.That(_commands.Sent[0].Character, Is.EqualTo(_a));
            Assert.That(_commands.Sent[0].Mode, Is.EqualTo(ControlMode.Auto), "manual control goes to autobattle");
            Assert.That(_commands.Sent[1].Kind, Is.EqualTo(SentCommandKind.ControlMode));
            Assert.That(_commands.Sent[1].Mode, Is.EqualTo(ControlMode.Manual), "autobattle goes to manual control");
        }

        [Test]
        public void ToggleAuto_NoSelection_Nothing()
        {
            var orders = CreateOrders(new Selection(_sim.World, _watched));

            orders.ToggleAuto();

            Assert.That(_commands.Sent, Is.Empty);
        }

        [Test]
        public void Zoom_WheelForwardZoomsIn()
        {
            float start = _camera.CurrentZoom;

            _orders.Zoom(120f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(start - _rig.Config.ZoomStep), "one step closer, whatever the scroll size");

            _orders.Zoom(-0.5f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(start));
        }

        [Test]
        public void Zoom_OverUi_Ignored()
        {
            float start = _camera.CurrentZoom;
            _ui.IsOver = true;

            _orders.Zoom(1f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(start));
        }

        [Test]
        public void Pan_MovesCameraAndFollowBringsItBack()
        {
            var followed = _rig.Scene.CameraTarget.position;

            _orders.BeginPan();
            _orders.Pan(new Vector2(30f, 10f));

            Assert.That(_camera.IsFollowing, Is.False);
            Assert.That(_rig.Scene.CameraTarget.position, Is.Not.EqualTo(followed));

            _orders.Follow();

            Assert.That(_camera.IsFollowing, Is.True);
        }

        [Test]
        public void Pan_OverUi_Ignored()
        {
            var followed = _rig.Scene.CameraTarget.position;
            _ui.IsOver = true;

            _orders.BeginPan();
            _ui.IsOver = false;
            _orders.Pan(new Vector2(30f, 10f));

            Assert.That(_camera.IsFollowing, Is.True, "a drag that started over the UI never pans, even off it");
            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(followed));

            _orders.BeginPan();
            _orders.Pan(new Vector2(30f, 10f));

            Assert.That(_camera.IsFollowing, Is.False, "the next drag, started off the UI, pans");
        }

        private PlayerOrders CreateOrders(Selection selection)
        {
            Assert.That(_watched.IsLocation, Is.True, "precondition: a location is watched");
            Assert.That(selection.Selected, Is.EqualTo(Entity.Null), "precondition: nothing is selected");
            var pointer = new WorldPointer(_rig.Scene, _projection, _watched, _units);
            var characterOrders = new CharacterOrders(_sim.World, _commands, _watched);
            var camera = new CameraRig(_rig.Scene, _rig.Config, selection, _units);
            return new PlayerOrders(pointer, _ui, selection, characterOrders, camera, _units, _projection, _rig.Config);
        }

        /// <summary>One frame of the loop's order.</summary>
        private void Draw()
        {
            _now += 1f;
            _watched.Refresh();
            _clock.Observe(_now);
            _units.Sync(_now);
            _selection.Sync();
            _camera.Sync();
        }

        private SentCommand[] Sent(SentCommandKind kind)
        {
            return _commands.Sent.Where(command => command.Kind == kind).ToArray();
        }

        private Vector2 GroundOnScreen(float2 localPosition)
        {
            return _rig.ToScreen(_projection.ToView(localPosition));
        }

        private Vector2 BodyCenterOnScreen(Entity unit)
        {
            var visible = FindVisible(unit);
            float width = _projection.ToViewWidth(2f * visible.Radius);
            return _rig.ToScreen(_projection.ToView(visible.LocalPosition) + new Vector3(0f, 0.5f * width, 0f));
        }

        private VisibleUnit FindVisible(Entity unit)
        {
            foreach (var visible in _units.Visible)
            {
                if (visible.Entity == unit)
                {
                    return visible;
                }
            }

            throw new AssertionException($"{unit} is not visible.");
        }

        private sealed class FakePointerOverUi : IPointerOverUi
        {
            public bool IsOver { get; set; }

            public bool IsPointerOverUi()
            {
                return IsOver;
            }
        }
    }
}
