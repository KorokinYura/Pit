using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Crafting
{
    /// <summary>
    /// Singleton tag of the entity whose LearnedRecipe buffer lists the recipes the player has learned, for good.
    /// PlayerStateBootstrapSystem makes it empty. A save keeps the list.
    /// </summary>
    public struct LearnedRecipes : IComponentData
    {
    }

    /// <summary>A learned recipe; no order, none twice. Those known from the start aren't listed.</summary>
    public struct LearnedRecipe : IBufferElementData
    {
        public ContentId RecipeId;
    }

    /// <summary>Read access to the learned recipes: the one answer to whether the player knows a recipe, for the rules and the interface.</summary>
    public readonly struct KnownRecipeLookup
    {
        private readonly DynamicBuffer<LearnedRecipe> _learned;

        public KnownRecipeLookup(DynamicBuffer<LearnedRecipe> learned)
        {
            _learned = learned;
        }

        public bool IsKnown(ref RecipeBlob recipe)
        {
            if (recipe.IsKnownFromStart)
            {
                return true;
            }

            for (int i = 0; i < _learned.Length; i++)
            {
                if (_learned[i].RecipeId == recipe.Id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
