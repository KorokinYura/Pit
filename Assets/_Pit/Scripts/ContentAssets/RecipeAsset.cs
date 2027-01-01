using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A crafting or refining recipe; its key is the asset name. Ingredients come from the stash, the result goes there.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Recipe")]
    public sealed class RecipeAsset : ScriptableObject
    {
        public List<RecipeIngredientEntry> Ingredients = new List<RecipeIngredientEntry>();
        public ItemAsset? Result;
        [Min(1)]
        public int ResultCount = 1;
        [Tooltip("Every player knows it, a new game too, and no item teaches it. Off: it is learned from the item that names it as its Taught Recipe.")]
        public bool IsKnownFromStart;
        [Tooltip("On only for a recipe that was in the game before recipes were learned: a save from then knows it.")]
        public bool IsKnownToOldSaves;
    }
}
