using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The wiki window, a free one: what the player has met and found. It only reads, and sends nothing. It opens with nothing
    /// chosen and keeps the chosen entry until it closes, or until the entry does ("Show all" switched off).
    /// </summary>
    public sealed class WikiController : IWindow
    {
        private readonly WikiView _view;
        private readonly WikiKnowledge _knowledge;
        private readonly WikiFacts _facts;
        private readonly ContentAssetIndex _assets;
        // The open enemies the search finds, then, without a search, the closed ones.
        private readonly List<WikiEntry> _entries = new List<WikiEntry>();
        private uint _gathered;
        // The entries' number among the gathered ones; 0 for the next frame to gather them.
        private uint _entriesVersion;
        private uint _openVersion;
        private bool _isAnyOpen;
        private string _search = "";
        private ContentId _chosen;
        private bool _isClosed;

        public WikiController(WikiView view, WikiFacts facts, WikiKnowledge knowledge, ContentAssetIndex assets)
        {
            _view = view;
            _facts = facts;
            _knowledge = knowledge;
            _assets = assets;
            view.Enemies.RowClicked = Choose;
            view.Enemies.Search.Changed = Find;
            view.Details.LinkClicked = Open;
            view.ShowAllClicked = ToggleShowAll;
            Frame();
        }

        public WindowId Id => WindowId.Wiki;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        /// <summary>Where every link leads: the entry on its tab, its search cleared when it hides the entry. A closed entry is left alone.</summary>
        public void Open(ContentId enemyOrItem, WikiTab tab)
        {
            if (_isClosed || tab != WikiTab.Enemies || !_knowledge.IsMet(enemyOrItem))
            {
                return;
            }

            if (!IsFound(_assets.EnemyName(enemyOrItem)))
            {
                _view.Enemies.Search.Show("");
                Find("");
            }

            Choose(enemyOrItem);
        }

        public void Refresh(float now)
        {
            Frame();
        }

        public void Close()
        {
            _isClosed = true;
        }

        private void Choose(ContentId enemy)
        {
            _chosen = enemy;
            Frame();
        }

        private void Find(string search)
        {
            _search = search;
            _entriesVersion = 0;
            _view.Enemies.Rewind();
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
            if (!_knowledge.IsMet(_chosen))
            {
                _chosen = default;
            }

            if (_entriesVersion == 0 || _openVersion != _knowledge.OpenVersion)
            {
                GatherEntries();
            }

            _view.DrawShowAll(_knowledge.CanShowAll, _knowledge.ShowsAll);
            _view.Enemies.Draw(_entries, _chosen, _entriesVersion);
            _view.DrawEnemy(_chosen, _knowledge.KillsOf(_chosen), _openVersion, _isAnyOpen);
        }

        private void GatherEntries()
        {
            _openVersion = _knowledge.OpenVersion;
            _entriesVersion = ++_gathered;
            _entries.Clear();
            _isAnyOpen = false;
            var enemies = _facts.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (!_knowledge.IsMet(enemies[i]))
                {
                    continue;
                }

                _isAnyOpen = true;
                string name = _assets.EnemyName(enemies[i]);
                if (IsFound(name))
                {
                    _entries.Add(new WikiEntry(enemies[i], name, true));
                }
            }

            for (int i = 0; i < enemies.Count && _search.Length == 0; i++)
            {
                if (!_knowledge.IsMet(enemies[i]) && _knowledge.IsListed(enemies[i]))
                {
                    _entries.Add(new WikiEntry(enemies[i], WikiEntry.ClosedName, false));
                }
            }
        }

        private bool IsFound(string name)
        {
            return name.Contains(_search, StringComparison.OrdinalIgnoreCase);
        }
    }
}
