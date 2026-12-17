using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Unity.Collections;
using Unity.Profiling;

namespace Pit.UI.Common
{
    /// <summary>
    /// The order the stash window, the shop's Sell tab and the forge's Dismantle tab show the stash's items in, and which of
    /// them a search finds: only the window's, the stash's slots don't move. One, shared by the three global windows (one is
    /// open at a time), each opening resetting it: <c>WindowStack.Open</c> makes the new window (its factory resets the
    /// order) before it closes the old one, so a window's Close must leave the order alone. Searched and sorted again only
    /// when the stash's snapshot, the sort, the search, the listed units (the Sell and Dismantle lists), the category (the
    /// Sell tab's filter) or the item filter (the Dismantle tab's <see cref="IStashFilter"/>, by its identity and version)
    /// changed; an item outside the category or the item filter is left out first (no category is looked up while it is
    /// All), then an item whose listed units reach its count, then one the search doesn't find.
    /// Each shown item gets one number holding its kind, rank, rarity and name's place among the content's names in the
    /// sort's order and then its place in the snapshot (the stash slot's order), so each compare is one compare of
    /// numbers, sorted by Collections' sort (Array.Sort allocates); the keys' list only grows.
    /// </summary>
    public sealed class StashOrder : IDisposable
    {
        private const int KindBits = 8;
        private const int RankBits = 8;
        private const int RarityBits = 8;
        private const int NameBits = 16;
        private const int IndexBits = 24;
        private const ulong IndexMask = (1UL << IndexBits) - 1;

        private readonly ContentAssetIndex _assets;
        private readonly ItemCategories _categories;
        private readonly ProfilerMarker _sortMarker = new ProfilerMarker("Pit.StashOrder.Sort");
        // Each item's place among the content's names, case ignored; made once, at the first order made (every sort's key holds the name).
        private readonly Dictionary<ContentId, int> _nameRanks = new Dictionary<ContentId, int>();
        private NativeList<ulong> _keys = new NativeList<ulong>(Allocator.Persistent);
        // What the order was made from.
        private uint _snapshotVersion;
        private bool _isOrdered;
        private StashSort _sortedBy;
        private string _searched = "";
        private IListedUnits? _listed;
        private uint _listedVersion;
        private ItemCategory _category;
        private IStashFilter? _filter;
        private uint _filterVersion;

        public StashOrder(ContentAssetIndex assets, ItemCategories categories)
        {
            _assets = assets;
            _categories = categories;
        }

        public StashSort Sort { get; private set; }

        /// <summary>The text a display name must contain, case ignored; empty finds everything.</summary>
        public string Search { get; private set; } = "";

        /// <summary>How many items it shows.</summary>
        public int Count { get; private set; }

        /// <summary>How many items the stash has.</summary>
        public int Total { get; private set; }

        /// <summary>How many of the category's items are left out because the list holds all of them (before the search).</summary>
        public int Listed { get; private set; }

        public bool IsSearching => Search.Length > 0;

        /// <summary>Changes with the order: a view draws again when it differs from the one it drew.</summary>
        public uint Version { get; private set; } = 1;

        /// <summary>The index in the snapshot's items of the item shown at a place.</summary>
        public int IndexAt(int place)
        {
            return (int)(_keys[place] & IndexMask);
        }

        public void SortBy(StashSort sort)
        {
            Sort = sort;
        }

        public void Find(string text)
        {
            Search = text;
        }

        /// <summary>The order a window opens with: by kind, no search.</summary>
        public void Reset()
        {
            Sort = StashSort.Kind;
            Search = "";
            _isOrdered = false;
        }

        public void Dispose()
        {
            _keys.Dispose();
        }

        /// <summary>Searches and sorts the snapshot again if it, the sort or the search changed since the last time; every item shown.</summary>
        public void Update(ObservableData<StashSnapshot> data)
        {
            Update(data, null);
        }

        /// <summary>As <see cref="Update(ObservableData{StashSnapshot})"/>, leaving out the items wholly listed; again when the listed units changed too.</summary>
        public void Update(ObservableData<StashSnapshot> data, IListedUnits? listed)
        {
            Update(data, listed, ItemCategory.All);
        }

        /// <summary>As <see cref="Update(ObservableData{StashSnapshot}, IListedUnits)"/>, showing only a category's items; again when the category changed too.</summary>
        public void Update(ObservableData<StashSnapshot> data, IListedUnits? listed, ItemCategory category)
        {
            Update(data, listed, category, null);
        }

