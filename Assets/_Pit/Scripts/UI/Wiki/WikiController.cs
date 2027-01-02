using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The wiki window, a free one: what the player has met and found. It only reads, and sends nothing. It opens on the enemies
    /// with nothing chosen; each tab keeps its chosen entry until the window closes, or until the entry does ("Show all" switched off).
    /// </summary>
    public sealed class WikiController : IWindow
    {
        private readonly WikiView _view;
        private readonly WikiKnowledge _knowledge;
        private readonly TabEntries _enemies;
        private readonly TabEntries _items;
        private WikiTab _tab = WikiTab.Enemies;
        private bool _isClosed;

        public WikiController(WikiView view, WikiFacts facts, WikiKnowledge knowledge, ContentAssetIndex assets, ItemCategories categories)
        {
            _view = view;
            _knowledge = knowledge;
            _enemies = new TabEntries(facts.Enemies, knowledge.IsMet, knowledge.IsListed, assets.EnemyName, categories);
            _items = new TabEntries(assets.ItemIds, knowledge.IsItemOpen, knowledge.IsItemListed, assets.ItemName, categories);
            view.Enemies.RowClicked = Choose;
            view.Enemies.Search.Changed = Find;
            view.Items.RowClicked = Choose;
            view.Items.Search.Changed = Find;
            view.FilterClicked = FilterBy;
            view.TabClicked = SwitchTo;
            view.Details.LinkClicked = Open;
            view.ShowAllClicked = ToggleShowAll;
            Frame();
        }

        public WindowId Id => WindowId.Wiki;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        private TabEntries Shown => EntriesOf(_tab);

        /// <summary>Where every link leads: the entry on its tab, the search and the filter cleared when they hide it, its row scrolled into view. A closed entry is left alone.</summary>
        public void Open(ContentId enemyOrItem, WikiTab tab)
        {
            var entries = EntriesOf(tab);
            var (search, filter) = (entries.Search, entries.Filter);
            if (_isClosed || !entries.TryReveal(enemyOrItem))
            {
                return;
            }

            if (entries.Search != search || entries.Filter != filter)
            {
                _view.ListOf(tab).Search.Show(entries.Search);
                _view.ListOf(tab).Rewind();
            }

            // What is listed now, before the place is taken from it.
            entries.Gather(_knowledge.OpenVersion);
            int place = entries.FindChosen();
            if (place >= 0)
            {
                _view.ListOf(tab).Reveal(place, entries.Entries.Count);
            }

            SwitchTo(tab);
        }

        public void Refresh(float now)
        {
            Frame();
        }

        public void Close()
        {
            _isClosed = true;
        }

        private TabEntries EntriesOf(WikiTab tab)
        {
            return tab == WikiTab.Items ? _items : _enemies;
        }

        private void SwitchTo(WikiTab tab)
        {
            _tab = tab;
            Frame();
        }

        private void Choose(ContentId entry)
        {
            Shown.Choose(entry);
            Frame();
        }

        private void Find(string search)
        {
            Shown.Find(search);
            _view.ListOf(_tab).Rewind();
            Frame();
        }

        /// <summary>Another category shows its list from the top; the chosen one clicked again keeps the scroll.</summary>
        private void FilterBy(ItemCategory category)
        {
            if (category == _items.Filter)
            {
                return;
            }

            _items.FilterBy(category);
            _view.Items.Rewind();
            Frame();
        }

        private void ToggleShowAll()
        {
            _knowledge.ShowsAll = !_knowledge.ShowsAll;
            Frame();
        }

        /// <summary>One frame: what is open read, then everything drawn that changed.</summary>
        private void Frame()
        {
            _knowledge.Read();
            _enemies.DropClosed();
            _items.DropClosed();
            Shown.Gather(_knowledge.OpenVersion);
            _view.DrawShowAll(_knowledge.CanShowAll, _knowledge.ShowsAll);
            _view.DrawTab(_tab);
            _view.DrawFilter(_items.Filter);
            _view.ListOf(_tab).Draw(Shown.Entries, Shown.Chosen, Shown.Version);
            _view.DrawPage(Shown.Chosen, _knowledge.OpenVersion, Shown.IsAnyOpen);
        }
    }
}
