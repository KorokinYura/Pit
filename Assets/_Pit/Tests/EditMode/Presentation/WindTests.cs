using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;

namespace Pit.Tests.Presentation
{
    /// <summary>The wind's own material. What it draws: PlantShaderTests (PlayMode).</summary>
    public sealed class WindTests
    {
        private PresentationConfig _config = null!;
        private Wind _wind = null!;

        [SetUp]
        public void CreateWind()
        {
            _config = new ShippedPresentation().LoadConfig();
            _wind = new Wind(_config, new ViewDestroyer());
        }

        [TearDown]
        public void DisposeWind()
        {
            _wind.Dispose();
        }

        [Test]
        public void PlantMaterial_IsACopy()
        {
            Assert.That(_wind.PlantMaterial, Is.Not.SameAs(_config.PlantMaterial), "play never changes the asset");
            Assert.That(_wind.PlantMaterial.shader, Is.SameAs(_config.PlantMaterial.shader));
            Assert.That(_wind.PlantMaterial.enableInstancing, Is.False);
        }

        [Test]
        public void Dispose_DestroysIt()
        {
            _wind.Dispose();

            Assert.That(_wind.PlantMaterial == null, Is.True);
            Assert.That(_config.PlantMaterial != null, Is.True, "the asset stays");
        }
    }
}
