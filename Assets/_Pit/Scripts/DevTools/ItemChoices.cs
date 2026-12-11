using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;

namespace Pit.DevTools
{
    /// <summary>
    /// Builds the item picker's list from the content's items (<see cref="ContentKeys.Items"/>) and their display names
    /// (<see cref="ContentAssetIndex"/>), once per content: the same list until the content is read again.
    /// </summary>
    public sealed class ItemChoices
    {
        private readonly ContentKeys _keys;
        private readonly ContentAssetIndex _names;
        private IReadOnlyList<ContentId>? _builtFrom;
        private ItemList _list = new ItemList(new List<ContentId>(), new List<string>());

        public ItemChoices(ContentKeys keys, ContentAssetIndex names)
        {
            _keys = keys;
            _names = names;
        }

        public ItemList Read()
        {
            var items = _keys.Items;
            if (!ReferenceEquals(items, _builtFrom))
            {
                _builtFrom = items;
                _list = Build(items);
            }

            return _list;
        }

        private ItemList Build(IReadOnlyList<ContentId> items)
        {
            var names = new List<string>(items.Count);
            var counts = new Dictionary<string, int>();
            foreach (var item in items)
            {
                string name = _names.ItemName(item);
                names.Add(name);
                counts[name] = counts.TryGetValue(name, out int count) ? count + 1 : 1;
            }

            var labels = new List<string>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                labels.Add(counts[names[i]] > 1 ? $"{names[i]} ({_keys.OfItem(items[i])})" : names[i]);
            }

            return new ItemList(new List<ContentId>(items), labels);
        }
    }
}
