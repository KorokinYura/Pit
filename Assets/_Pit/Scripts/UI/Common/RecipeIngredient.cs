using Pit.Sim.Content;

namespace Pit.UI.Common
{
    /// <summary>An ingredient of a recipe: the item and how many one run takes.</summary>
    public readonly struct RecipeIngredient
    {
        public readonly ContentId Item;
        public readonly int Count;

        public RecipeIngredient(ContentId item, int count)
        {
            Item = item;
            Count = count;
        }
    }
}
