using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Pit.Tests.Presentation
{
    public sealed class FieldCurtainTests
    {
        private const int Mask = 5;

        private PresentationRig _rig = null!;
        private FakeCameraRenderer _renderer = null!;
        private FieldCurtain _curtain = null!;

        [SetUp]
        public void Create()
        {
            _rig = new PresentationRig();
            _rig.Scene.Camera.cullingMask = Mask;
            _renderer = new FakeCameraRenderer();
            _curtain = new FieldCurtain(_rig.Scene, _rig.Destroyer, _renderer);
        }

        [TearDown]
        public void Dispose()
        {
            _curtain.Dispose();
            _rig.Dispose();
        }

        /// <summary>No canvas is drawn at rest, and no pointer ever meets this one.</summary>
        [Test]
        public void AtRest_OffAndOutOfThePointersWay()
        {
            var canvas = Canvas();

            Assert.That(canvas.enabled, Is.False);
            Assert.That(_curtain.IsShown, Is.False);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.EqualTo(FieldCurtain.Order));
            Assert.That(canvas.GetComponent<GraphicRaycaster>() == null, Is.True);
            Assert.That(Image().raycastTarget, Is.False);
        }

        [Test]
        public void Picture_CoversTheFieldAndSwitchesTheCameraOff()
        {
            _curtain.TakePicture();
            _curtain.ShowPicture(0.5f);

            Assert.That(_curtain.IsShown, Is.True);
            Assert.That(Image().color.a, Is.EqualTo(1f));
            Assert.That(_rig.Scene.Camera.cullingMask, Is.Zero);
        }

        /// <summary>A switch during a fade takes another picture: the camera's own mask must not be lost to the 0.</summary>
        [Test]
        public void PictureTwice_MaskKept()
        {
            _curtain.TakePicture();
            _curtain.TakePicture();
            _curtain.Hide();

            Assert.That(_rig.Scene.Camera.cullingMask, Is.EqualTo(Mask));
        }

        /// <summary>Both darken alike: what the veil lets through is the light the picture has at the same darkness.</summary>
        [TestCase(0f)]
        [TestCase(0.3f)]
        [TestCase(0.8f)]
        [TestCase(1f)]
        public void Veil_AsDarkAsThePicture(float darkness)
        {
            _curtain.ShowField(darkness);

            var color = Image().color;
            Assert.That(new Color(color.r, color.g, color.b), Is.EqualTo(Color.black));
            Assert.That(1f - color.a, Is.EqualTo(Mathf.GammaToLinearSpace(1f - darkness)).Within(1e-5f));
        }

        [Test]
        public void Field_CameraOnAndPictureGivenBack()
        {
            _curtain.TakePicture();
            _curtain.ShowPicture(1f);

            _curtain.ShowField(1f);

            Assert.That(_curtain.Picture == null, Is.True);
            Assert.That(Image().texture == null, Is.True);
            Assert.That(_rig.Scene.Camera.cullingMask, Is.EqualTo(Mask));
        }

        [Test]
        public void Dispose_CameraOnAndCanvasGone()
        {
            _curtain.TakePicture();
            _curtain.ShowPicture(1f);

            _curtain.Dispose();

            Assert.That(_rig.Scene.Camera.cullingMask, Is.EqualTo(Mask));
            Assert.That(_rig.Scene.GetComponentInChildren<RawImage>(true) == null, Is.True);
        }

        /// <summary>Black stands for a picture that failed, and the camera gets its mask back.</summary>
        [Test]
        public void PictureFails_BlackShownAndMaskKept()
        {
            _renderer.Fails = true;
            LogAssert.Expect(LogType.Exception, new Regex(FakeCameraRenderer.Failure));

            _curtain.TakePicture();
            _curtain.ShowPicture(0f);

            Assert.That(_curtain.Picture == null, Is.True);
            Assert.That(Image().color, Is.EqualTo(Color.black));
            _curtain.Hide();
            Assert.That(_rig.Scene.Camera.cullingMask, Is.EqualTo(Mask));
        }

        private Canvas Canvas()
        {
            return _rig.Scene.GetComponentInChildren<Canvas>(true);
        }

        private RawImage Image()
        {
            return _rig.Scene.GetComponentInChildren<RawImage>(true);
        }
    }
}
