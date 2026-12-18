using Pit.Sim.Content;
using Pit.Sim.Items;

namespace Pit.Sim.Crafting
{
    /// <summary>
    /// How many runs of a recipe some items allow, and the first ingredient they are short of for a number of runs (in the
    /// recipe's order). CraftItemSystem (over the stash's InventoryEditor) and the forge window's read (over StashCounts)
    /// ask this one rule, so both count the ingredients alike. Room for the result is not in it: CraftItemSystem also
    /// refuses a craft whose result doesn't fit the stash. The counts are read when asked.
    /// </summary>
    public readonly struct CraftRule<TCounts> where TCounts : IItemCounts
    {
        private readonly TCounts _counts;

        public CraftRule(TCounts counts)
        {
            _counts = counts;
        }

        /// <summary>The least over the ingredients of what the items hold over one run's count; 0 for a recipe with none.</summary>
        public int RunsOf(ref RecipeBlob recipe)
        {
            if (recipe.Ingredients.Length == 0)
            {
                return 0;
            }

            int runs = int.MaxValue;
            for (int n = 0; n < recipe.Ingredients.Length; n++)
            {
                int runsOf = _counts.CountOf(recipe.Ingredients[n].ItemId) / recipe.Ingredients[n].Count;
                runs = runsOf < runs ? runsOf : runs;
            }

            return runs;
        }

        /// <summary>The first ingredient the items hold too few of for the runs; none when they hold all.</summary>
        public ContentId FirstShort(ref RecipeBlob recipe, int times)
        {
            for (int n = 0; n < recipe.Ingredients.Length; n++)
            {
                if ((long)recipe.Ingredients[n].Count * times > _counts.CountOf(recipe.Ingredients[n].ItemId))
                {
                    return recipe.Ingredients[n].ItemId;
                }
            }

            return default;
        }
    }
}
