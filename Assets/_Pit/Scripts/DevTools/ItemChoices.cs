using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;

namespace Pit.DevTools
{
    /// <summary>
    /// Builds the item picker's list from the content's items (<see cref="ContentKeys.Items"/>) and their display names
    /// (<see cref="ContentAssetIndex"/>), in alphabetical order (ordinal, ignoring case), once per content: the same list
    /// until the content is read again.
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

            var order = new List<int>(items.Count);
            var labels = new List<string>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                order.Add(i);
                labels.Add(counts[names[i]] > 1 ? $"{names[i]} ({_keys.OfItem(items[i])})" : names[i]);
            }

            // By label, so two of one name stand by their keys; the content's order only between equal labels.
            order.Sort((a, b) =>
            {
                int byLabel = string.Compare(labels[a], labels[b], StringComparison.OrdinalIgnoreCase);
                return byLabel != 0 ? byLabel : a.CompareTo(b);
            });
            var ids = new List<ContentId>(items.Count);
            var sorted = new List<string>(items.Count);
            foreach (int i in order)
            {
                ids.Add(items[i]);
                sorted.Add(labels[i]);
            }

            return new ItemList(ids, sorted);
        }
    }
}
