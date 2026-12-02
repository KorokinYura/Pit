using System;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A resource or part a recipe takes from the stash, and how many.</summary>
    [Serializable]
    public sealed class RecipeIngredientEntry
    {
        public ItemAsset? Item;
        [Min(1)]
        public int Count = 1;
    }
}
