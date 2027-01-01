using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.Tests.Support;
using Pit.UI.Wiki;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.UI.Wiki
{
    /// <summary>The content turned round for the wiki, over the test content with what each test adds.</summary>
    public sealed class WikiFactsTests
    {
        private const double Tolerance = 1e-9;
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Sword = "rusty_sword";
        private const string Tail = "rat_tail";

        private ContentDefinitions _content = null!;
        private WikiStage? _stage;

        [SetUp]
        public void SetUp()
        {
            _content = new TestContent().Create();
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _stage = null;
        }

        [Test]
        public void Enemies_InTheCatalogsOrder_WithoutDummies()
        {
            new DummyContent().Add(_content);
            AddEnemy("bat");

            Assert.That(Facts().Enemies, Is.EqualTo(Ids(Rat, King, "bat")));
        }

        [Test]
        public void DropsOf_EachEntry_WithItsOwnChanceAndCount()
        {
            Loot(Rat).Entries.Add(new LootEntryDefinition { Item = Tail, ChancePermille = 250, Min = 2, Max = 4 });

            var drops = Facts().DropsOf(Id(Rat));

            Assert.That(drops.Select(drop => (drop.ItemId, drop.Chance, drop.Min, drop.Max)), Is.EqualTo(new[] { (Id(Tail), 1.0, 1, 1), (Id(Sword), 0.1, 1, 1), (Id(Tail), 0.25, 2, 4) }));
        }

        /// <summary>The content may keep an entry at chance 0: it never drops, so its line could never open.</summary>
        [Test]
        public void EntryWithoutAChance_IsNoDrop()
        {
            Loot(Rat).Entries.Add(new LootEntryDefinition { Item = "coal", ChancePermille = 0, Min = 1, Max = 1 });

            Assert.That(Facts().DropsOf(Id(Rat)).Select(drop => drop.ItemId), Is.EqualTo(Ids(Tail, Sword)));
            Assert.That(Facts().DroppedBy(Id("coal")), Is.Empty);
        }

        [Test]
        public void RareListsOf_EachRoll_WithTheChanceOfTheWholeList()
        {
            AddRoll(Rat, 1000, "iron_sword", "iron_helmet");
            AddRoll(Rat, 500, "great_axe");

            var lists = Facts().RareListsOf(Id(Rat));

            Assert.That(lists.Select(list => list.Chance), Is.EqualTo(new[] { 0.001, 0.0005 }));
            Assert.That(lists[0].Items, Is.EqualTo(Ids("iron_sword", "iron_helmet")));
            Assert.That(lists[1].Items, Is.EqualTo(Ids("great_axe")));
            Assert.That(Facts().RareListsOf(Id(King)), Is.Empty);
        }

        /// <summary>One in ten by its entry, one in four by its half of a list that comes every other time: 1 − 0.9 × 0.75.</summary>
        [Test]
        public void DroppedBy_AnEntryAndAList_JoinsTheChances()
        {
            AddRoll(Rat, 500_000, Sword, "crystal");

            var rat = Facts().DroppedBy(Id(Sword)).Single(source => source.EnemyId == Id(Rat));

            Assert.That(rat.Chance, Is.EqualTo(0.325).Within(Tolerance));
        }

        [Test]
        public void DroppedBy_TwoLists_JoinsTheChances()
        {
            AddRoll(Rat, 500_000, "crystal", "coal");
            AddRoll(Rat, 200_000, "crystal");

            var sources = Facts().DroppedBy(Id("crystal"));

            Assert.That(sources.Select(source => source.EnemyId), Is.EqualTo(Ids(Rat)));
            Assert.That(sources[0].Chance, Is.EqualTo(0.4).Within(Tolerance));
        }

        [Test]
        public void DroppedBy_TheLikeliestFirst_EqualOnesInTheCatalogsOrder()
        {
            Loot(King).Entries.Find(entry => entry.Item == Sword).ChancePermille = 900;
            foreach (string enemy in new[] { "bat", "crow", "newt", "toad" })
            {
                AddEnemy(enemy);
            }

            Assert.That(Facts().DroppedBy(Id(Sword)).Select(source => source.EnemyId), Is.EqualTo(Ids(King, Rat)));
            Assert.That(Facts().DroppedBy(Id(Tail)).Select(source => source.EnemyId), Is.EqualTo(Ids(Rat, King, "bat", "crow", "newt", "toad")));
        }

        [Test]
        public void PlacesOf_TwoZonesInOneLocation_ListsItOnce()
        {
            Location("field").SpawnZones.Add(new TestContent().Zone(Rat, 100, new int2(4, 4)));
            Location("cellar").SpawnZones.Add(new TestContent().Zone(Rat, 100, new int2(4, 4)));

            Assert.That(Facts().PlacesOf(Id(Rat)), Is.EqualTo(Ids("field", "cellar")));
        }

        [Test]
        public void QuestsGiving_WithoutTheRetired()
        {
            _content.Quests.Add(new QuestDefinition { Key = "second", Objectives = _content.Quests[0].Objectives, RewardItems = { new QuestRewardDefinition { Item = "rage_potion" } } });
            _content.Quests.Find(quest => quest.Key == "king_slayer").IsRetired = true;

            Assert.That(Facts().QuestsGiving(Id("rage_potion")), Is.EqualTo(Ids("rat_hunt", "second")));
            Assert.That(Facts().QuestsGiving(Id("long_sword_blade")), Is.Empty);
        }

        [Test]
        public void Recipes_ThatMakeAnItem_AndThatUseIt()
        {
            _content.Recipes.Add(new RecipeDefinition { Key = "coal_from_leather", Result = "coal", Ingredients = { new RecipeIngredientDefinition { Item = "leather" } } });

            Assert.That(Facts().RecipesFor(Id("long_sword")), Is.EqualTo(Ids("long_sword")));
            Assert.That(Facts().RecipesUsing(Id("leather")), Is.EqualTo(Ids("treated_leather", "coal_from_leather")));
            Assert.That(Facts().RecipesUsing(Id("coal")), Is.EqualTo(Ids("long_sword")));
            Assert.That(Facts().RecipesFor(Id("leather")), Is.Empty);
            Assert.That(Facts().ResultOf(Id("long_sword")), Is.EqualTo(Id("long_sword")));
            Assert.That(Facts().IngredientsOf(Id("long_sword")).Select(ingredient => (ingredient.Item, ingredient.Count)), Is.EqualTo(new[] { (Id("long_sword_blade"), 1), (Id("iron_ore"), 3), (Id("coal"), 2), (Id("crystal"), 10) }));
            Assert.That((Facts().ResultOf(Id("no_recipe")), Facts().IngredientsOf(Id("no_recipe")).Count), Is.EqualTo((default(ContentId), 0)));
        }

        /// <summary>All of its clan, itself too, however far each comes from: a clan's enemies have a reach, the content build asks for it.</summary>
        [Test]
        public void ClanOf_TheHelpers_WithTheirReach()
        {
            AddEnemy("wolf", "wolves", 8f);
            AddEnemy("fox", "foxes", 8f);
            AddEnemy("wolf_cub", "wolves", 0.5f);

            Assert.That(Facts().ClanOf(Id("wolf")), Is.EqualTo(Ids("wolf", "wolf_cub")));
            Assert.That(Facts().ClanOf(Id("wolf_cub")), Is.EqualTo(Ids("wolf", "wolf_cub")));
            Assert.That(Facts().ClanOf(Id("fox")), Is.EqualTo(Ids("fox")));
            Assert.That(Facts().ClanOf(Id(Rat)), Is.Empty);
        }

        [Test]
        public void IsSold_TheShopsGoodsAlone()
        {
            Assert.That((Facts().IsSold(Id("iron_sword")), Facts().IsSold(Id("great_axe"))), Is.EqualTo((true, false)));
        }

        /// <summary>The shop window shows the hub's shop alone.</summary>
        [Test]
        public void GoodsOfAnotherShop_AreNotSold()
        {
            _content.Shops.Add(new ShopDefinition { Key = "far_store", Items = { "great_axe" } });

            Assert.That((Facts().IsSold(Id("iron_sword")), Facts().IsSold(Id("great_axe")), Facts().CanBeGot(Id("great_axe"))), Is.EqualTo((true, false, false)));
        }

        [Test]
        public void HasEntry_EveryEnemyButTheDummies()
        {
            new DummyContent().Add(_content);

            Assert.That((Facts().HasEntry(Id(Rat)), Facts().HasEntry(Id(DummyContent.Dummy)), Facts().HasEntry(Id("no_such_thing"))), Is.EqualTo((true, false, false)));
        }

        /// <summary>The rat's tail from the field, where the game starts; the king's cellar has nothing that leads to it.</summary>
        [Test]
        public void CanBeGot_ADropOfAnEnemyInReach()
        {
            Loot(Rat).Entries.Add(new LootEntryDefinition { Item = "coal", ChancePermille = 1, Min = 1, Max = 1 });
            AddRoll(Rat, 1, "great_axe");
            Loot(King).Entries.Add(new LootEntryDefinition { Item = "iron_ore", ChancePermille = 1000, Min = 1, Max = 1 });

            Assert.That(Got(Facts("field"), Tail, "coal", "great_axe", "iron_ore"), Is.EqualTo(new[] { Tail, "coal", "great_axe" }));
        }

        [Test]
        public void CanBeGot_NotByAnEntryWithoutAChance()
        {
            Loot(Rat).Entries.Add(new LootEntryDefinition { Item = "coal", ChancePermille = 0, Min = 1, Max = 1 });

            Assert.That(Got(Facts("field"), Tail, "coal"), Is.EqualTo(new[] { Tail }));
        }

        [Test]
        public void CanBeGot_TheShopsGoods_AndTheCrystal()
        {
            Assert.That(Got(Facts("arena"), "iron_sword", "crystal", "fur_cloak"), Is.EqualTo(new[] { "iron_sword", "crystal" }));
        }

        [Test]
        public void CanBeGot_AQuestsReward_UnlessTheQuestIsNoLongerGiven()
        {
            Reward("old_gift", "coal", isRetired: true);
            Reward("gift", "iron_ore", isRetired: false);

            Assert.That(Got(Facts("arena"), "coal", "iron_ore"), Is.EqualTo(new[] { "iron_ore" }));
        }

        /// <summary>Of a class that can't begin a game too: it can be hired later.</summary>
        [Test]
        public void CanBeGot_StartingGear()
        {
            var hired = _content.Classes.Find(candidate => !candidate.IsStarter);
            Assert.That(hired, Is.Not.Null, "precondition: a class that is no starter");
            hired.StartingGear.Add("cloth_cloak");

            Assert.That(Got(Facts("arena"), "cloth_cloak", "cloth_hood"), Is.EqualTo(new[] { "cloth_cloak" }));
        }

        /// <summary>The blade comes from a quest and the crystals from dismantling; ore and coal from nowhere, until a quest gives them.</summary>
        [Test]
        public void CanBeGot_ARecipesResult_OnlyWithEveryIngredient()
        {
            Reward("gift", "iron_ore", isRetired: false);
            Assert.That(Got(Facts("arena"), "long_sword", "long_sword_blade", "coal"), Is.EqualTo(new[] { "long_sword_blade" }));
            _stage!.Dispose();
            _stage = null;

            Reward("warm_gift", "coal", isRetired: false);

            Assert.That(Got(Facts("arena"), "long_sword", "long_sword_blade", "coal"), Is.EqualTo(new[] { "long_sword", "long_sword_blade", "coal" }));
        }

        /// <summary>Each recipe stands before the one that makes its ingredient.</summary>
        [Test]
        public void CanBeGot_ThroughRecipesOneAfterAnother()
        {
            _content.Recipes.Insert(0, Recipe("axe", "great_axe", "coal"));
            _content.Recipes.Insert(1, Recipe("coal", "coal", "treated_leather"));
            Reward("gift", "leather", isRetired: false);

            Assert.That(Got(Facts("arena"), "leather", "treated_leather", "coal", "great_axe"), Is.EqualTo(new[] { "leather", "treated_leather", "coal", "great_axe" }));
        }

        /// <summary>Two recipes that only make each other's ingredient begin nowhere.</summary>
        [Test]
        public void CanBeGot_NotByRecipesInACircle()
        {
            _content.Recipes.Add(Recipe("to_coal", "coal", "iron_ore"));
            _content.Recipes.Add(Recipe("to_ore", "iron_ore", "coal"));

            Assert.That(Got(Facts("arena"), "coal", "iron_ore"), Is.Empty);
        }

        /// <summary>The cap's page is a reward; nothing gives the shield's, and nothing teaches the old recipe, which only an old save knows.</summary>
        [Test]
        public void CanBeGot_ByALearnedRecipe_OnlyWhenWhatTeachesItCanBeGot()
        {
            _content = new RecipeContent().Create();
            Result(RecipeContent.Cap, "fur_cloak");
            Result(RecipeContent.Shield, "great_axe");
            Result(RecipeContent.Old, "cloth_cloak");
            Reward("gift", "leather", isRetired: false);
            Reward("lesson", RecipeContent.CapPage, isRetired: false);

            Assert.That(Got(Facts("arena"), "fur_cloak", "great_axe", "cloth_cloak", RecipeContent.ShieldPage), Is.EqualTo(new[] { "fur_cloak" }));
        }

        [Test]
        public void IsFromDismantling_TheCrystalAlone()
        {
            Assert.That((Facts().IsFromDismantling(Id("crystal")), Facts().IsFromDismantling(Id("coal")), Facts().IsFromDismantling(default)), Is.EqualTo((true, false, false)));
        }

        /// <summary>The start, the hub, where a quest opens and where a passage leads; the field has none of these.</summary>
        [Test]
        public void CanBeReached_StartHubQuestAndPassage()
        {
            new PassageContent().Add(_content);
            AddOpeningQuest("way", "den", isRetired: false);
            _content.Locations.Add(new LocationDefinition { Key = "den", Size = new int2(8, 8), EntryPosition = new float2(1.5f, 1.5f) });
            var facts = Facts("arena");

            Assert.That(new[] { "arena", "hub", "den", "cellar", "field" }.Where(place => facts.CanBeReached(Id(place))), Is.EqualTo(new[] { "arena", "hub", "den", "cellar" }));
        }

        [Test]
        public void PlaceOfARetiredQuest_CantBeReached()
        {
            AddOpeningQuest("old_way", "cellar", isRetired: true);

            Assert.That(Facts("arena").CanBeReached(Id("cellar")), Is.False);
        }

        [Test]
        public void Unknown_HasNothing()
        {
            var facts = Facts();
            var unknown = Id("no_such_thing");

            Assert.That(facts.DropsOf(unknown), Is.Empty);
            Assert.That(facts.RareListsOf(unknown), Is.Empty);
            Assert.That(facts.DroppedBy(unknown), Is.Empty);
            Assert.That(facts.PlacesOf(unknown), Is.Empty);
            Assert.That(facts.ClanOf(unknown), Is.Empty);
        }

        [Test]
        public void ContentBakedAgain_ReadAnew_TheSameContentIsNot()
        {
            var facts = Facts();
            uint version = facts.Version;
            facts.Read();
            Assert.That(facts.Version, Is.EqualTo(version), "the same content");

            var sim = _stage!.Sim;
            var first = sim.GetSingleton<ContentDatabase>();
            Loot(Rat).Entries.RemoveAll(entry => entry.Item == Sword);
            var blob = new ContentBlobBuilder().Build(_content);
            try
            {
                sim.SetSingleton(new ContentDatabase { Blob = blob });
                facts.Read();

                Assert.That(facts.Version, Is.EqualTo(version + 1));
                Assert.That(facts.DropsOf(Id(Rat)).Select(drop => drop.ItemId), Is.EqualTo(Ids(Tail)));
                Assert.That(facts.DroppedBy(Id(Sword)).Select(source => source.EnemyId), Is.EqualTo(Ids(King)));
            }
            finally
            {
                sim.SetSingleton(first);
                blob.Dispose();
            }
        }

        /// <summary>The config is baked beside the content and may change alone.</summary>
        [Test]
        public void CrystalItemChanged_ReadAnew()
        {
            var facts = Facts();
            var rules = _stage!.Sim.GetSingleton<EconomyRules>();
            rules.CrystalItemId = Id("coal");
            _stage.Sim.SetSingleton(rules);

            facts.Read();

            Assert.That((facts.IsFromDismantling(Id("coal")), facts.IsFromDismantling(Id("crystal"))), Is.EqualTo((true, false)));
        }

        /// <summary>It is baked beside the content too.</summary>
        [Test]
        public void StartLocationChanged_ReadAnew()
        {
            var facts = Facts("field");
            uint version = facts.Version;
            _stage!.Sim.SetSingleton(new StartLocation { LocationId = Id("cellar") });

            facts.Read();

            Assert.That((facts.CanBeReached(Id("cellar")), facts.CanBeReached(Id("field")), facts.Version), Is.EqualTo((true, false, version + 1)));
        }

        /// <summary>While a subscene is baked again its singletons are gone for a moment.</summary>
        [Test]
        public void ContentMissing_KeepsWhatItHas()
        {
            var facts = Facts();
            uint version = facts.Version;
            using var content = _stage!.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _stage.Sim.EntityManager.DestroyEntity(content.GetSingletonEntity());

            facts.Read();

            Assert.That((facts.Version, facts.Enemies.Count), Is.EqualTo((version, 2)));
        }

        private WikiFacts Facts(string? startLocation = null)
        {
            _stage ??= new WikiStage(_content, startLocation);
            return _stage.Facts;
        }

        private ContentId Id(string key) => new ContentId(key);

        private ContentId[] Ids(params string[] keys) => keys.Select(Id).ToArray();

        /// <summary>Those of the items that a new game can get, in the given order.</summary>
        private IEnumerable<string> Got(WikiFacts facts, params string[] items) => items.Where(item => facts.CanBeGot(Id(item)));

        private void Result(string recipe, string item) => _content.Recipes.Find(candidate => candidate.Key == recipe).Result = item;

        private RecipeDefinition Recipe(string key, string result, string ingredient)
        {
            return new RecipeDefinition { Key = key, Result = result, IsKnownFromStart = true, Ingredients = { new RecipeIngredientDefinition { Item = ingredient } } };
        }

        private void Reward(string quest, string item, bool isRetired)
        {
            _content.Quests.Add(new QuestDefinition { Key = quest, Objectives = _content.Quests[0].Objectives, RewardItems = { new QuestRewardDefinition { Item = item } }, IsRetired = isRetired });
        }

        private LootTableDefinition Loot(string enemy) => _content.LootTables.Find(table => table.Key == enemy + "_loot");

        private LocationDefinition Location(string key) => _content.Locations.Find(location => location.Key == key);

        private void AddRoll(string enemy, int chancePerMillion, params string[] items)
        {
            Loot(enemy).Rolls.Add(new LootRollDefinition { ChancePerMillion = chancePerMillion, Items = items.ToList() });
        }

        private void AddOpeningQuest(string key, string location, bool isRetired)
        {
            _content.Quests.Add(new QuestDefinition { Key = key, Objectives = _content.Quests[0].Objectives, OpensLocations = new List<string> { location }, IsRetired = isRetired });
        }

        /// <summary>A rat by another name, which always drops a tail.</summary>
        private void AddEnemy(string key, string clan = "", float assistRange = 0f)
        {
            var rat = _content.Enemies.Find(enemy => enemy.Key == Rat);
            _content.Enemies.Add(new EnemyDefinition { Key = key, BodyRadius = rat.BodyRadius, Stats = rat.Stats, BasicAttackSkill = rat.BasicAttackSkill, LootTable = key + "_loot", AggroRange = rat.AggroRange, LeashRange = rat.LeashRange, Clan = clan, AssistRange = assistRange });
            _content.LootTables.Add(new LootTableDefinition { Key = key + "_loot", Entries = { new LootEntryDefinition { Item = Tail, ChancePermille = 1000, Min = 1, Max = 1 } } });
        }
    }
}
