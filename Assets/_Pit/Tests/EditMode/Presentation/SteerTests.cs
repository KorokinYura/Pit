using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>The arrow keys against the real simulation: frames in the game's order, input first, then the tick, then the presentation loop.</summary>
    public sealed class SteerTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private UnitViews _units = null!;
        private Selection _selection = null!;
        private CameraRig _camera = null!;
        private PlayerOrders _orders = null!;
        private Entity _hero;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            // Character decisions stay on: they turn manual orders into movement.
            _sim.DisableSystem<EnemyDecisionSystem>();
            _rig = new PresentationRig();
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            var projection = new IsoProjection(_rig.Scene);
            var factory = new UnitViewFactory(_rig.Scene, _rig.Config, projection);
            _units = new UnitViews(_sim.World, _watched, projection, _clock, factory, _rig.Looks, _rig.Layers, _rig.Animator, new Corpses(_sim.World, _watched, factory, _clock, _rig.Animator, _rig.Layers, _rig.Config), new Bodies(_sim.World, _watched, _clock, factory, _rig.Looks, _rig.Layers, _rig.Animator, _rig.Destroyer), _rig.Config, _rig.Destroyer);
            _selection = new Selection(_sim.World, _watched);
            _camera = new CameraRig(_rig.Scene, _rig.Config, _selection, _units);
            var pointer = new WorldPointer(_rig.Scene, projection, _watched, _units);
            var characterOrders = new CharacterOrders(_sim.World, new SimCommandSender(new SimRequestWriter(_sim.World)), _watched);
            _orders = new PlayerOrders(pointer, new NoUi(), _selection, characterOrders, _camera, _units, projection, _rig.Config);

            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "arena");
            _sim.Observe(group);
            _sim.Teleport(_hero, new float2(5f, 5f));
            _sim.Tick();
            Draw();
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");
            Assert.That(_clock.IsNewTick, Is.True, "precondition: the first frame follows a tick");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _rig.Dispose();
            _sim.Dispose();
        }

        [TestCase(1f, 0f, TestName = "Release_StopsWhereItWas(screen right)")]
        [TestCase(0f, 1f, TestName = "Release_StopsWhereItWas(screen up)")]
        public void Release_StopsWhereItWas(float x, float y)
        {
            TakeControl();
            var direction = new Vector2(x, y);
            Frame(direction, isTicking: true);
            Frame(direction, isTicking: false);
            // Let go between ticks: the last steer move is still waiting for its tick.
            var released = _sim.LocalPosition(_hero);
            Frame(Vector2.zero, isTicking: true);
            float step = math.distance(_sim.LocalPosition(_hero), released);
            Assert.That(step, Is.GreaterThan(0.05f), "precondition: the hero was walking");

            for (int i = 0; i < 10; i++)
            {
                Frame(Vector2.zero, isTicking: true);
            }

            float walkedOn = math.distance(_sim.LocalPosition(_hero), released);
            Assert.That(walkedOn, Is.LessThan(1.5f * step), $"walked {walkedOn} after the release; one tick's walk is {step}");
        }

        [Test]
        public void AutoHero_ArrowsWalkOnlyAfterSpace()
        {
            var start = _sim.LocalPosition(_hero);
            for (int i = 0; i < 5; i++)
            {
                Frame(Vector2.up, isTicking: true);
            }

            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Auto));
            Assert.That(_sim.EntityManager.GetComponentData<ManualOrder>(_hero).Kind, Is.EqualTo(ManualOrderKind.None), "no steer move reached the hero");

            Frame(Vector2.up, isTicking: true, isTogglingAuto: true);
            for (int i = 0; i < 10; i++)
            {
                Frame(Vector2.up, isTicking: true);
            }

            Assert.That(ModeOf(_hero), Is.EqualTo(ControlMode.Manual));
            Assert.That(_sim.EntityManager.GetComponentData<ManualOrder>(_hero).Kind, Is.EqualTo(ManualOrderKind.Move));
            Assert.That(math.distance(_sim.LocalPosition(_hero), start), Is.GreaterThan(0.5f), $"hero at {_sim.LocalPosition(_hero)}, started at {start}");
        }

        /// <summary>Switches the hero to manual control, as Space does, and draws the tick that applied it.</summary>
        private void TakeControl()
        {
            _sim.SetControlMode(_hero, ControlMode.Manual);
            Draw();
        }

        private ControlMode ModeOf(Entity character)
        {
            return _sim.EntityManager.GetComponentData<Control>(character).Mode;
        }

        /// <summary>
        /// One frame: input (Update, before the simulation: arrows, then Space, as in WorldInput), maybe a tick, then the
        /// presentation loop.
        /// </summary>
        private void Frame(Vector2 direction, bool isTicking, bool isTogglingAuto = false)
        {
            _orders.Steer(direction, _clock.IsNewTick);
            if (isTogglingAuto)
            {
                _orders.ToggleAuto();
            }

            if (isTicking)
            {
                _sim.Tick();
            }

            Draw();
        }

        private void Draw()
        {
            _now += 0.05f;
            _watched.Refresh();
            _clock.Observe(_now);
            _units.Sync(_now);
            _selection.Sync();
            _camera.Sync();
        }

        private sealed class NoUi : IPointerOverUi
        {
            public bool IsPointerOverUi()
            {
                return false;
            }
        }
    }
}
