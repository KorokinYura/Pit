using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Tests.Support;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>What the interface knows of the learned recipes, over a world whose two recipe items teach one recipe each.</summary>
    public sealed class KnownRecipesTests
    {
        private readonly ContentId _capPage = new ContentId(RecipeContent.CapPage);
        private readonly ContentId _shieldPage = new ContentId(RecipeContent.ShieldPage);
        private SimTestWorld _sim = null!;
        private KnownRecipes _recipes = null!;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(new RecipeContent().Create(), decisions: false);
            _sim.Tick();
            _recipes = new KnownRecipes(_sim.World);
            _recipes.Read();
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
        }

        [Test]
        public void Learned_ItsItemKnown_TheOtherNot_VersionGrowsOnce()
        {
            Assert.That((_recipes.IsKnown(_capPage), _recipes.IsKnown(_shieldPage)), Is.EqualTo((false, false)), "precondition");
            uint version = _recipes.Version;

            LearnCap();
            Assert.That(_recipes.IsKnown(_capPage), Is.False, "not read yet");
            _recipes.Read();

            Assert.That((_recipes.IsKnown(_capPage), _recipes.IsKnown(_shieldPage)), Is.EqualTo((true, false)));
            Assert.That(_recipes.Version, Is.EqualTo(version + 1));
            _sim.Tick();
            _recipes.Read();
            Assert.That(_recipes.Version, Is.EqualTo(version + 1), "nothing new");
        }

        [Test]
        public void IsKnown_NoItemOrOneThatTeachesNothing_False()
        {
            LearnCap();
            _recipes.Read();

            Assert.That(_recipes.IsKnown(default), Is.False);
            Assert.That(_recipes.IsKnown(new ContentId("leather")), Is.False);
            Assert.That(_recipes.IsKnown(new ContentId("no_such_item")), Is.False);
        }

        /// <summary>The forge asks by the recipe: one known from the start has no item.</summary>
        [Test]
        public void IsKnown_ByRecipe_FromTheStartOrLearned()
        {
            Assert.That((IsKnown("treated_leather"), IsKnown(RecipeContent.Cap), IsKnown(RecipeContent.Old)), Is.EqualTo((true, false, false)));

            LearnCap();
            _recipes.Read();

            Assert.That((IsKnown("treated_leather"), IsKnown(RecipeContent.Cap), IsKnown(RecipeContent.Old)), Is.EqualTo((true, true, false)));
        }

        /// <summary>A loaded save puts its own learned recipes in place of the game's, as many of them or fewer.</summary>
        [Test]
        public void SaveLoaded_ItsRecipes_VersionGrows()
        {
            LearnCap();
            _recipes.Read();
            uint version = _recipes.Version;

            Load(RecipeContent.Shield);
            _recipes.Read();
            Assert.That((_recipes.IsKnown(_capPage), _recipes.IsKnown(_shieldPage)), Is.EqualTo((false, true)), "as many");
            Assert.That(_recipes.Version, Is.EqualTo(version + 1));

            Load();
            _recipes.Read();
            Assert.That((_recipes.IsKnown(_capPage), _recipes.IsKnown(_shieldPage)), Is.EqualTo((false, false)), "a save with none");
            Assert.That(_recipes.Version, Is.EqualTo(version + 2));
        }

        [Test]
        public void Read_NothingNew_NoAllocation()
        {
            LearnCap();
            _recipes.Read();
            _recipes.Read();

            Assert.That(() => _recipes.Read(), Is.Not.AllocatingGCMemory());
            Assert.That(_recipes.IsKnown(_capPage), Is.True, "precondition: something is learned");
        }

        /// <summary>What reads the learned recipes by their change version is not told of a read.</summary>
        [Test]
        public void Read_BumpsNoChangeVersion()
        {
            LearnCap();
            _sim.Tick();
            uint before = LearnedVersion();

            _recipes.Read();

            Assert.That(_recipes.IsKnown(_capPage), Is.True, "precondition: read");
            Assert.That(LearnedVersion(), Is.EqualTo(before));
        }

        [Test]
        public void WorldWithoutContent_KnowsNothing()
        {
            using var world = new World("Empty");
            var recipes = new KnownRecipes(world);

            recipes.Read();

            Assert.That(recipes.IsKnown(_capPage), Is.False);
            Assert.That(recipes.Version, Is.Zero);
        }

        private bool IsKnown(string recipe)
        {
            ref var content = ref _sim.GetSingleton<ContentDatabase>().Blob.Value;
            return _recipes.IsKnown(ref content.Recipes[content.FindRecipe(new ContentId(recipe))]);
        }

        private void LearnCap()
        {
            var stash = _sim.InventoryOf(_sim.Stash);
            _sim.Put(stash, 0, RecipeContent.CapPage, 1);
            _sim.LearnRecipe(stash, 0);
            Assert.That(_sim.IsRecipeKnown(RecipeContent.Cap), Is.True, "precondition");
        }

        private uint LearnedVersion()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LearnedRecipe>());
            var type = _sim.EntityManager.GetBufferTypeHandle<LearnedRecipe>(true);
            return _sim.EntityManager.GetChunk(query.GetSingletonEntity()).GetChangeVersion(ref type);
        }

        private void Load(params string[] learned)
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<LearnedRecipe>());
            var buffer = query.GetSingletonBuffer<LearnedRecipe>();
            buffer.Clear();
            foreach (string recipe in learned)
            {
                buffer.Add(new LearnedRecipe { RecipeId = new ContentId(recipe) });
            }
        }
    }
}
