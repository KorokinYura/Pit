using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Locations;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The baked content turned round for the wiki: what an enemy drops, where it lives and who helps it, where an item comes from
    /// and what it is for. Nothing here knows what is open (<see cref="WikiKnowledge"/>). The lists follow the catalog's order, the
    /// places the content's. Everything is made once per content and kept while the content is missing; an unknown id has nothing.
    /// </summary>
    public sealed class WikiFacts
    {
        private const double Permille = 1000;
        private const double Million = 1_000_000;

        private readonly ContentAssetIndex _assets;
        // Owned by the world and disposed with it.
        private readonly EntityQuery _content;
        private readonly EntityQuery _start;
        private readonly EntityQuery _economy;
        private readonly List<ContentId> _enemies = new List<ContentId>();
        private readonly HashSet<ContentId> _entries = new HashSet<ContentId>();
        private readonly Dictionary<ContentId, List<DropFact>> _drops = new Dictionary<ContentId, List<DropFact>>();
        private readonly Dictionary<ContentId, List<RareList>> _rareLists = new Dictionary<ContentId, List<RareList>>();
        private readonly Dictionary<ContentId, List<DropSource>> _sources = new Dictionary<ContentId, List<DropSource>>();
        private readonly Dictionary<ContentId, List<ContentId>> _places = new Dictionary<ContentId, List<ContentId>>();
        private readonly Dictionary<ContentId, List<ContentId>> _clans = new Dictionary<ContentId, List<ContentId>>();
        private readonly Dictionary<ContentId, List<ContentId>> _questsGiving = new Dictionary<ContentId, List<ContentId>>();
        private readonly Dictionary<ContentId, List<ContentId>> _recipesFor = new Dictionary<ContentId, List<ContentId>>();
        private readonly Dictionary<ContentId, List<ContentId>> _recipesUsing = new Dictionary<ContentId, List<ContentId>>();
        private readonly Dictionary<ContentId, List<RecipeIngredient>> _ingredients = new Dictionary<ContentId, List<RecipeIngredient>>();
        private readonly Dictionary<ContentId, ContentId> _results = new Dictionary<ContentId, ContentId>();
        private readonly HashSet<ContentId> _sold = new HashSet<ContentId>();
        private readonly HashSet<ContentId> _reachable = new HashSet<ContentId>();
        private readonly HashSet<ContentId> _obtainable = new HashSet<ContentId>();
        // What the facts were made from.
        private BlobAssetReference<ContentBlob> _readContent;
        private ContentId _readStart;
        private ContentId _crystal;

        public WikiFacts(World world, ContentAssetIndex assets)
        {
            _assets = assets;
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _start = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StartLocation>());
            _economy = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>());
        }

        /// <summary>Grows only when the facts were made again.</summary>
        public uint Version { get; private set; }

        /// <summary>Every enemy but the dummies, which have no entry.</summary>
        public IReadOnlyList<ContentId> Enemies => _enemies;

        /// <summary>Whether it is one of <see cref="Enemies"/>.</summary>
        public bool HasEntry(ContentId enemy) => _entries.Contains(enemy);

        /// <summary>Makes the facts again when the content, the start or the crystal item is another one; <see cref="WikiKnowledge.Read"/> calls it.</summary>
        public void Read()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated
                || !_start.TryGetSingleton<StartLocation>(out var start) || !_economy.TryGetSingleton<EconomyRules>(out var economy))
            {
                return;
            }

            if (content.Blob == _readContent && start.LocationId == _readStart && economy.CrystalItemId == _crystal)
            {
                return;
            }

            _readContent = content.Blob;
            _readStart = start.LocationId;
            _crystal = economy.CrystalItemId;
            ref var blob = ref content.Blob.Value;
            ReadEnemies(ref blob);
            ReadLocations(ref blob, start.LocationId);
            // After the locations: a quest's claim makes one reachable too.
            ReadQuests(ref blob);
            ReadRecipes(ref blob);
            ReadShop(ref blob);
            // Last: it goes by all of the above.
            ReadObtainable(ref blob);
            Version++;
        }

        /// <summary>The entries of the enemy's loot table, each with its own chance.</summary>
        public IReadOnlyList<DropFact> DropsOf(ContentId enemy) => ListOf(_drops, enemy);

        /// <summary>The rolls of the enemy's loot table.</summary>
        public IReadOnlyList<RareList> RareListsOf(ContentId enemy) => ListOf(_rareLists, enemy);

        /// <summary>Each enemy that drops the item once, the likeliest first.</summary>
        public IReadOnlyList<DropSource> DroppedBy(ContentId item) => ListOf(_sources, item);

        /// <summary>The locations with a spawn zone of the enemy, each once.</summary>
        public IReadOnlyList<ContentId> PlacesOf(ContentId enemy) => ListOf(_places, enemy);

        /// <summary>The quests with the item among their rewards, without those no longer given.</summary>
        public IReadOnlyList<ContentId> QuestsGiving(ContentId item) => ListOf(_questsGiving, item);

        /// <summary>The recipes that make the item.</summary>
        public IReadOnlyList<ContentId> RecipesFor(ContentId item) => ListOf(_recipesFor, item);

        /// <summary>The recipes that take the item.</summary>
        public IReadOnlyList<ContentId> RecipesUsing(ContentId item) => ListOf(_recipesUsing, item);

        /// <summary>What one run of the recipe takes.</summary>
        public IReadOnlyList<RecipeIngredient> IngredientsOf(ContentId recipe) => ListOf(_ingredients, recipe);

        /// <summary>The item the recipe makes; none for an unknown one.</summary>
        public ContentId ResultOf(ContentId recipe) => _results.TryGetValue(recipe, out var result) ? result : default;

        /// <summary>The enemies that come to help this one (CallForHelpSystem): all of its clan, its own type too; empty without a clan.</summary>
        public IReadOnlyList<ContentId> ClanOf(ContentId enemy) => ListOf(_clans, enemy);

        /// <summary>Whether the hub's shop, the one the shop window shows, sells the item.</summary>
        public bool IsSold(ContentId item) => _sold.Contains(item);

        /// <summary>Whether dismantling gives the item: the crystal.</summary>
        public bool IsFromDismantling(ContentId item) => !item.IsNone && item == _crystal;

        /// <summary>
        /// Whether a new game can come to the location: the hub, the start, and where a quest that is still given or a passage leads.
        /// Whether it is open now is <see cref="WikiKnowledge.IsPlaceOpen"/>'s answer.
        /// </summary>
        public bool CanBeReached(ContentId location) => _reachable.Contains(location);

        /// <summary>
        /// Whether a new game can get the item: an enemy that lives where it can come drops it, the shop sells it, a quest that is
        /// still given or dismantling gives it, a class starts with it, or a recipe the player can learn makes it of such items.
        /// </summary>
        public bool CanBeGot(ContentId item) => _obtainable.Contains(item);

        private void ReadEnemies(ref ContentBlob content)
        {
            _enemies.Clear();
            _entries.Clear();
            _drops.Clear();
            _rareLists.Clear();
            _sources.Clear();
            _clans.Clear();
            var clanMembers = new Dictionary<ContentId, List<ContentId>>();
            foreach (var id in _assets.EnemyIds)
            {
                int index = content.FindEnemy(id);
                if (index < 0 || content.Enemies[index].IsDummy)
                {
                    continue;
                }

                ref var enemy = ref content.Enemies[index];
                _enemies.Add(id);
                _entries.Add(id);
                if (!enemy.ClanId.IsNone)
                {
                    // One list for the whole clan, filled as its members come.
                    Add(clanMembers, enemy.ClanId, id);
                    _clans.Add(id, clanMembers[enemy.ClanId]);
                }

                int table = content.FindLootTable(enemy.LootTableId);
                if (table >= 0)
                {
                    ReadLoot(id, ref content.LootTables[table]);
                }
            }
        }

        private void ReadLoot(ContentId enemy, ref LootTableBlob table)
        {
            var chances = new Dictionary<ContentId, double>();
            for (int i = 0; i < table.Entries.Length; i++)
            {
                var entry = table.Entries[i];
                // Content may keep an entry at 0: it never drops, so its line could never open.
                if (entry.ChancePermille > 0)
                {
                    double chance = entry.ChancePermille / Permille;
                    Add(_drops, enemy, new DropFact(entry.ItemId, chance, entry.Min, entry.Max));
                    Join(chances, entry.ItemId, chance);
                }
            }

            for (int i = 0; i < table.Rolls.Length; i++)
            {
                ref var roll = ref table.Rolls[i];
                double chance = roll.ChancePerMillion / Million;
                Add(_rareLists, enemy, new RareList(chance, roll.ItemIds.ToArray()));
                for (int item = 0; item < roll.ItemIds.Length; item++)
                {
                    Join(chances, roll.ItemIds[item], chance / roll.ItemIds.Length);
                }
            }

            foreach (var (item, chance) in chances)
            {
                AddSource(item, new DropSource(enemy, chance));
            }
        }

        /// <summary>One more way for the item to drop: the chance of at least one of them, each rolled by itself.</summary>
        private void Join(Dictionary<ContentId, double> chances, ContentId item, double chance)
        {
            chances.TryGetValue(item, out double others);
            chances[item] = others + (1 - others) * chance;
        }

        /// <summary>Behind every source as likely or likelier, so equal ones keep the enemies' order.</summary>
        private void AddSource(ContentId item, DropSource source)
        {
            if (!_sources.TryGetValue(item, out var sources))
            {
                sources = new List<DropSource>();
                _sources.Add(item, sources);
            }

            int place = sources.Count;
            while (place > 0 && sources[place - 1].Chance < source.Chance)
            {
                place--;
            }

            sources.Insert(place, source);
        }

        private void ReadLocations(ref ContentBlob content, ContentId start)
        {
            _places.Clear();
            _reachable.Clear();
            _reachable.Add(start);
            for (int i = 0; i < content.LocationOrder.Length; i++)
            {
                ref var location = ref content.Locations[content.LocationOrder[i]];
                if (location.IsHub)
                {
                    _reachable.Add(location.Id);
                }

                for (int p = 0; p < location.Passages.Length; p++)
                {
                    _reachable.Add(location.Passages[p].Target);
                }

                for (int z = 0; z < location.SpawnZones.Length; z++)
                {
                    AddOnce(_places, location.SpawnZones[z].EnemyId, location.Id);
                }
            }
        }

        private void ReadQuests(ref ContentBlob content)
        {
            _questsGiving.Clear();
            foreach (var id in _assets.QuestIds)
            {
                int index = content.FindQuest(id);
                if (index < 0 || content.Quests[index].IsRetired)
                {
                    continue;
                }

                ref var quest = ref content.Quests[index];
                for (int r = 0; r < quest.RewardItems.Length; r++)
                {
                    AddOnce(_questsGiving, quest.RewardItems[r].ItemId, id);
                }

                for (int l = 0; l < quest.OpensLocations.Length; l++)
                {
                    _reachable.Add(quest.OpensLocations[l]);
                }
            }
        }

        private void ReadRecipes(ref ContentBlob content)
        {
            _recipesFor.Clear();
            _recipesUsing.Clear();
            _ingredients.Clear();
            _results.Clear();
            foreach (var id in _assets.RecipeIds)
            {
                int index = content.FindRecipe(id);
                if (index < 0)
                {
                    continue;
                }

                ref var recipe = ref content.Recipes[index];
                Add(_recipesFor, recipe.ResultItemId, id);
                _results.Add(id, recipe.ResultItemId);
                for (int i = 0; i < recipe.Ingredients.Length; i++)
                {
                    AddOnce(_recipesUsing, recipe.Ingredients[i].ItemId, id);
                    Add(_ingredients, id, new RecipeIngredient(recipe.Ingredients[i].ItemId, recipe.Ingredients[i].Count));
                }
            }
        }

        private void ReadShop(ref ContentBlob content)
        {
            _sold.Clear();
            var shop = _assets.HubShop;
            int index = shop == null ? -1 : content.FindShop(new ContentId(shop.name));
            if (index < 0)
            {
                return;
            }

            ref var goods = ref content.Shops[index].ItemIds;
            for (int i = 0; i < goods.Length; i++)
            {
                _sold.Add(goods[i]);
            }
        }

        private void ReadObtainable(ref ContentBlob content)
        {
            _obtainable.Clear();
            _obtainable.UnionWith(_sold);
            _obtainable.UnionWith(_questsGiving.Keys);
            if (!_crystal.IsNone)
            {
                _obtainable.Add(_crystal);
            }

            foreach (var enemy in _enemies)
            {
                if (LivesInReach(enemy))
                {
                    AddLootOf(enemy);
                }
            }

            // Every class: the first character is a starter, the later ones may be any.
            for (int c = 0; c < content.Classes.Length; c++)
            {
                ref var gear = ref content.Classes[c].StartingGear;
                for (int g = 0; g < gear.Length; g++)
                {
                    _obtainable.Add(gear[g].ItemId);
                }
            }

            AddCrafted(ref content);
        }

        private bool LivesInReach(ContentId enemy)
        {
            foreach (var place in PlacesOf(enemy))
            {
                if (CanBeReached(place))
                {
                    return true;
                }
            }

            return false;
        }

        private void AddLootOf(ContentId enemy)
        {
            foreach (var drop in DropsOf(enemy))
            {
                _obtainable.Add(drop.ItemId);
            }

            foreach (var list in RareListsOf(enemy))
            {
                _obtainable.UnionWith(list.Items);
            }
        }

        /// <summary>What the recipes make of what can be got, round after round: a result may be an ingredient, and an item may teach a recipe.</summary>
        private void AddCrafted(ref ContentBlob content)
        {
            var teachers = new Dictionary<ContentId, List<ContentId>>();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                if (!item.TaughtRecipeId.IsNone)
                {
                    Add(teachers, item.TaughtRecipeId, item.Id);
                }
            }

            bool isAdded = true;
            while (isAdded)
            {
                isAdded = false;
                for (int r = 0; r < content.Recipes.Length; r++)
                {
                    ref var recipe = ref content.Recipes[r];
                    if (CanBeLearned(ref recipe, teachers) && CanBeMade(ref recipe))
                    {
                        isAdded |= _obtainable.Add(recipe.ResultItemId);
                    }
                }
            }
        }

        private bool CanBeLearned(ref RecipeBlob recipe, Dictionary<ContentId, List<ContentId>> teachers)
        {
            return recipe.IsKnownFromStart || (teachers.TryGetValue(recipe.Id, out var items) && items.Exists(CanBeGot));
        }

        private bool CanBeMade(ref RecipeBlob recipe)
        {
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                if (!CanBeGot(recipe.Ingredients[i].ItemId))
                {
                    return false;
                }
            }

            return true;
        }

        private IReadOnlyList<T> ListOf<T>(Dictionary<ContentId, List<T>> lists, ContentId id)
        {
            return lists.TryGetValue(id, out var list) ? list : Array.Empty<T>();
        }

        private void Add<T>(Dictionary<ContentId, List<T>> lists, ContentId id, T value)
        {
            if (!lists.TryGetValue(id, out var list))
            {
                list = new List<T>();
                lists.Add(id, list);
            }

            list.Add(value);
        }

        /// <summary>For one owner's values added one after another: a value that is the list's last is not added again.</summary>
        private void AddOnce(Dictionary<ContentId, List<ContentId>> lists, ContentId id, ContentId value)
        {
            if (!lists.TryGetValue(id, out var list) || list[^1] != value)
            {
                Add(lists, id, value);
            }
        }
    }
}
