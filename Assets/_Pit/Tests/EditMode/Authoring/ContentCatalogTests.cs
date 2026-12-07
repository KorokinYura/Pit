using NUnit.Framework;
using Pit.Tests.Support;

namespace Pit.Tests.Authoring
{
    /// <summary>
    /// The one shipped content catalog: the Simulation subscene bakes the same asset that Main.unity's scope reads
    /// (MainSceneTests.MainScene_ScopeHasCatalog checks that side), and it lists each asset once.
    /// </summary>
    public sealed class ContentCatalogTests
    {
        [Test]
        public void ShippedSubscene_BakesTheShippedCatalog()
        {
            using var subscene = new SimulationSubscene();

            Assert.That(subscene.Catalog, Is.SameAs(new ShippedContent().LoadCatalog()), $"{SimulationSubscene.Path} bakes {ShippedContent.CatalogPath}");
        }

        [Test]
        public void ShippedCatalog_EachAssetOnce()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;

            Assert.That(assets, Is.Not.Empty);
            for (int i = 0; i < assets.Count; i++)
            {
                // Unity's null check: it also catches a reference to a deleted asset.
                Assert.That(assets[i] == null, Is.False, $"catalog entry {i} is empty");
            }

            Assert.That(assets, Is.Unique, "no asset listed twice");
        }
    }
}
