using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Sim.Crafting
{
    /// <summary>Runs a recipe <see cref="Times"/> times with ingredients from the shared stash; the result goes there.</summary>
    public struct CraftItemRequest : IComponentData
    {
        public ContentId RecipeId;
        public int Times;
    }

    /// <summary>
    /// The player learns the recipe that the item in a slot of the stash or of a character's bag teaches; one of it is used
    /// up. It names the item the player saw there, as every request that points at a slot (ItemRequests).
    /// </summary>
    public struct LearnRecipeRequest : IComponentData
    {
        public ItemContainerRef Container;
        public int Slot;
        public ContentId ItemId;
    }
}
