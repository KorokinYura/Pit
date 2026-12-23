using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Tests.Support;

namespace Pit.Tests.Presentation
{
    /// <summary>The material units and arrows share. An arrow has it: <see cref="ProjectileViewsTests"/>; what it draws: PlantShaderTests (PlayMode).</summary>
    public sealed class SortedSpriteMaterialTests
    {
        private PresentationRig _rig = null!;

        [SetUp]
        public void CreateRig()
        {
            _rig = new PresentationRig();
        }

        [TearDown]
        public void DisposeRig()
        {
            _rig.Dispose();
        }

        /// <summary>The renderer starts a new batch where the shader or its keywords change from one sprite to the next.</summary>
        [Test]
        public void UnitsAndTiles_ShareTheShader()
        {
            var tiles = _rig.Wind.PlantMaterial;
            var view = new UnitViewFactory(_rig.Scene, _rig.Config, new IsoProjection(_rig.Scene), _rig.SortedSpriteMaterial).Create();

            foreach (var layer in view.Renderers)
            {
                Assert.That(layer.sharedMaterial, Is.SameAs(_rig.SortedSpriteMaterial.Material), layer.name);
                Assert.That(layer.sharedMaterial.shader, Is.SameAs(tiles.shader), layer.name);
                Assert.That(layer.sharedMaterial.shaderKeywords, Is.EquivalentTo(tiles.shaderKeywords), layer.name);
            }

            Assert.That(view.OwnMaterial, Is.SameAs(_rig.SortedSpriteMaterial.Material), "what a flash gives back");
            Assert.That(view.Shadow.sharedMaterial, Is.Not.SameAs(_rig.SortedSpriteMaterial.Material), "on a layer of its own, drawn merged");
        }

        [Test]
        public void Material_HasNoWind()
        {
            Assert.That(_rig.SortedSpriteMaterial.Material, Is.Not.SameAs(_rig.Wind.PlantMaterial), "the wind never reaches it");
            Assert.That(_rig.SortedSpriteMaterial.Material, Is.Not.SameAs(_rig.Config.PlantMaterial), "play never changes the asset");
            Assert.That(_rig.SortedSpriteMaterial.Material.GetFloat("_WindStrength"), Is.Zero);
        }

        /// <summary>With instancing, sprites from an atlas, as the units' are, were drawn with other sprites of its page.</summary>
        [Test]
        public void Material_HasNoInstancing()
        {
            Assert.That(_rig.SortedSpriteMaterial.Material.enableInstancing, Is.False);
        }

        [Test]
        public void Dispose_DestroysIt()
        {
            var sorted = new SortedSpriteMaterial(_rig.Config, new ViewDestroyer());

            sorted.Dispose();

            Assert.That(sorted.Material == null, Is.True);
            Assert.That(_rig.Config.PlantMaterial != null, Is.True, "the asset stays");
        }
    }
}
