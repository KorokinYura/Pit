using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Tests.Support;
using Pit.UI.Wiki;
using Unity.Collections;
using Unity.Entities;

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

        /// <summary>A quest opens the den, so a new game can come to its leader and get what it drops; two groups in dens of their own make it no second place.</summary>
        [Test]
        public void PackLeader_TheDenOnce_WhileTwoInstancesExist()
        {
            var (leader, claw, key, den) = (new ContentId("pack_leader"), new ContentId("leaders_claw"), new ContentId("wolf_lure"), new ContentId("pack_leader_den"));
            using var sim = new SimTestWorld(_content, decisions: false, enemyDecisions: false, ticks: 1);
            sim.Gold = 1_000_000;
            sim.Give(sim.Stash, "wolf_lure", 2);
            foreach (string name in new[] { "a", "b" })
            {
                sim.SendGroup(sim.CreateGroup(sim.Hire(name, "warrior")), "pack_leader_den");
                Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: in its den");
            }

            using var locations = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            Assert.That(locations.ToComponentDataArray<Location>(Allocator.Temp).ToArray().Count(location => location.DefinitionId == den), Is.EqualTo(2), "precondition");
            var facts = new WikiFacts(sim.World, new ContentAssetIndex(new ShippedContent().LoadCatalog()));

            facts.Read();

            Assert.That(facts.Enemies.Count(enemy => enemy == leader), Is.EqualTo(1));
            Assert.That(facts.PlacesOf(leader), Is.EqualTo(new[] { den }));
            Assert.That(facts.DroppedBy(claw).Select(source => source.EnemyId), Is.EqualTo(new[] { leader }));
            Assert.That((facts.CanBeReached(den), facts.CanBeGot(claw), facts.CanBeGot(key)), Is.EqualTo((true, true, true)));
            Assert.That(facts.QuestsGiving(key), Is.EqualTo(new[] { new ContentId("timber"), new ContentId("wolves_again") }));
        }

        /// <summary>The blade came from a retired quest and the long sword needs it; the rest has no source at all.</summary>
        [Test]
        public void ItemsThatCantBeGot()
        {
            Assert.That(_content.Items.Select(item => item.Key).Where(key => !_facts.CanBeGot(new ContentId(key))), Is.EquivalentTo(new[]
            {
                "coal", "great_axe", "long_sword", "long_sword_blade",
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

            Assert.That(without, Is.EquivalentTo(new[] { "coal", "great_axe", "long_sword_blade" }.Select(key => new ContentId(key))));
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
