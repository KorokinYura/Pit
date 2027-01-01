using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Forge
{
    /// <summary>What a recipe takes and makes, copied from the content blob when it is read (<see cref="ForgeReader"/>).</summary>
    public sealed class RecipeFacts
    {
        private readonly List<RecipeIngredient> _ingredients;

        public RecipeFacts(ContentId id, ContentId result, int resultCount, IEnumerable<RecipeIngredient> ingredients)
        {
            Id = id;
            Result = result;
            ResultCount = resultCount;
            _ingredients = new List<RecipeIngredient>(ingredients);
        }

        public ContentId Id { get; }

        /// <summary>The item it makes, which names it in the forge's list.</summary>
        public ContentId Result { get; }

        /// <summary>How many of the result one run makes.</summary>
        public int ResultCount { get; }

        /// <summary>In the recipe's order, at most RecipeBlob.MaxIngredients (the content build refuses more).</summary>
        public IReadOnlyList<RecipeIngredient> Ingredients => _ingredients;
    }
}
