using System.Collections.Generic;

namespace Pit.UI.Forge
{
    /// <summary>The forge's read: the recipes in the catalog's order and the runs the stash allows of each now.</summary>
    public sealed class ForgeSnapshot
    {
        internal readonly List<RecipeFacts> RecipeList = new List<RecipeFacts>();
        internal readonly List<int> RunList = new List<int>();

        /// <summary>The catalog's recipes the content has, in the catalog's order (ContentAssetIndex.RecipeIds).</summary>
        public IReadOnlyList<RecipeFacts> Recipes => RecipeList;

        /// <summary>
        /// Per recipe, in the same order: the most runs the stash allows now, both its ingredients and the room for the
        /// result (CraftRule, as CraftItemSystem asks it). Fewer runs may not fit (ForgeReader.Fits).
        /// </summary>
        public IReadOnlyList<int> Runs => RunList;
    }
}
