using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.DevTools
{
    /// <summary>The debug panel's item picker: the items in content order and their labels, index for index.</summary>
    public sealed class ItemList
    {
        public ItemList(IReadOnlyList<ContentId> ids, IReadOnlyList<string> labels)
        {
            Ids = ids;
            Labels = labels;
        }

        public IReadOnlyList<ContentId> Ids { get; }

        /// <summary>The display name; with the key in brackets when another item has the same display name.</summary>
        public IReadOnlyList<string> Labels { get; }
    }
}
