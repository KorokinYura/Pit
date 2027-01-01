using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.UI.Common;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// What one tab of the wiki window lists and has chosen, from an opening of the window to its close: the open entries its
    /// search and its filter find, then, without a search, the closed ones of the filter's category.
    /// </summary>
    public sealed class TabEntries
    {
        private readonly IReadOnlyList<ContentId> _all;
        private readonly Func<ContentId, bool> _isOpen;
        private readonly Func<ContentId, bool> _isListed;
        private readonly Func<ContentId, string> _nameOf;
        private readonly ItemCategories _categories;
        private readonly List<WikiEntry> _entries = new List<WikiEntry>();
        private uint _openVersion;
        private bool _isStale = true;

        /// <param name="all">In the content's order; read anew at each gathering.</param>
        public TabEntries(IReadOnlyList<ContentId> all, Func<ContentId, bool> isOpen, Func<ContentId, bool> isListed, Func<ContentId, string> nameOf, ItemCategories categories)
        {
            _all = all;
            _isOpen = isOpen;
            _isListed = isListed;
            _nameOf = nameOf;
            _categories = categories;
        }

        public IReadOnlyList<WikiEntry> Entries => _entries;

        /// <summary>Another one when the entries were gathered again.</summary>
        public uint Version { get; private set; }

        /// <summary>Whether the tab has an open entry, found or not.</summary>
        public bool IsAnyOpen { get; private set; }

        /// <summary>None for nothing chosen.</summary>
        public ContentId Chosen { get; private set; }

        public string Search { get; private set; } = "";

        /// <summary>All on a tab without a filter.</summary>
        public ItemCategory Filter { get; private set; } = ItemCategory.All;

        public void Choose(ContentId entry)
        {
            Chosen = entry;
        }

        public void Find(string search)
        {
            Search = search;
            _isStale = true;
        }

        public void FilterBy(ItemCategory category)
        {
            Filter = category;
            _isStale = true;
        }

        /// <summary>Chooses an open entry and clears the search and the filter, each when it hides the entry; false for a closed one, which changes nothing.</summary>
        public bool TryReveal(ContentId entry)
        {
            if (!_isOpen(entry))
            {
                return false;
            }

            if (!_categories.IsNameFound(_nameOf(entry), Search))
            {
                Find("");
            }

            if (!_categories.Shows(Filter, entry))
            {
                FilterBy(ItemCategory.All);
            }

            Chosen = entry;
            return true;
        }

        /// <summary>Nothing is chosen any more once the chosen entry has closed.</summary>
        public void DropClosed()
        {
            if (!Chosen.IsNone && !_isOpen(Chosen))
            {
                Chosen = default;
            }
        }

        /// <summary>Gathers the entries again when the search, the filter or what is open changed.</summary>
        /// <param name="openVersion"><see cref="WikiKnowledge.OpenVersion"/>.</param>
        public void Gather(uint openVersion)
        {
            if (!_isStale && openVersion == _openVersion)
            {
                return;
            }

            _isStale = false;
            _openVersion = openVersion;
            Version++;
            _entries.Clear();
            IsAnyOpen = false;
            for (int i = 0; i < _all.Count; i++)
            {
                if (!_isOpen(_all[i]))
                {
                    continue;
                }

                IsAnyOpen = true;
                string name = _nameOf(_all[i]);
                if (_categories.Shows(Filter, _all[i]) && _categories.IsNameFound(name, Search))
                {
                    _entries.Add(new WikiEntry(_all[i], name, true));
                }
            }

            for (int i = 0; i < _all.Count && Search.Length == 0; i++)
            {
                if (!_isOpen(_all[i]) && _isListed(_all[i]) && _categories.Shows(Filter, _all[i]))
                {
                    _entries.Add(new WikiEntry(_all[i], WikiEntry.ClosedName, false));
                }
            }
        }

        /// <summary>The chosen entry's place among the entries; -1 when it isn't there.</summary>
        public int FindChosen()
        {
            return _entries.FindIndex(entry => entry.Id == Chosen);
        }
    }
}
