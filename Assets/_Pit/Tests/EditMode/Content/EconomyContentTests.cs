using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;

namespace Pit.Tests.Content
{
    /// <summary>The content checked against the economy config: the crystal item and recipes that would make crystals.</summary>
    public sealed class EconomyContentTests
    {
        [Test]
        public void Build_TestContentWithTestEconomy_Builds()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create(), new TestConfig().CreateEconomyRules());

            Assert.That(blob.Value.FindRecipe(new ContentId("long_sword")), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void Build_RecipeTakingAtLeastTheDismantleYield_Builds()
        {
            // long_sword: Price 4000 / CrystalValue 500 = 8 crystals when dismantled.
            var definitions = new TestContent().Create();
            CrystalsOf(Recipe(definitions, "long_sword"), 8);

            using var blob = new ContentBlobBuilder().Build(definitions, new TestConfig().CreateEconomyRules());

            Assert.That(blob.Value.FindRecipe(new ContentId("long_sword")), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void Build_RecipeDismantlingIntoMoreCrystalsThanItTakes_Throws()
        {
            var definitions = new TestContent().Create();
            CrystalsOf(Recipe(definitions, "long_sword"), 7);

            AssertBuildThrows<ArgumentOutOfRangeException>(definitions, "long_sword");
        }

        [Test]
        public void Build_RecipeMakingSeveralItems_CountsEveryItemsYield()
        {
            var definitions = new TestContent().Create();
            // Two long swords dismantle into 16 crystals; the recipe takes 10.
            Recipe(definitions, "long_sword").ResultCount = 2;

            AssertBuildThrows<ArgumentOutOfRangeException>(definitions, "long_sword");
        }

        [Test]
        public void Build_RecipeWithoutCrystalsForADismantlableItem_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Recipes.Add(new RecipeDefinition
            {
                Key = "cheap_sword",
                Result = "iron_sword",
                Ingredients = new List<RecipeIngredientDefinition> { new RecipeIngredientDefinition { Item = "coal", Count = 1 } },
            });

            AssertBuildThrows<ArgumentOutOfRangeException>(definitions, "cheap_sword");
        }

        [Test]
        public void Build_RecipeOfAnItemThatCantBeDismantled_NeedsNoCrystals()
        {
            // treated_leather takes only leather; a resource yields no crystals.
            var definitions = new TestContent().Create();
            Item(definitions, "treated_leather").Price = 100000;

            using var blob = new ContentBlobBuilder().Build(definitions, new TestConfig().CreateEconomyRules());

            Assert.That(blob.Value.FindRecipe(new ContentId("treated_leather")), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void Build_CrystalMissingFromContent_Throws()
        {
            var definitions = new TestContent().Create();
            var economy = new TestConfig().CreateEconomyRules();
            economy.CrystalItemId = new ContentId("no_such_crystal");

            Assert.That(() => new ContentBlobBuilder().Build(definitions, economy), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("crystal"));
        }

        [Test]
        public void Build_CrystalPriceOtherThanCrystalValue_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "crystal").Price = 400;

            AssertBuildThrows<ArgumentOutOfRangeException>(definitions, "CrystalValue");
        }

        [Test]
        public void Build_CrystalNotAResource_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "crystal").Kind = ItemKind.Part;

            AssertBuildThrows<ArgumentOutOfRangeException>(definitions, "resource");
        }

        [Test]
        public void Build_WithoutACrystalItem_ChecksNoCrystals()
        {
            // No crystal item configured: nothing can be dismantled, so there is nothing to check.
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create(), default(EconomyRules));

            Assert.That(blob.Value.FindRecipe(new ContentId("long_sword")), Is.GreaterThanOrEqualTo(0));
        }

        private void AssertBuildThrows<TException>(ContentDefinitions definitions, string text) where TException : Exception
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions, new TestConfig().CreateEconomyRules()), Throws.TypeOf<TException>().With.Message.Contains(text));
        }

        private RecipeDefinition Recipe(ContentDefinitions definitions, string key)
        {
            return definitions.Recipes.Find(recipe => recipe.Key == key);
        }

        private ItemDefinition Item(ContentDefinitions definitions, string key)
        {
            return definitions.Items.Find(item => item.Key == key);
        }

        private void CrystalsOf(RecipeDefinition recipe, int count)
        {
            recipe.Ingredients.Find(ingredient => ingredient.Item == "crystal").Count = count;
        }
    }
}
