using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Crafting
{
    /// <summary>Runs a recipe <see cref="Times"/> times with ingredients from the shared stash; the result goes there.</summary>
    public struct CraftItemRequest : IComponentData
    {
        public ContentId RecipeId;
        public int Times;
    }
}
