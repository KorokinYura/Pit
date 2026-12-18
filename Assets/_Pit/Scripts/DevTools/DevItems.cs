using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.DevTools
{
    /// <summary>
    /// The content's items as the Debug window lists them (decision 78): by their display names, case ignored, sorted once
    /// per content, items of one name in the content's order; filtered by the shop's one rule of a category and a search.
    /// </summary>
    public sealed class DevItems
    {
        private readonly ItemCategories _categories;
        private readonly ContentId[] _sorted;

        public DevItems(ContentAssetIndex assets, ItemCategories categories)
        {
            _categories = categories;
            // OrderBy, unlike List.Sort, keeps items of one name in the content's order.
            _sorted = assets.ItemIds.OrderBy(assets.ItemName, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>The items of a category (All for every one) whose names contain a search.</summary>
        /// <param name="found">Filled anew.</param>
        public void Find(ItemCategory category, string search, List<ContentId> found)
        {
            found.Clear();
            for (int i = 0; i < _sorted.Length; i++)
            {
                if (_categories.Shows(category, _sorted[i]) && _categories.IsFound(_sorted[i], search))
                {
                    found.Add(_sorted[i]);
                }
            }
        }
    }
}
