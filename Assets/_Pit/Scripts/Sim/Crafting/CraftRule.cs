using Pit.Sim.Content;
using Pit.Sim.Items;

namespace Pit.Sim.Crafting
{
    /// <summary>
    /// What a craft asks of the stash: the first ingredient it is short of for a number of runs (in the recipe's order),
    /// whether their result fits once the ingredients are gone, and the most runs that both allow. CraftItemSystem (over the
    /// stash's InventoryEditor) and the forge window's read (over StashCounts) ask this one rule, so the window offers what
    /// the simulation makes. More runs may fit where fewer don't: only they empty an ingredient's stack. The counts are read
    /// when asked.
    /// </summary>
    public readonly struct CraftRule<TCounts> where TCounts : IItemCounts
    {
        private readonly TCounts _counts;

        public CraftRule(TCounts counts)
        {
            _counts = counts;
        }

        /// <summary>
        /// The most runs, at most <paramref name="most"/>, that the ingredients allow (the least over them of what the items
        /// hold over one run's count) and whose result fits; 0 for none and for a recipe without ingredients.
        /// </summary>
        public int RunsOf(ref RecipeBlob recipe, int most = int.MaxValue)
        {
            if (recipe.Ingredients.Length == 0)
            {
                return 0;
            }

            int runs = most;
            for (int n = 0; n < recipe.Ingredients.Length; n++)
            {
                int runsOf = _counts.CountOf(recipe.Ingredients[n].ItemId) / recipe.Ingredients[n].Count;
                runs = runsOf < runs ? runsOf : runs;
            }

            // Fewer runs empty no more slots, so they never have more room: when these runs don't fit, no number of them above
            // what their room holds does, and the next to ask is that one. Each step loses room: usually there are a few, at
            // worst about one per stack the runs empty (a few more when the result is also an ingredient), and each reads the
            // stacks of the recipe's items again. The cost multiplies with the number of recipes: with dozens of gear
            // recipes, walk the emptied stacks once instead.
            while (runs > 0)
            {
                int fitting = CalculateRoom(ref recipe, runs) / recipe.ResultCount;
                if (fitting >= runs)
                {
                    return runs;
                }

                runs = fitting;
            }

            return 0;
        }

        /// <summary>Whether the result of these runs fits once their ingredients are gone; ask only for runs the items have the ingredients for.</summary>
        public bool Fits(ref RecipeBlob recipe, int times)
        {
            return (long)recipe.ResultCount * times <= CalculateRoom(ref recipe, times);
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

        /// <summary>How many of the result fit once the runs' ingredients are gone.</summary>
        private int CalculateRoom(ref RecipeBlob recipe, int times)
        {
            int freedSlots = 0;
            int takenCount = 0;
            for (int n = 0; n < recipe.Ingredients.Length; n++)
            {
                var item = recipe.Ingredients[n].ItemId;
                int count = recipe.Ingredients[n].Count * times;
                freedSlots += _counts.CountEmptied(item, count);
                takenCount = item == recipe.ResultItemId ? count : takenCount;
            }

            return _counts.CalculateCapacity(recipe.ResultItemId, freedSlots, takenCount);
        }
    }
}