        /// <summary>
        /// As <see cref="Update(ObservableData{StashSnapshot}, IListedUnits, ItemCategory)"/>, showing only what an item
        /// filter allows (the Dismantle tab's); again when the filter or its version changed too. Null shows everything.
        /// </summary>
        public void Update(ObservableData<StashSnapshot> data, IListedUnits? listed, ItemCategory category, IStashFilter? filter)
        {
            uint listedVersion = listed?.Version ?? 0;
            uint filterVersion = filter?.Version ?? 0;
            if (_isOrdered && data.Version == _snapshotVersion && Sort == _sortedBy && string.Equals(Search, _searched, StringComparison.Ordinal) && listed == _listed && listedVersion == _listedVersion && category == _category && filter == _filter && filterVersion == _filterVersion)
            {
                return;
            }

            _isOrdered = true;
            _snapshotVersion = data.Version;
            _sortedBy = Sort;
            _searched = Search;
            _listed = listed;
            _listedVersion = listedVersion;
            _category = category;
            _filter = filter;
            _filterVersion = filterVersion;
            using (_sortMarker.Auto())
            {
                Order(data.Value, listed, category, filter);
            }

            Version++;
        }

        private void Order(StashSnapshot snapshot, IListedUnits? listed, ItemCategory category, IStashFilter? filter)
        {
            var items = snapshot.Items;
            Total = items.Count;
            if (_keys.Length < items.Count)
            {
                _keys.Resize(items.Count, NativeArrayOptions.UninitializedMemory);
            }

            if (_nameRanks.Count == 0)
            {
                RankNames();
            }

            int count = 0;
            int left = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (!_categories.Shows(category, items[i].Id) || filter != null && !filter.Shows(items[i]))
                {
                    continue;
                }

                if (listed != null && listed.ListedOf(snapshot.Slots[i]) >= items[i].Count)
                {
                    left++;
                    continue;
                }

                var id = items[i].Id;
                if (_categories.IsFound(id, Search))
                {
                    _keys[count++] = KeyOf(id, i);
                }
            }

            Count = count;
            Listed = left;
            _keys.AsArray().GetSubArray(0, count).Sort();
        }

        /// <summary>The fields in the sort's order, the chosen one first and then the others as the enum orders them, then the index.</summary>
        private ulong KeyOf(ContentId id, int index)
        {
            ulong kind = 0;
            ulong rank = 0;
            ulong rarity = 0;
            if (_assets.TryGetItem(id, out var item))
            {
                // Each field kept to its bits (StashOrderTests.SortKeyFields_FitTheirBits checks the enums fit them).
                kind = (ulong)(((int)item.Kind / 10 & 0xF) << 4 | (int)item.Equipment / 10 & 0xF);
                rank = (ulong)Math.Clamp(item.Rank, 0, (1 << RankBits) - 1);
                rarity = (ulong)((int)item.Rarity / 10) & ((1UL << RarityBits) - 1);
            }

            ulong name = _nameRanks.TryGetValue(id, out int found) ? (ulong)found & ((1UL << NameBits) - 1) : 0;
            ulong key = Field(Sort, kind, rank, rarity, name);
            for (var field = StashSort.Kind; field <= StashSort.Name; field++)
            {
                if (field != Sort)
                {
                    key = key << BitsOf(field) | Field(field, kind, rank, rarity, name);
                }
            }

            return key << IndexBits | (ulong)index & IndexMask;
        }

        private ulong Field(StashSort field, ulong kind, ulong rank, ulong rarity, ulong name)
        {
            return field switch
            {
                StashSort.Kind => kind,
                StashSort.Rank => rank,
                StashSort.Rarity => rarity,
                _ => name,
            };
        }

        private int BitsOf(StashSort field)
        {
            return field switch
            {
                StashSort.Kind => KindBits,
                StashSort.Rank => RankBits,
                StashSort.Rarity => RarityBits,
                _ => NameBits,
            };
        }

        /// <summary>Each item's place among the display names, case ignored; equal names share one.</summary>
        private void RankNames()
        {
            var ids = new List<ContentId>(_assets.ItemIds);
            ids.Sort((a, b) => string.Compare(_assets.ItemName(a), _assets.ItemName(b), StringComparison.OrdinalIgnoreCase));
            int rank = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0 && string.Compare(_assets.ItemName(ids[i - 1]), _assets.ItemName(ids[i]), StringComparison.OrdinalIgnoreCase) != 0)
                {
                    rank++;
                }

                _nameRanks[ids[i]] = Math.Min(rank, (1 << NameBits) - 1);
            }
        }
    }
}
