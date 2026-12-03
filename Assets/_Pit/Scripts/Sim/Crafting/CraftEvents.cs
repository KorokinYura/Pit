using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Crafting
{
    /// <summary>A recipe that ran (+ SimEvent): Count of ItemId reached the stash, Times runs of the recipe.</summary>
    public struct ItemCraftedEvent : IComponentData
    {
        public ContentId RecipeId;
        public ContentId ItemId;
        public int Count;
        public int Times;
    }
}
