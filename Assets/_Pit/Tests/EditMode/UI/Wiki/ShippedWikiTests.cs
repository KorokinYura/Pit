using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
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

        private DismantleRule _dismantling;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            using var subscene = new SimulationSubscene();
            var config = subscene.Find<SimConfigAuthoring>();
            string start = config.StartLocation!.name;
            _sim = new SimTestWorld(_content, decisions: false, startLocation: start);
            _facts = new WikiFacts(_sim.World, new ContentAssetIndex(new ShippedContent().LoadCatalog()));
            _facts.Read();
            _dismantling = new DismantleRule(_sim.GetSingleton<ContentDatabase>().Blob, config.CreateEconomyRules());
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

        /// <summary>
        /// A recipe, the shop, an enemy, a quest still given or dismantling names every shipped item, but for what only a
        /// retired quest gave (the blade) and what nothing gives.
        /// </summary>
        [Test]
        public void EveryShippedItem_HasASource()
        {
            var without = _content.Items.Select(item => new ContentId(item.Key)).Where(item =>
                _facts.RecipesFor(item).Count == 0 && !_facts.IsSold(item) && _facts.DroppedBy(item).Count == 0 && _facts.QuestsGiving(item).Count == 0 && !_facts.IsFromDismantling(item));

            Assert.That(without, Is.EquivalentTo(new[] { "coal", "great_axe", "greywatch_steel", "long_sword_blade" }.Select(key => new ContentId(key))));
        }

        /// <summary>The crystal's page says so.</summary>
        [Test]
        public void Equipment_GivesCrystals_FromRankOneOn()
        {
            var equipment = _content.Items.Where(item => item.Kind == ItemKind.Equipment).ToArray();

            Assert.That(equipment.Select(item => item.Rank >= 1).Distinct().Count(), Is.EqualTo(2), "precondition: below it and from it on");
            Assert.That(equipment.Where(item => _dismantling.CrystalsOf(new ContentId(item.Key)) > 0 != item.Rank >= 1).Select(item => item.Key), Is.Empty);
        }
    }
}
