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
        /// Per recipe, in the same order: how many runs the stash's plain stacks allow now (the least over its ingredients
        /// of what the stash has over what one run takes), as CraftItemSystem counts them.
        /// </summary>
        public IReadOnlyList<int> Runs => RunList;
    }
}
