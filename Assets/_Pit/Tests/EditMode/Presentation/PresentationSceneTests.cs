using NUnit.Framework;
using Pit.Tests.Support;
using Unity.Cinemachine;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// What the camera shows at the end of a frame, asked before it moves (<see cref="Pit.Presentation.PresentationScene.NextScreenRect"/>).
    /// </summary>
    public sealed class PresentationSceneTests
    {
        private const float Zoom = 3f;

        private readonly Vector3 _back = new Vector3(0f, 0f, -10f);
        private PresentationRig _rig = null!;

        [SetUp]
        public void CreateScene()
        {
            _rig = new PresentationRig();
            _rig.PlaceCamera(Vector2.zero, Zoom);
        }

        [TearDown]
        public void DestroyScene()
        {
            _rig.Dispose();
        }

        [Test]
        public void CameraOnItsTarget_TheScreenAsItIs()
        {
            Assert.That(_rig.Scene.NextScreenRect(false, 0.1f), Is.EqualTo(_rig.Scene.ScreenRect()));
        }

        /// <summary>In a long frame the camera goes farther than half a screen when its target is far away.</summary>
        [TestCase(1f / 60f)]
        [TestCase(1f / 10f)]
        [TestCase(1f / 3f)]
        public void CameraGlides_ShowsWhereItComesFromAndWhereItGets(float seconds)
        {
            var composer = _rig.Scene.FollowCamera.gameObject.AddComponent<CinemachinePositionComposer>();
            composer.Damping = Vector3.one;
            var target = new Vector3(60f, -40f, 0f);
            _rig.Scene.CameraTarget.position = target;

            var next = _rig.Scene.NextScreenRect(false, seconds);

            AssertCovers(next, _rig.Scene.ScreenRect());
            _rig.Scene.Camera.transform.position = Damper.Damp(target, composer.Damping, seconds) + _back;
            AssertCovers(next, _rig.Scene.ScreenRect());
        }

        /// <summary>A step of a glide moves the follow camera with its target at once, by more than a screen, and the damping goes on from there.</summary>
        [TestCase(1f / 60f)]
        [TestCase(1f / 3f)]
        public void CameraMovedFarAndTrailing_ShowsWhereItGets(float seconds)
        {
            var composer = _rig.Scene.FollowCamera.gameObject.AddComponent<CinemachinePositionComposer>();
            composer.Damping = Vector3.one;
            var step = new Vector3(40f, -25f, 0f);
            var rest = new Vector3(30f, 20f, 0f);
            var target = _rig.Scene.CameraTarget;
            target.position = step;
            _rig.Scene.FollowCamera.OnTargetObjectWarped(target, step);
            target.position = step + rest;

            var next = _rig.Scene.NextScreenRect(false, seconds);

            _rig.Scene.Camera.transform.position = step + _back;
            AssertCovers(next, _rig.Scene.ScreenRect());
            _rig.Scene.Camera.transform.position = step + Damper.Damp(rest, composer.Damping, seconds) + _back;
            AssertCovers(next, _rig.Scene.ScreenRect());
        }

        /// <summary>A pan takes the camera along with its target.</summary>
        [Test]
        public void CameraPanned_ShowsWhereItGets()
        {
            var target = new Vector3(-2f, 1.5f, 0f);
            _rig.Scene.CameraTarget.position = target;

            var next = _rig.Scene.NextScreenRect(false, 0f);

            _rig.Scene.Camera.transform.position = target + _back;
            AssertCovers(next, _rig.Scene.ScreenRect());
        }

        [Test]
        public void ZoomOut_TheNewZoomsScreen()
        {
            _rig.Scene.FollowCamera.Lens.OrthographicSize = 2f * Zoom;

            var next = _rig.Scene.NextScreenRect(false, 0.1f);

            _rig.Scene.Camera.orthographicSize = 2f * Zoom;
            AssertCovers(next, _rig.Scene.ScreenRect());
        }

        [Test]
        public void NewMap_TheScreenAroundTheTargetAlone()
        {
            _rig.Scene.CameraTarget.position = new Vector3(60f, -40f, 0f);

            var next = _rig.Scene.NextScreenRect(true, 0.1f);

            _rig.Scene.Camera.transform.position = _rig.Scene.CameraTarget.position + _back;
            AssertCovers(next, _rig.Scene.ScreenRect());
            AssertCovers(_rig.Scene.ScreenRect(), next);
        }

        private void AssertCovers(Rect next, Rect screen)
        {
            const float rounding = 1e-3f;
            Assert.That(next.xMin, Is.LessThanOrEqualTo(screen.xMin + rounding));
            Assert.That(next.yMin, Is.LessThanOrEqualTo(screen.yMin + rounding));
            Assert.That(next.xMax, Is.GreaterThanOrEqualTo(screen.xMax - rounding));
            Assert.That(next.yMax, Is.GreaterThanOrEqualTo(screen.yMax - rounding));
        }
    }
}
