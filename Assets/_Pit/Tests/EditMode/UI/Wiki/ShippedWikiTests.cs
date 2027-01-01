using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Wiki;

namespace Pit.Tests.UI.Wiki
{
    /// <summary>The wiki's facts of the shipped content, in a new game as the game's config begins it.</summary>
    public sealed class ShippedWikiTests
    {
        private readonly ContentDefinitions _content = new ShippedContent().Create();
        private SimTestWorld _sim = null!;
        private WikiFacts _facts = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            using var subscene = new SimulationSubscene();
            string start = subscene.Find<SimConfigAuthoring>().StartLocation!.name;
            _sim = new SimTestWorld(_content, decisions: false, startLocation: start);
            _facts = new WikiFacts(_sim.World, new ContentAssetIndex(new ShippedContent().LoadCatalog()));
            _facts.Read();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _sim?.Dispose();
        }

        [Test]
        public void EveryEnemyButTheDummy_IsThere_AndHasAPlace()
        {
            var enemies = _content.Enemies.Where(enemy => !enemy.IsDummy).Select(enemy => enemy.Key).ToArray();

            Assert.That(_facts.Enemies, Is.EquivalentTo(enemies.Select(key => new ContentId(key))));
            Assert.That(enemies.Where(key => _facts.PlacesOf(new ContentId(key)).Count == 0), Is.Empty, "without a place");
        }

        [Test]
        public void OnlyTheOldField_CantBeReached()
        {
            Assert.That(_content.Locations.Select(location => location.Key).Where(key => !_facts.CanBeReached(new ContentId(key))), Is.EqualTo(new[] { "field" }));
        }

        /// <summary>The wolf lives in the old field alone, the blade came from a retired quest and the long sword needs it; the rest has no source at all.</summary>
        [Test]
        public void ItemsThatCantBeGot()
        {
            Assert.That(_content.Items.Select(item => item.Key).Where(key => !_facts.CanBeGot(new ContentId(key))), Is.EquivalentTo(new[]
            {
                "coal", "great_axe", "greywatch_steel", "long_sword", "long_sword_blade", "wolf_pelt", "wolf_tail",
            }));
        }
    }
}
