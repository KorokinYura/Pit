using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Discovery;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Wiki;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Wiki
{
    /// <summary>What the wiki shows as open, in a game that began in the arena: the village is closed, and nothing leads to the field or the cellar.</summary>
    public sealed class WikiKnowledgeTests
    {
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Village = "hub";

        private WikiStage _stage = null!;

        private WikiKnowledge Knowledge => _stage.Knowledge;

        [SetUp]
        public void SetUp()
        {
            _stage = new WikiStage(new RecipeContent().Create(), "arena");
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void EnemyOfAPlaceNothingLeadsTo_IsNotListed_UntilMet()
        {
            Assert.That(Knowledge.IsListed(Id(Rat)), Is.False);

            _stage.Meet(Rat);
            _stage.Read();

            Assert.That((Knowledge.IsListed(Id(Rat)), Knowledge.IsListed(Id(King))), Is.EqualTo((true, false)));
        }

        [Test]
        public void EnemyOfAPlaceNothingLeadsTo_WithShowAll_IsListed()
        {
            ShowAll();

            Assert.That(Knowledge.IsListed(Id(Rat)), Is.True);
        }

        /// <summary>An old save may have a place open that a new game can't reach.</summary>
        [Test]
        public void EnemyOfAnOpenPlace_IsListed_AndNotMet()
        {
            _stage.Sim.OpenLocation("field");
            _stage.Read();

            Assert.That((Knowledge.IsListed(Id(Rat)), Knowledge.IsMet(Id(Rat)), Knowledge.IsListed(Id(King))), Is.EqualTo((true, false, false)));
        }

        [Test]
        public void EnemyOfAClosedPlaceAQuestOpens_IsListed()
        {
            var content = new TestContent().Create();
            content.Quests.Add(new QuestDefinition { Key = "way", Objectives = content.Quests[0].Objectives, OpensLocations = { "cellar" } });
            using var stage = new WikiStage(content, "arena");

            Assert.That((stage.Knowledge.IsPlaceOpen(Id("cellar")), stage.Knowledge.IsListed(Id(King)), stage.Knowledge.IsListed(Id(Rat))), Is.EqualTo((false, true, false)));
        }

        /// <summary>The arena is open, the village is where every game comes; an old save may have the field.</summary>
        [Test]
        public void Places_OpenOrInReach_AreListed()
        {
            Assert.That((Knowledge.IsPlaceListed(Id("arena")), Knowledge.IsPlaceListed(Id(Village)), Knowledge.IsPlaceListed(Id("field"))), Is.EqualTo((true, true, false)));

            _stage.Sim.OpenLocation("field");
            _stage.Read();

            Assert.That((Knowledge.IsPlaceListed(Id("field")), Knowledge.IsPlaceListed(Id("cellar"))), Is.EqualTo((true, false)));
            ShowAll();
            Assert.That(Knowledge.IsPlaceListed(Id("cellar")), Is.True);
        }

        /// <summary>The shop sells the sword; nothing gives the axe until an old save holds one.</summary>
        [Test]
        public void Item_ThatANewGameCantGet_IsNotListed_UntilOpen()
        {
            Assert.That((Knowledge.IsItemListed(Id("iron_sword")), Knowledge.IsItemOpen(Id("iron_sword")), Knowledge.IsItemListed(Id("great_axe"))), Is.EqualTo((true, false, false)));

            _stage.FindItem("great_axe");
            _stage.Read();

            Assert.That((Knowledge.IsItemListed(Id("great_axe")), Knowledge.IsItemListed(Id("fur_cloak"))), Is.EqualTo((true, false)));
        }

        [Test]
        public void Item_ThatANewGameCantGet_WithShowAll_IsListed()
        {
            ShowAll();

            Assert.That(Knowledge.IsItemListed(Id("great_axe")), Is.True);
        }

        /// <summary>A known recipe opens its items with the village, those that can't be got too, and what is open is listed.</summary>
        [Test]
        public void ItemOfAKnownRecipe_ThatCantBeGot_IsListedOnceTheVillageIsOpen()
        {
            Assert.That((Knowledge.IsItemListed(Id("long_sword")), Knowledge.IsItemListed(Id("coal"))), Is.EqualTo((false, false)));

            OpenVillage();

            Assert.That((Knowledge.IsItemListed(Id("long_sword")), Knowledge.IsItemListed(Id("coal"))), Is.EqualTo((true, true)));
        }

        /// <summary>Content may have made a dummy of an enemy that a save has met.</summary>
        [Test]
        public void Dummy_IsNeverListed()
        {
            using var stage = new WikiStage(new DummyContent().Add(new TestContent().Create()));
            stage.Meet(DummyContent.Dummy, 3);
            stage.Knowledge.CanShowAll = true;
            stage.Knowledge.ShowsAll = true;
            stage.Read();

            Assert.That((stage.Knowledge.IsListed(Id(DummyContent.Dummy)), stage.Knowledge.IsMet(Id(DummyContent.Dummy))), Is.EqualTo((false, false)));
        }

        [Test]
        public void Met_WithItsKills()
        {
            _stage.Meet(Rat, 7);
            _stage.Read();

            Assert.That((Knowledge.IsMet(Id(Rat)), Knowledge.KillsOf(Id(Rat))), Is.EqualTo((true, 7)));
            Assert.That((Knowledge.IsMet(Id(King)), Knowledge.KillsOf(Id(King))), Is.EqualTo((false, 0)));
        }

        [Test]
        public void Kill_Counted_VersionGrows()
        {
            _stage.Meet(Rat, 1);
            _stage.Read();
            uint version = Knowledge.Version;

            _stage.Buffer<MetEnemy>().ElementAt(0).Kills++;
            _stage.Read();

            Assert.That((Knowledge.KillsOf(Id(Rat)), Knowledge.Version), Is.EqualTo((2, version + 1)));
        }

        /// <summary>In a fight the window draws only the kills again.</summary>
        [Test]
        public void Kill_Counted_KeepsTheOpenVersion_ANewEnemyMovesIt()
        {
            _stage.Meet(Rat, 1);
            _stage.Read();
            uint version = Knowledge.OpenVersion;
            _stage.Buffer<MetEnemy>().ElementAt(0).Kills++;
            _stage.Read();
            Assert.That(Knowledge.OpenVersion, Is.EqualTo(version), "a kill");

            _stage.Meet(King);
            _stage.Read();

            Assert.That(Knowledge.OpenVersion, Is.EqualTo(version + 1), "another enemy");
        }

        [Test]
        public void OpenVersion_MovesWithEveryOtherAnswer()
        {
            _stage.FindDrop(Rat, "rusty_sword");
            AssertOpenVersionMoves("a drop");
            _stage.FindItem("great_axe");
            AssertOpenVersionMoves("an item");
            _stage.Sim.OpenLocation(Village);
            AssertOpenVersionMoves("a place");
            _stage.TakenQuests.Add(new ActiveQuest { QuestId = Id("rat_hunt") });
            AssertOpenVersionMoves("a quest");
            _stage.Buffer<LearnedRecipe>().Add(new LearnedRecipe { RecipeId = Id(RecipeContent.Cap) });
            AssertOpenVersionMoves("a recipe");
            uint version = Knowledge.OpenVersion;
            ShowAll();
            Assert.That(Knowledge.OpenVersion, Is.EqualTo(version + 1), "show all");
        }

        /// <summary>A read in the world's current version, then a write outside the systems in it, which the lists' versions don't show.</summary>
        [Test]
        public void WriteAfterAReadInTheSameVersion_IsSeen()
        {
            FillAll();
            _stage.Read();

            _stage.Meet(King);
            _stage.FindDrop(King, "rat_tail");
            _stage.FindItem("fur_cloak");
            _stage.Sim.Tick();
            _stage.Read();

            Assert.That((Knowledge.IsMet(Id(King)), Knowledge.IsDropOpen(Id(King), Id("rat_tail")), Knowledge.IsItemOpen(Id("fur_cloak"))), Is.EqualTo((true, true, true)));
        }

        [Test]
        public void Drop_OpensForItsEnemyAlone()
        {
            _stage.FindDrop(Rat, "rusty_sword");
            _stage.Read();

            Assert.That((Knowledge.IsDropOpen(Id(Rat), Id("rusty_sword")), Knowledge.IsDropOpen(Id(King), Id("rusty_sword")), Knowledge.IsDropOpen(Id(Rat), Id("rat_tail"))), Is.EqualTo((true, false, false)));
        }

        [Test]
        public void FoundItem_IsOpen_BeforeTheVillageToo()
        {
            _stage.FindItem("great_axe");
            _stage.Read();

            Assert.That((Knowledge.IsItemOpen(Id("great_axe")), Knowledge.IsItemOpen(Id("fur_cloak"))), Is.EqualTo((true, false)));
        }

        [Test]
        public void ShopItem_BeforeTheVillage_IsClosed()
        {
            Assert.That(Knowledge.IsItemOpen(Id("iron_sword")), Is.False);
        }

        [Test]
        public void ShopItem_AfterTheVillage_IsOpen()
        {
            OpenVillage();

            Assert.That((Knowledge.IsItemOpen(Id("iron_sword")), Knowledge.IsItemOpen(Id("great_axe"))), Is.EqualTo((true, false)));
        }

        /// <summary>A result, then two ingredients of recipes known from the start.</summary>
        [Test]
        public void RecipeItems_BeforeTheVillage_AreClosed()
        {
            Assert.That((Knowledge.IsItemOpen(Id("long_sword")), Knowledge.IsItemOpen(Id("coal")), Knowledge.IsItemOpen(Id("leather"))), Is.EqualTo((false, false, false)));
        }

        [Test]
        public void RecipeItems_AfterTheVillage_AreOpen()
        {
            OpenVillage();

            Assert.That((Knowledge.IsItemOpen(Id("long_sword")), Knowledge.IsItemOpen(Id("coal")), Knowledge.IsItemOpen(Id("leather"))), Is.EqualTo((true, true, true)));
        }

        /// <summary>A recipe that makes a cloak nobody sells opens it once it is learned.</summary>
        [Test]
        public void RecipeLearned_OpensItsResult()
        {
            var content = new RecipeContent().Create();
            content.Recipes.Find(recipe => recipe.Key == RecipeContent.Cap).Result = "fur_cloak";
            using var stage = new WikiStage(content);
            Assert.That((stage.Knowledge.IsRecipeKnown(Id(RecipeContent.Cap)), stage.Knowledge.IsItemOpen(Id("fur_cloak"))), Is.EqualTo((false, false)));
            uint version = stage.Knowledge.Version;

            stage.Buffer<LearnedRecipe>().Add(new LearnedRecipe { RecipeId = Id(RecipeContent.Cap) });
            stage.Read();

            Assert.That((stage.Knowledge.IsRecipeKnown(Id(RecipeContent.Cap)), stage.Knowledge.IsItemOpen(Id("fur_cloak"))), Is.EqualTo((true, true)));
            Assert.That(stage.Knowledge.Version, Is.EqualTo(version + 1));
        }

        [Test]
        public void Places_OpenOnes()
        {
            Assert.That((Knowledge.IsPlaceOpen(Id("arena")), Knowledge.IsPlaceOpen(Id(Village))), Is.EqualTo((true, false)));
            uint version = Knowledge.Version;

            OpenVillage();

            Assert.That((Knowledge.IsPlaceOpen(Id(Village)), Knowledge.Version), Is.EqualTo((true, version + 1)));
        }

        [Test]
        public void Quest_TakenOrCompleted_IsOpen_AnAbandonedOneIsNot()
        {
            _stage.TakenQuests.Add(new ActiveQuest { QuestId = Id("rat_hunt") });
            _stage.CompletedQuests.Add(new CompletedQuest { QuestId = Id("veteran") });
            _stage.Read();
            Assert.That((Knowledge.IsQuestOpen(Id("rat_hunt")), Knowledge.IsQuestOpen(Id("veteran")), Knowledge.IsQuestOpen(Id("king_slayer"))), Is.EqualTo((true, true, false)));

            _stage.TakenQuests.Clear();
            _stage.Read();

            Assert.That((Knowledge.IsQuestOpen(Id("rat_hunt")), Knowledge.IsQuestOpen(Id("veteran"))), Is.EqualTo((false, true)));
        }

        /// <summary>Quest progress is written at every kill and changes no answer here; a completed quest taken again neither.</summary>
        [Test]
        public void QuestProgress_KeepsTheVersion()
        {
            _stage.TakenQuests.Add(new ActiveQuest { QuestId = Id("rat_hunt") });
            _stage.Read();
            uint version = Knowledge.Version;

            _stage.TakenQuests.ElementAt(0).Progress = new int4(2, 0, 0, 0);
            _stage.CompletedQuests.Add(new CompletedQuest { QuestId = Id("rat_hunt") });
            _stage.Read();

            Assert.That(Knowledge.Version, Is.EqualTo(version));
        }

        [Test]
        public void ShowsAll_WithoutCanShowAll_StaysOff()
        {
            uint version = Knowledge.Version;

            Knowledge.ShowsAll = true;

            Assert.That((Knowledge.ShowsAll, Knowledge.IsItemOpen(Id("great_axe")), Knowledge.Version), Is.EqualTo((false, false, version)));
        }

        [Test]
        public void ShowsAll_OpensEverything()
        {
            uint version = Knowledge.Version;

            ShowAll();

            Assert.That(Knowledge.Version, Is.EqualTo(version + 1));
            Assert.That(OpenAnswers(), Has.All.True);
            Assert.That(Knowledge.KillsOf(Id(Rat)), Is.Zero, "no kill is made up");
        }

        [Test]
        public void ShowsAll_SwitchedOff_ClosesAgain()
        {
            ShowAll();
            uint version = Knowledge.Version;

            Knowledge.ShowsAll = false;

            Assert.That(OpenAnswers(), Has.All.False);
            Assert.That(Knowledge.Version, Is.EqualTo(version + 1));
        }

        [Test]
        public void CanShowAll_TakenAway_ShowsAllGoesOffForGood()
        {
            ShowAll();

            Knowledge.CanShowAll = false;
            Assert.That(Knowledge.ShowsAll, Is.False);
            Knowledge.CanShowAll = true;

            Assert.That((Knowledge.ShowsAll, Knowledge.IsMet(Id(Rat))), Is.EqualTo((false, false)));
        }

        [Test]
        public void Read_WithNothingNew_KeepsTheVersion()
        {
            FillAll();
            _stage.Read();
            uint version = Knowledge.Version;
            uint openVersion = Knowledge.OpenVersion;

            _stage.Sim.Tick();
            _stage.Read();
            _stage.Read();

            Assert.That((Knowledge.Version, Knowledge.OpenVersion), Is.EqualTo((version, openVersion)));
        }

        [Test]
        public void Read_WithNothingNew_NoAllocation()
        {
            FillAll();
            _stage.Read();
            _stage.Sim.Tick();
            _stage.Read();

            Assert.That(() => Knowledge.Read(), Is.Not.AllocatingGCMemory());
            Assert.That(Knowledge.IsMet(Id(Rat)), Is.True, "precondition: something is met");
        }

        /// <summary>The facts made again change answers though no list, place, quest or recipe did.</summary>
        [Test]
        public void StartLocationChanged_ListsItsPlace_BothVersionsGrow()
        {
            Assert.That(Knowledge.IsPlaceListed(Id("cellar")), Is.False, "precondition: nothing leads there");
            uint version = Knowledge.Version;
            uint openVersion = Knowledge.OpenVersion;
            _stage.Sim.SetSingleton(new StartLocation { LocationId = Id("cellar") });

            _stage.Read();

            Assert.That((Knowledge.IsPlaceListed(Id("cellar")), Knowledge.Version, Knowledge.OpenVersion), Is.EqualTo((true, version + 1, openVersion + 1)));
        }

        /// <summary>A loaded save puts its own lists in place of the game's, as many entries or fewer.</summary>
        [Test]
        public void SaveLoaded_ItsLists()
        {
            FillAll();
            _stage.Read();
            uint version = Knowledge.Version;

            _stage.Buffer<MetEnemy>().Clear();
            _stage.Meet(King, 1);
            _stage.Buffer<FoundItem>().Clear();
            _stage.Read();

            Assert.That((Knowledge.IsMet(Id(Rat)), Knowledge.IsMet(Id(King)), Knowledge.IsItemOpen(Id("great_axe"))), Is.EqualTo((false, true, false)));
            Assert.That(Knowledge.Version, Is.EqualTo(version + 1), "one read, one step");
        }

        [Test]
        public void Read_BumpsNoChangeVersion()
        {
            FillAll();
            _stage.Sim.Tick();
            uint before = ChangeVersionOf<MetEnemy>() + ChangeVersionOf<FoundDrop>() + ChangeVersionOf<FoundItem>() + ChangeVersionOf<ActiveQuest>() + ChangeVersionOf<CompletedQuest>();

            _stage.Read();

            Assert.That(Knowledge.IsMet(Id(Rat)), Is.True, "precondition: read");
            Assert.That(ChangeVersionOf<MetEnemy>() + ChangeVersionOf<FoundDrop>() + ChangeVersionOf<FoundItem>() + ChangeVersionOf<ActiveQuest>() + ChangeVersionOf<CompletedQuest>(), Is.EqualTo(before));
        }

        [Test]
        public void WorldWithoutContent_EverythingIsClosed()
        {
            using var world = new World("Empty");
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            try
            {
                var assets = new ContentAssetIndex(catalog);
                var knowledge = new WikiKnowledge(world, new WikiFacts(world, assets), new KnownRecipes(world), new SendableLocations(world, assets), new QuestsReader(world, assets));
                knowledge.Read();

                Assert.That((knowledge.IsListed(Id(Rat)), knowledge.IsItemOpen(Id("iron_sword")), knowledge.Version, knowledge.OpenVersion), Is.EqualTo((false, false, 0u, 0u)));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        private ContentId Id(string key) => new ContentId(key);

        private void OpenVillage()
        {
            _stage.Sim.OpenLocation(Village);
            _stage.Read();
        }

        private void AssertOpenVersionMoves(string reason)
        {
            uint version = Knowledge.OpenVersion;
            _stage.Read();
            Assert.That(Knowledge.OpenVersion, Is.EqualTo(version + 1), reason);
        }

        private void ShowAll()
        {
            Knowledge.CanShowAll = true;
            Knowledge.ShowsAll = true;
        }

        /// <summary>One answer of each kind that is closed in this game.</summary>
        private IEnumerable<bool> OpenAnswers()
        {
            return new[]
            {
                Knowledge.IsListed(Id(Rat)), Knowledge.IsMet(Id(Rat)), Knowledge.IsDropOpen(Id(Rat), Id("rusty_sword")), Knowledge.IsItemOpen(Id("great_axe")),
                Knowledge.IsPlaceOpen(Id("field")), Knowledge.IsQuestOpen(Id("veteran")), Knowledge.IsRecipeKnown(Id(RecipeContent.Cap)),
            };
        }

        private void FillAll()
        {
            _stage.Meet(Rat, 2);
            _stage.FindDrop(Rat, "rusty_sword");
            _stage.FindItem("great_axe");
            _stage.TakenQuests.Add(new ActiveQuest { QuestId = Id("rat_hunt") });
            _stage.CompletedQuests.Add(new CompletedQuest { QuestId = Id("veteran") });
        }

        private uint ChangeVersionOf<T>() where T : unmanaged, IBufferElementData
        {
            var entities = _stage.Sim.EntityManager;
            using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<T>());
            var type = entities.GetBufferTypeHandle<T>(true);
            return entities.GetChunk(query.GetSingletonEntity()).GetChangeVersion(ref type);
        }
    }
}
