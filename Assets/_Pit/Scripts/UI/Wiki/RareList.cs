using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.UI.Wiki
{
    /// <summary>A roll of an enemy's loot table: a kill drops one of the items, each as likely as the others, at this chance (0…1) for the whole list.</summary>
    public readonly struct RareList
    {
        public readonly double Chance;
        public readonly IReadOnlyList<ContentId> Items;

        public RareList(double chance, IReadOnlyList<ContentId> items)
        {
            Chance = chance;
            Items = items;
        }
    }
}
