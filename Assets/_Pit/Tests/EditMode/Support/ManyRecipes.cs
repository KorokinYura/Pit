using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test content and a copy of the shipped catalog with more recipes after those both have, for a long forge list:
    /// recipe_00, recipe_01, … making treated leather (Materials) and heal potions (Consumables) by turns from leather.
    /// </summary>
    public sealed class ManyRecipes
    {
        /// <param name="created">Gets every object made here, for the caller to destroy.</param>
        public (ContentCatalog Catalog, ContentDefinitions Content) Create(int count, List<Object> created)
        {
            var content = new TestContent().Create();
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets = new List<ScriptableObject>(new ShippedContent().LoadCatalog().Assets);
            catalog.Assets.RemoveAll(asset => asset is RecipeAsset recipe && !content.Recipes.Exists(known => known.Key == recipe.name));
            created.Add(catalog);
            for (int i = 0; i < count; i++)
            {
                string key = KeyOf(i);
                var recipe = new RecipeDefinition { Key = key, Result = i % 2 == 0 ? "treated_leather" : "heal_potion", ResultCount = 1, IsKnownFromStart = true };
                recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = "leather", Count = 1 + i });
                content.Recipes.Add(recipe);
                var asset = ScriptableObject.CreateInstance<RecipeAsset>();
                asset.name = key;
                catalog.Assets.Add(asset);
                created.Add(asset);
            }

            return (catalog, content);
        }

        public string KeyOf(int index)
        {
            return $"recipe_{index:00}";
        }
    }
}
