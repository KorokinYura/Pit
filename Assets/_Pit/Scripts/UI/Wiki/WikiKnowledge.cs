using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The one answer to what the wiki shows as open and what it lists (docs/design/wiki.md), from the discoveries, the open
    /// locations, the quest log and the known recipes. Read once a frame while the window is open, after <see cref="QuestsReader"/>
    /// and <see cref="KnownRecipes"/>; while the content or the discoveries are missing it keeps what it has. It only reads the world;
    /// a steady frame costs a few version reads, with no allocation once warm.
    /// </summary>
    public sealed class WikiKnowledge
    {
        private readonly EntityManager _entityManager;
        private readonly WikiFacts _facts;
        private readonly KnownRecipes _knownRecipes;
        private readonly SendableLocations _locations;
        private readonly QuestsReader _questLog;
        // Owned by the world and disposed with it.
        private readonly EntityQuery _content;
        private readonly EntityQuery _discoveries;
        private readonly ListVersion<MetEnemy> _metVersion = new ListVersion<MetEnemy>();
        private readonly ListVersion<FoundDrop> _dropsVersion = new ListVersion<FoundDrop>();
        private readonly ListVersion<FoundItem> _itemsVersion = new ListVersion<FoundItem>();
        // Everything as last read.
        private readonly Dictionary<ContentId, int> _kills = new Dictionary<ContentId, int>();
        private readonly ReadSet<(ContentId Enemy, ContentId Item)> _drops = new ReadSet<(ContentId Enemy, ContentId Item)>();
        private readonly ReadSet<ContentId> _items = new ReadSet<ContentId>();
        private readonly ReadSet<ContentId> _quests = new ReadSet<ContentId>();
        private readonly HashSet<ContentId> _places = new HashSet<ContentId>();
        private readonly HashSet<ContentId> _recipes = new HashSet<ContentId>();
        // What the known recipes make and take.
        private readonly HashSet<ContentId> _recipeItems = new HashSet<ContentId>();
        private bool _isVillageOpen;
        private uint _readFacts;
        private uint _readRecipes;
        private uint _readLocations;
        private uint _readQuests;
        private bool _canShowAll;
        private bool _showsAll;

        public WikiKnowledge(World world, WikiFacts facts, KnownRecipes knownRecipes, SendableLocations locations, QuestsReader questLog)
        {
            _entityManager = world.EntityManager;
            _facts = facts;
            _knownRecipes = knownRecipes;
            _locations = locations;
            _questLog = questLog;
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _discoveries = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Discoveries>(), ComponentType.ReadOnly<MetEnemy>(), ComponentType.ReadOnly<FoundDrop>(), ComponentType.ReadOnly<FoundItem>());
        }

        /// <summary>Whether this build offers "Show all": only the dev tools set it. Taken away, it switches <see cref="ShowsAll"/> off.</summary>
        public bool CanShowAll
        {
            get => _canShowAll;
            set
            {
                _canShowAll = value;
                ShowsAll &= value;
            }
        }

        /// <summary>Opens everything while it is on; it can't be switched on without <see cref="CanShowAll"/>.</summary>
        public bool ShowsAll
        {
            get => _showsAll;
            set
            {
                bool showsAll = value && _canShowAll;
                if (showsAll != _showsAll)
                {
                    _showsAll = showsAll;
                    Version++;
                    OpenVersion++;
                }
            }
        }

        /// <summary>Grows only when an answer, or a fact of <see cref="WikiFacts"/>, may have changed.</summary>
        public uint Version { get; private set; }

        /// <summary><see cref="Version"/> without the kills: it stays when only a count of <see cref="KillsOf"/> changed.</summary>
        public uint OpenVersion { get; private set; }

        public void Read()
        {
            _facts.Read();
            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated || !_discoveries.TryGetSingletonEntity<Discoveries>(out var discoveries))
            {
                return;
            }

            ref var blob = ref content.Blob.Value;
            bool isNewContent = _facts.Version != _readFacts;
            _readFacts = _facts.Version;
            bool isOpenChanged = ReadMet(discoveries, out bool areKillsChanged);
            isOpenChanged |= ReadDrops(discoveries);
            isOpenChanged |= ReadItems(discoveries);
            isOpenChanged |= ReadPlaces(ref blob, isNewContent);
            isOpenChanged |= ReadQuests();
            isOpenChanged |= ReadRecipes(ref blob, isNewContent);
            if (isOpenChanged)
            {
                OpenVersion++;
            }

            if (isOpenChanged || areKillsChanged)
            {
                Version++;
            }
        }

        /// <summary>
        /// Whether the enemy has a line in the list, as "???" while it isn't met: it was met, or lives in a place that is open or that
        /// a new game can reach. Never a dummy.
        /// </summary>
        public bool IsListed(ContentId enemy)
        {
            return _facts.HasEntry(enemy) && (IsMet(enemy) || LivesInReach(enemy));
        }

        /// <summary>Whether the enemy's entry is open.</summary>
        public bool IsMet(ContentId enemy)
        {
            return _facts.HasEntry(enemy) && (_showsAll || _kills.ContainsKey(enemy));
        }

        /// <summary>The counted kills, with "Show all" too.</summary>
        public int KillsOf(ContentId enemy)
        {
            return _kills.TryGetValue(enemy, out int kills) ? kills : 0;
        }

        public bool IsDropOpen(ContentId enemy, ContentId item)
        {
            return _showsAll || _drops.Contains((enemy, item));
        }

        /// <summary>Found, or, from the moment the village is open, sold there or in a recipe the player knows.</summary>
        public bool IsItemOpen(ContentId item)
        {
            return _showsAll || _items.Contains(item) || (_isVillageOpen && (_facts.IsSold(item) || _recipeItems.Contains(item)));
        }

        /// <summary>Whether the item has a line in the list, as "???" while it isn't open: it is open, or a new game can get it.</summary>
        public bool IsItemListed(ContentId item)
        {
            return IsItemOpen(item) || _facts.CanBeGot(item);
        }

        public bool IsPlaceOpen(ContentId location)
        {
            return _showsAll || _places.Contains(location);
        }

        /// <summary>Whether the place is named, as "???" while it is closed: it is open, or a new game can reach it.</summary>
        public bool IsPlaceListed(ContentId location)
        {
            return IsPlaceOpen(location) || _facts.CanBeReached(location);
        }

        /// <summary>Taken now, or completed once.</summary>
        public bool IsQuestOpen(ContentId quest)
        {
            return _showsAll || _quests.Contains(quest);
        }

        public bool IsRecipeKnown(ContentId recipe)
        {
            return _showsAll || _recipes.Contains(recipe);
        }

        private bool LivesInReach(ContentId enemy)
        {
            var places = _facts.PlacesOf(enemy);
            bool isInReach = false;
            for (int i = 0; i < places.Count && !isInReach; i++)
            {
                isInReach = IsPlaceListed(places[i]);
            }

            return isInReach;
        }

        /// <summary>The met enemies with their kills; true when other ones are met than before.</summary>
        private bool ReadMet(Entity discoveries, out bool areKillsChanged)
        {
            areKillsChanged = false;
            if (!_metVersion.MayDiffer(_entityManager, discoveries))
            {
                return false;
            }

            var met = _entityManager.GetBuffer<MetEnemy>(discoveries, true);
            bool areOthers = met.Length != _kills.Count;
            foreach (var enemy in met)
            {
                bool wasMet = _kills.TryGetValue(enemy.EnemyId, out int kills);
                areOthers |= !wasMet;
                areKillsChanged |= kills != enemy.Kills;
            }

            if (areOthers || areKillsChanged)
            {
                _kills.Clear();
                foreach (var enemy in met)
                {
                    _kills[enemy.EnemyId] = enemy.Kills;
                }
            }

            return areOthers;
        }

        private bool ReadDrops(Entity discoveries)
        {
            if (!_dropsVersion.MayDiffer(_entityManager, discoveries))
            {
                return false;
            }

            foreach (var drop in _entityManager.GetBuffer<FoundDrop>(discoveries, true))
            {
                _drops.Add((drop.EnemyId, drop.ItemId));
            }

            return _drops.EndRead();
        }

        private bool ReadItems(Entity discoveries)
        {
            if (!_itemsVersion.MayDiffer(_entityManager, discoveries))
            {
                return false;
            }

            foreach (var item in _entityManager.GetBuffer<FoundItem>(discoveries, true))
            {
                _items.Add(item.ItemId);
            }

            return _items.EndRead();
        }

        /// <summary>The open places again when one may have opened, or the content changed; true then.</summary>
        private bool ReadPlaces(ref ContentBlob content, bool isNewContent)
        {
            uint version = _locations.Version;
            if (version == _readLocations && !isNewContent)
            {
                return false;
            }

            _readLocations = version;
            _places.Clear();
            for (int i = 0; i < _locations.All.Count; i++)
            {
                _places.Add(_locations.All[i].Id);
            }

            // The hub is no place to send a group to, so it isn't among them.
            _isVillageOpen = _locations.IsHubOpen;
            for (int i = 0; i < content.Locations.Length; i++)
            {
                if (_isVillageOpen && content.Locations[i].IsHub)
                {
                    _places.Add(content.Locations[i].Id);
                }
            }

            return true;
        }

        /// <summary>The snapshot's version moves with the progress too, so the quests themselves are compared.</summary>
        private bool ReadQuests()
        {
            if (_questLog.Snapshot.Version == _readQuests)
            {
                return false;
            }

            _readQuests = _questLog.Snapshot.Version;
            var snapshot = _questLog.Snapshot.Value;
            AddQuests(snapshot, snapshot.Taken);
            AddQuests(snapshot, snapshot.Completed);
            return _quests.EndRead();
        }

        private void AddQuests(QuestsSnapshot snapshot, IReadOnlyList<QuestRow> rows)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                _quests.Add(snapshot.Quests[rows[i].Quest].Id);
            }
        }

        /// <summary>The recipes again when the known ones changed, or the content did; true then.</summary>
        private bool ReadRecipes(ref ContentBlob content, bool isNewContent)
        {
            if (_knownRecipes.Version == _readRecipes && !isNewContent)
            {
                return false;
            }

            _readRecipes = _knownRecipes.Version;
            _recipes.Clear();
            _recipeItems.Clear();
            for (int r = 0; r < content.Recipes.Length; r++)
            {
                ref var recipe = ref content.Recipes[r];
                if (!_knownRecipes.IsKnown(ref recipe))
                {
                    continue;
                }

                _recipes.Add(recipe.Id);
                _recipeItems.Add(recipe.ResultItemId);
                for (int i = 0; i < recipe.Ingredients.Length; i++)
                {
                    _recipeItems.Add(recipe.Ingredients[i].ItemId);
                }
            }

            return true;
        }

        /// <summary>
        /// Whether a list of the discoveries may have changed since it was last asked: its chunk change version. A write outside the
        /// systems in the world's current version keeps that version, so a list read at it is read again.
        /// </summary>
        private sealed class ListVersion<T> where T : unmanaged, IBufferElementData
        {
            private Entity _readOwner;
            private uint _readVersion;
            private bool _isSure;

            public bool MayDiffer(EntityManager entityManager, Entity owner)
            {
                // A job's write moves the version when the job has run.
                entityManager.CompleteDependencyBeforeRO<T>();
                var type = entityManager.GetBufferTypeHandle<T>(true);
                uint version = entityManager.GetChunk(owner).GetChangeVersion(ref type);
                if (_isSure && owner == _readOwner && version == _readVersion)
                {
                    return false;
                }

                _readOwner = owner;
                _readVersion = version;
                _isSure = version != entityManager.GlobalSystemVersion;
                return true;
            }
        }

        /// <summary>A set filled anew by a read, in two buffers that take turns, so that a read can tell whether it differs from the last one.</summary>
        private sealed class ReadSet<T>
        {
            private HashSet<T> _read = new HashSet<T>();
            private HashSet<T> _next = new HashSet<T>();

            /// <summary>Whether the last finished read had it.</summary>
            public bool Contains(T value) => _read.Contains(value);

            /// <summary>Adds to the read under way.</summary>
            public void Add(T value) => _next.Add(value);

            /// <summary>Puts the read under way in the last one's place; whether they differ. No SetEquals, which allocates.</summary>
            public bool EndRead()
            {
                bool isChanged = _next.Count != _read.Count;
                foreach (var value in _next)
                {
                    isChanged = isChanged || !_read.Contains(value);
                }

                (_read, _next) = (_next, _read);
                _next.Clear();
                return isChanged;
            }
        }
    }
}
