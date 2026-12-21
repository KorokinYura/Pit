using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.Tests.UI
{
    /// <summary>The one look of what can't be used now: grey, and as dark as a dimmed slot under its overlay.</summary>
    public sealed class DimmedLookTests
    {
        private UiConfig _config = null!;
        private GameObject _object = null!;
        private Image _image = null!;

        [SetUp]
        public void SetUp()
        {
            _config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
            _object = new GameObject("icon", typeof(RectTransform), typeof(Image));
            _image = _object.GetComponent<Image>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_object);
        }

        /// <summary>The overlay blends in linear color: it leaves 1 - its alpha of what is under it, so the tint does too.</summary>
        [Test]
        public void Darkening_IsTheSlotOverlays()
        {
            var darkening = new DimmedLook(_config).Darkening.linear;

            Assert.That(darkening.r, Is.EqualTo(1f - _config.DimmedSlotColor.a).Within(0.001f));
            Assert.That(darkening.g, Is.EqualTo(darkening.r).Within(0.0001f));
            Assert.That(darkening.b, Is.EqualTo(darkening.r).Within(0.0001f));
            Assert.That(darkening.a, Is.EqualTo(1f), "opaque");
        }

        [Test]
        public void Paint_GreyAndDark_ThenPlainAgain()
        {
            var plain = new Color(0.9f, 0.8f, 0.7f, 1f);
            var look = new DimmedLook(_config);

            look.Paint(_image, true, plain);
            Assert.That(_image.material, Is.SameAs(_config.DimmedIconMaterial));
            Assert.That(_image.color, Is.EqualTo(look.Darkening));

            look.Paint(_image, false, plain);
            Assert.That(_image.material, Is.SameAs(Graphic.defaultGraphicMaterial), "the default UI material");
            Assert.That(_image.color, Is.EqualTo(plain));
        }
    }
}
