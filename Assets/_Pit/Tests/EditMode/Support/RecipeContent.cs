using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test content with recipes that are not known from the start: two that an item each teaches, and one from before
    /// recipes were learned, which no item teaches. Each takes one leather.
    /// </summary>
    public sealed class RecipeContent
    {
        /// <summary>Makes a leather cap; <see cref="CapPage"/> teaches it.</summary>
        public const string Cap = "padded_cap";
        public const string CapPage = "recipe_padded_cap";
        /// <summary>Makes a wooden shield; <see cref="ShieldPage"/> teaches it.</summary>
        public const string Shield = "patched_shield";
        public const string ShieldPage = "recipe_patched_shield";
        /// <summary>Makes a rusty sword; only a save from before recipes were learned knows it.</summary>
        public const string Old = "old_sword";

        public ContentDefinitions Create()
        {
            var content = new TestContent().Create();
            AddRecipe(content, Cap, "leather_cap");
            AddRecipe(content, Shield, "wooden_shield");
            AddRecipe(content, Old, "rusty_sword").IsKnownToOldSaves = true;
            AddPage(content, CapPage, Cap);
            AddPage(content, ShieldPage, Shield);
            return content;
        }

        private RecipeDefinition AddRecipe(ContentDefinitions content, string key, string result)
        {
            var recipe = new RecipeDefinition { Key = key, Result = result, ResultCount = 1 };
            recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = "leather", Count = 1 });
            content.Recipes.Add(recipe);
            return recipe;
        }

        private void AddPage(ContentDefinitions content, string key, string recipe)
        {
            content.Items.Add(new ItemDefinition { Key = key, Kind = ItemKind.Recipe, MaxStack = 99, Price = 5000, TaughtRecipe = recipe });
        }
    }
}
