using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Follow;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Roster;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Cinemachine;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The crit's shake on the follow camera as Main.unity has it, a damped position composer included: the hero and a rat in
    /// the watched field. A second follow camera, the same but without an offset, shows where the first would be without the shake.
    /// </summary>
    public sealed class CameraShakeTests
    {
        private const float FrameSeconds = 0.01f;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private CameraShake _shake = null!;
        private GameObject _twinObject = null!;
        private CinemachineCamera _twin = null!;
        private Entity _hero;
        private Entity _rat;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            _sim = new SimTestWorld(decisions: false);
            _rig = new PresentationRig();
            _rig.Settings.ShakeOnCrit = true;
            _rig.Scene.Camera.orthographicSize = _rig.Config.DefaultZoom;
            _rig.Scene.FollowCamera.gameObject.AddComponent<CinemachinePositionComposer>();
            _twinObject = Object.Instantiate(_rig.Scene.FollowCamera.gameObject);
            Object.DestroyImmediate(_twinObject.GetComponent<CinemachineCameraOffset>());
            _twin = _twinObject.GetComponent<CinemachineCamera>();
            _frame = new PresentationFrame(_sim, _rig);
            _shake = new CameraShake(_frame.Events, _frame.Watched, _rig.Scene, _rig.Config, _rig.Settings);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            Draw();
        }

        [TearDown]
        public void DisposeWorld()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _frame?.Dispose();
            if (_twinObject != null)
            {
                Object.DestroyImmediate(_twinObject);
            }

            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void Off_CritNoShake()
        {
            _rig.Settings.ShakeOnCrit = false;

            Hit(_rat, _hero, isCritical: true);

            AssertAtRestThroughout();
        }

        /// <summary>
        /// While the camera catches up with a target that moves, at several zooms: every step is whole screen pixels, no
        /// longer than the config's, and dies away; when it is over the camera is exactly where the one without a shake is.
        /// </summary>
        [TestCase(3f)]
        [TestCase(4.7f)]
        [TestCase(6f)]
        [TestCase(10f)]
        public void On_CritShakes_ReturnsExactly(float zoom)
        {
            _rig.Scene.Camera.orthographicSize = zoom;

            Hit(_rat, _hero, isCritical: true);

            float first = Offset.magnitude;
            Assert.That(first, Is.GreaterThan(0f), "with the hit's number, in the same frame");
            float late = 0f;
            for (float passed = 0f; passed < _rig.Config.ShakeSeconds; passed += FrameSeconds)
            {
                AssertWholePixels(Offset);
                Assert.That(Offset.magnitude, Is.LessThanOrEqualTo(Farthest));
                Assert.That(_rig.Scene.FollowCamera.State.RawPosition, Is.EqualTo(_twin.State.RawPosition), "what the camera follows with is untouched");
                AssertClose(DrawnPlace - _twin.State.GetFinalPosition(), Offset);
                if (passed > _rig.Config.ShakeSeconds * 0.5f)
                {
                    late = Mathf.Max(late, Offset.magnitude);
                }

                _rig.Scene.CameraTarget.position += new Vector3(0.05f, 0.02f, 0f);
                Draw();
            }

            Assert.That(late, Is.LessThan(first), "it dies away");
            Draw();
            Assert.That(Offset, Is.EqualTo(Vector3.zero));
            // NUnit's equality: to the bit, not Unity's near enough.
            Assert.That(DrawnPlace.Equals(_twin.State.GetFinalPosition()), Is.True, $"{DrawnPlace} is not {_twin.State.GetFinalPosition()}");
            Assert.That(_rig.Scene.CameraTarget.position, Is.Not.EqualTo(Vector3.zero), "precondition: the target moved");
        }

        [Test]
        public void On_ShakesBothWays()
        {
            Hit(_rat, _hero, isCritical: true);
            var least = Vector3.zero;
            var most = Vector3.zero;
            for (float passed = 0f; passed < _rig.Config.ShakeSeconds; passed += FrameSeconds)
            {
                least = Vector3.Min(least, Offset);
                most = Vector3.Max(most, Offset);
                Draw();
            }

            Assert.That(least.x, Is.LessThan(0f));
            Assert.That(most.x, Is.GreaterThan(0f));
            Assert.That(most.y - least.y, Is.GreaterThan(0f));
        }

        [Test]
        public void On_PlainHitNoShake()
        {
            Hit(_rat, _hero);

            AssertAtRestThroughout();
        }

        [Test]
        public void On_OverTimeNoShake()
        {
            _sim.RequestDamage(_rat, 1, isCritical: true, source: _hero, effectId: new ContentId("poison"));
            _sim.Tick();
            Draw();

            Assert.That(_frame.Events.Hits.Single().IsOverTime, Is.True, "precondition: seen");
            AssertAtRestThroughout();
        }

        [Test]
        public void CharacterCritted_NoShake()
        {
            Hit(_hero, _rat, isCritical: true);

            AssertAtRestThroughout();
        }

        /// <summary>The attacker of a hit may be gone by the frame that shows it (it died in the same tick, unseen by any view).</summary>
        [Test]
        public void AttackerGone_StillShakes()
        {
            _sim.RequestDamage(_rat, 1, isCritical: true, source: _hero);
            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            Draw();

            Assert.That(_frame.Units.TryGetView(_hero, out _), Is.False, "precondition: the attacker fell");
            Assert.That(Offset, Is.Not.EqualTo(Vector3.zero));
        }

        [Test]
        public void OtherLocation_NoShake()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "cellar");
            var rat = _sim.SpawnEnemy("rat", "cellar", new float2(4.5f, 4.5f));
            _sim.RequestDamage(rat, 1, isCritical: true, source: other);
            _sim.Tick();
            Assert.That(_sim.CountEntitiesWith<HitEvent>(), Is.EqualTo(1), "precondition: the hit happened");
            Draw();

            AssertAtRestThroughout();
        }

        /// <summary>Crits together, then more all through the shake: each starts it again, none adds to it.</summary>
        [Test]
        public void CritAgain_NoStrongerThanMax()
        {
            _sim.RequestDamage(_rat, 1, isCritical: true, source: _hero);
            _sim.RequestDamage(_rat, 1, isCritical: true, source: _hero);
            Hit(_rat, _hero, isCritical: true);
            var first = Offset;
            Assert.That(first, Is.Not.EqualTo(Vector3.zero), "precondition: it shakes");
            for (int crit = 0; crit < 6; crit++)
            {
                for (int frame = 0; frame < 5 + crit; frame++)
                {
                    Draw();
                    Assert.That(Offset.magnitude, Is.LessThanOrEqualTo(Farthest));
                }

                _sim.EntityManager.SetComponentData(_rat, new Health { Current = 20 });
                Hit(_rat, _hero, isCritical: true);
                Assert.That(Offset, Is.EqualTo(first), "again from its start");
            }

            Pass(_rig.Config.ShakeSeconds);
            Assert.That(Offset, Is.EqualTo(Vector3.zero), "over as soon after the last as after a single one");
        }

        [Test]
        public void SwitchedOffDuringShake_StopsAtOnce()
        {
            Hit(_rat, _hero, isCritical: true);
            Assert.That(Offset, Is.Not.EqualTo(Vector3.zero), "precondition: it shakes");

            _rig.Settings.ShakeOnCrit = false;
            Draw();
            Assert.That(Offset, Is.EqualTo(Vector3.zero));

            _rig.Settings.ShakeOnCrit = true;
            Draw();
            Assert.That(Offset, Is.EqualTo(Vector3.zero), "the one cut short doesn't go on");
        }

        /// <summary>The place the crit landed in is no longer on the screen.</summary>
        [Test]
        public void LocationChanged_StopsAtOnce()
        {
            var other = _sim.CreateGroup(_sim.Hire("other", "warrior"));
            _sim.SendGroup(other, "cellar");
            _sim.Tick();
            Hit(_rat, _hero, isCritical: true);
            Assert.That(Offset, Is.Not.EqualTo(Vector3.zero), "precondition: it shakes");

            _sim.Observe(other);
            _sim.Tick();
            Draw();

            Assert.That(_frame.Watched.Changed, Is.True, "precondition: another location is watched");
            Assert.That(Offset, Is.EqualTo(Vector3.zero));
            Draw();
            Assert.That(Offset, Is.EqualTo(Vector3.zero), "it doesn't go on there");
        }

        /// <summary>A pan in the middle of a shake moves the target as far as without one, and the camera ends where the pan put it.</summary>
        [Test]
        public void Panning_NotDisturbed()
        {
            var selection = new Selection(_sim.World, _frame.Watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            var camera = new CameraRig(_rig.Scene, _rig.Config, selection, _frame.Units, _frame.Watched, _frame.Projection, _rig.Assets);
            selection.Sync();
            camera.Sync(0f);
            // The rig centers the follow camera on the location it enters; its twin does the same.
            _twin.CancelDamping();
            Draw();
            var before = _rig.Scene.CameraTarget.position;
            camera.Pan(new Vector2(40f, -20f));
            var step = _rig.Scene.CameraTarget.position - before;
            _twin.OnTargetObjectWarped(_rig.Scene.CameraTarget, step);
            Draw();

            Hit(_rat, _hero, isCritical: true);
            Assert.That(Offset, Is.Not.EqualTo(Vector3.zero), "precondition: it shakes");
            before = _rig.Scene.CameraTarget.position;
            camera.Pan(new Vector2(40f, -20f));
            _twin.OnTargetObjectWarped(_rig.Scene.CameraTarget, step);
            Draw();

            AssertClose(_rig.Scene.CameraTarget.position - before, step);
            Assert.That(camera.IsFollowing, Is.False);
            Pass(_rig.Config.ShakeSeconds);
            Assert.That(DrawnPlace.Equals(_twin.State.GetFinalPosition()), Is.True, $"{DrawnPlace} is not {_twin.State.GetFinalPosition()}");
        }

        /// <summary>The frame that sees the crit (its events are still there), and one in the middle of the shake (they are gone).</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Shaking_NoAllocation(bool isCritFrame)
        {
            _rig.Config.ShakeSeconds = 10f;
            Hit(_rat, _hero, isCritical: true);
            if (!isCritFrame)
            {
                Draw();
            }

            Assert.That(_frame.Events.Hits, Has.Count.EqualTo(isCritFrame ? 1 : 0), "precondition: the frame meant");

            Assert.That(() => _shake.Sync(_now += FrameSeconds), Is.Not.AllocatingGCMemory());
            Assert.That(Offset, Is.Not.EqualTo(Vector3.zero), "precondition: it shakes");
        }

        private Vector3 Offset => _rig.Scene.CameraOffset.Offset;

        private Vector3 DrawnPlace => _rig.Scene.FollowCamera.State.GetFinalPosition();

        /// <summary>The config's farthest in world units: the field's art has 64 pixels per unit.</summary>
        private float Farthest => _rig.Config.ShakePixels / 64f + 1e-6f;

        private void Hit(Entity target, Entity source, bool isCritical = false)
        {
            _sim.RequestDamage(target, 1, isCritical, source);
            _sim.Tick();
            Draw();
        }

        /// <summary>A frame <see cref="FrameSeconds"/> after the last one, in the loop's order, then both cameras as the brain updates them.</summary>
        private void Draw()
        {
            _now += FrameSeconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
            _shake.Sync(_now);
            _rig.Scene.FollowCamera.InternalUpdateCameraState(Vector3.up, FrameSeconds);
            _twin.InternalUpdateCameraState(Vector3.up, FrameSeconds);
        }

        /// <summary>Frames without a tick, as in a paused game: only real time passes.</summary>
        private void Pass(float seconds)
        {
            for (float passed = 0f; passed < seconds + FrameSeconds; passed += FrameSeconds)
            {
                Draw();
            }
        }

        private void AssertAtRestThroughout()
        {
            for (float passed = 0f; passed < _rig.Config.ShakeSeconds; passed += FrameSeconds)
            {
                Assert.That(Offset, Is.EqualTo(Vector3.zero));
                Draw();
            }
        }

        private void AssertWholePixels(Vector3 offset)
        {
            var pixels = new ScreenPixels(_rig.Scene.Camera, _rig.Scene.ViewRoot);
            foreach (float length in new[] { offset.x, offset.y })
            {
                Assert.That(pixels.Count(length), Is.EqualTo(Mathf.Round(pixels.Count(length))).Within(1e-3f), $"{offset} on the screen's pixels");
            }

            Assert.That(offset.z, Is.Zero);
        }

        private void AssertClose(Vector3 actual, Vector3 expected)
        {
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-4f), $"{actual}, expected {expected}");
        }
    }
}
