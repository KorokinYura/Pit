using System.Collections.Generic;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A crafting or refining recipe; its key is the asset name. Ingredients come from the stash, the result goes there.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Recipe")]
    public sealed class RecipeAsset : ScriptableObject
    {
        public List<RecipeIngredientEntry> Ingredients = new List<RecipeIngredientEntry>();
        public ItemAsset? Result;
        [Min(1)]
        public int ResultCount = 1;
    }
}
