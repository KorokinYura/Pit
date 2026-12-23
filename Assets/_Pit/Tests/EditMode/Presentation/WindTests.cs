using System.Reflection;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The wind's own material and what each frame writes to it. What it draws: PlantShaderTests (PlayMode).</summary>
    public sealed class WindTests
    {
        private const float FrameSeconds = 1f / 60f;
        private const float Tolerance = 1e-5f;

        private PresentationConfig _config = null!;
        private Wind _wind = null!;

        [SetUp]
        public void CreateWind()
        {
            // A copy: the tests change its values.
            _config = Object.Instantiate(new ShippedPresentation().LoadConfig());
            _config.WindStrength = 0.5f;
            _config.GustSpeed = 0.63f;
            _config.GustSize = new Vector2(1.25f, 0.75f);
            _config.MaxWindStep = 0.1f;
            _wind = new Wind(_config, new ViewDestroyer());
        }

        [TearDown]
        public void DisposeWind()
        {
            _wind.Dispose();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void PlantMaterial_IsACopy()
        {
            Assert.That(_wind.PlantMaterial, Is.Not.SameAs(_config.PlantMaterial), "play never changes the asset");
            Assert.That(_wind.PlantMaterial.shader, Is.SameAs(_config.PlantMaterial.shader));
            Assert.That(_wind.PlantMaterial.enableInstancing, Is.False);
        }

        [Test]
        public void Sync_MovesTheGusts()
        {
            _wind.Sync(0.05f);
            _wind.Sync(0.03f);

            Assert.That(Clock, Is.EqualTo(0.08f).Within(Tolerance));
            Assert.That(Flow, Is.EqualTo(0.08f * _config.GustSpeed).Within(Tolerance));
            Assert.That(Strength, Is.EqualTo(_config.WindStrength));
            var gustSize = _wind.PlantMaterial.GetVector("_WindGustSize");
            Assert.That(new Vector2(gustSize.x, gustSize.y), Is.EqualTo(_config.GustSize));
        }

        [Test]
        public void NoStrength_WritesNoBend()
        {
            _config.WindStrength = 0f;

            _wind.Sync(FrameSeconds);

            Assert.That(Strength, Is.Zero, "the shader multiplies the bend and the flutter by it");
        }

        /// <summary>A hitch, or the window back after hours: the plants go on from where they were.</summary>
        [Test]
        public void LongFrame_MovesAtMostMaxWindStep()
        {
            _wind.Sync(3600f);

            Assert.That(Clock, Is.EqualTo(_config.MaxWindStep).Within(Tolerance));
            Assert.That(Flow, Is.EqualTo(_config.MaxWindStep * _config.GustSpeed).Within(Tolerance));
        }

        /// <summary>A day's clock in a float would move by whole 1/128 of a second: the material gets it wrapped.</summary>
        [Test]
        public void AfterADay_AFrameStillMovesTheClock()
        {
            _config.MaxWindStep = 3600f;
            for (int hour = 0; hour < 24; hour++)
            {
                _wind.Sync(3600f);
            }

            for (int frame = 0; frame < 10; frame++)
            {
                float clock = Clock;
                float flow = Flow;

                _wind.Sync(FrameSeconds);

                Assert.That(Clock - clock, Is.EqualTo(FrameSeconds).Within(10).Percent, $"the clock in frame {frame}");
                Assert.That(Flow - flow, Is.EqualTo(FrameSeconds * _config.GustSpeed).Within(10).Percent, $"the gusts in frame {frame}");
            }
        }

        /// <summary>What is past the end of the pattern stays, so the frame that wraps is as long as any other.</summary>
        [Test]
        public void Wrap_KeepsTheRemainder()
        {
            _config.MaxWindStep = 1000f;
            _config.GustSpeed = 10f;

            _wind.Sync((float)_wind.ClockPeriod + 0.5f);
            Assert.That(Clock, Is.EqualTo(0.5f).Within(Tolerance));

            _wind.Dispose();
            _wind = new Wind(_config, new ViewDestroyer());
            _wind.Sync((float)(_wind.FlowPeriod / _config.GustSpeed) + 0.5f);
            Assert.That(Flow, Is.EqualTo(5f).Within(1e-4f));
        }

        /// <summary>A gust size typed over in play passes through 0: it is lifted, and the wind goes on when it is whole again.</summary>
        [Test]
        public void GustSizeThroughZero_TheWindStaysFinite()
        {
            _wind.Sync(FrameSeconds);

            _config.GustSize = Vector2.zero;
            Validate();
            Assert.That(_config.GustSize.x, Is.GreaterThan(0f));
            Assert.That(_config.GustSize.y, Is.GreaterThan(0f));
            _wind.Sync(FrameSeconds);
            Assert.That(float.IsFinite(Flow), Is.True, $"at the least size: {Flow}");

            _config.GustSize = new Vector2(1.5f, 0.95f);
            Validate();
            Assert.That(_config.GustSize, Is.EqualTo(new Vector2(1.5f, 0.95f)), "a sane size is kept");
            float flow = Flow;
            _wind.Sync(FrameSeconds);
            Assert.That(Flow - flow, Is.EqualTo(FrameSeconds * _config.GustSpeed).Within(Tolerance), "the gusts go on");
        }

        [Test]
        public void SteadyFrame_NoAllocation()
        {
            _wind.Sync(FrameSeconds);

            Assert.That(() => _wind.Sync(FrameSeconds), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Dispose_DestroysIt()
        {
            _wind.Dispose();

            Assert.That(_wind.PlantMaterial == null, Is.True);
            Assert.That(_config.PlantMaterial != null, Is.True, "the asset stays");
        }

        private void Validate()
        {
            // Unity calls it when the inspector changes a value.
            typeof(PresentationConfig).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_config, null);
        }

        private float Clock => _wind.PlantMaterial.GetFloat("_WindTime");

        private float Flow => _wind.PlantMaterial.GetFloat("_WindFlow");

        private float Strength => _wind.PlantMaterial.GetFloat("_WindStrength");
    }
}
