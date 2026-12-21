using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.UI.Common;
using Unity.Collections;
using Unity.Entities;

namespace Pit.UI.Enhancing
{
    /// <summary>
    /// Reads what one enhancement window shows, as long as that is open: its character's items (or the stash's), what
    /// enhancing the item would do, the scrolls for it (looked for again only when the items or the item changed), and how
    /// an attempt ended. Read-only, with no allocation once warm.
    /// </summary>
    public sealed class EnhancementReader
    {
        private readonly EntityManager _entityManager;
        private readonly IEnhancementItems _items;
        private readonly TickClock _clock;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _rules;
        private readonly EntityQuery _results;
        // What the offered scrolls were looked for with.
        private uint _scrollsVersion;
        private ItemAsset? _scrollsItem;

        /// <param name="rules">Of <see cref="EnhancementRules"/>.</param>
        /// <param name="results">Of <see cref="ItemEnhancedEvent"/>.</param>
        public EnhancementReader(World world, IEnhancementItems items, EntityQuery rules, EntityQuery results, TickClock clock, UiConfig config, ContentAssetIndex assets)
        {
            _entityManager = world.EntityManager;
            _items = items;
            _clock = clock;
            _config = config;
            _assets = assets;
            _rules = rules;
            _results = results;
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<EnhancementSnapshot> Snapshot { get; } = new ObservableData<EnhancementSnapshot>(new EnhancementSnapshot());

        /// <summary>Why an item of elsewhere can't go into the window's places.</summary>
        public string OthersRefusal => _items.OthersRefusal;

        /// <summary>Reads the window's items. Call after the roster's read of the same frame.</summary>
        public void ReadItems()
        {
            _items.Read();
        }

        /// <summary>Fills the snapshot from the items read last.</summary>
        /// <param name="item">The item in the window; the default value for none.</param>
        /// <param name="scroll">The chosen scroll; the default value for none.</param>
        public void Read(in DragPayload item, in DragPayload scroll)
        {
            var shown = Snapshot.Value;
            var placed = Find(item);
            var chosen = Find(scroll);
            var asset = AssetOf(placed);
            var scrollAsset = AssetOf(chosen);
            _rules.TryGetSingleton<EnhancementRules>(out var rules);
            int maxLevel = asset != null ? asset.MaxEnhancementLevel : 0;
            int chance = placed.Level < maxLevel ? rules.CalculateSuccessChancePermille(placed.Level) : 0;
            // No short circuit: each is set.
            bool isChanged = shown.SetName(_items.Name)
                | shown.SetItem(placed, IsStash(item.Container), maxLevel, chance)
                | shown.SetSets(_items.Sets)
                | shown.SetChosen(new OfferedScroll(scroll.Slot, chosen), scrollAsset != null && scrollAsset.ScrollType == ScrollType.Stable)
                | shown.SetRefusal(FindRefusal(_items.IsDead, placed.Level, chance, asset, scrollAsset))
                | ReadBonuses(shown, asset, placed.Level)
                | ReadScrolls(shown, asset);
            if (isChanged)
            {
                Snapshot.Set(shown);
            }
        }

        private bool IsStash(in ItemContainerRef container)
        {
            return container.Kind == ContainerKind.Inventory && _entityManager.HasComponent<SharedStash>(container.Owner);
        }

        /// <summary>What an item's slot holds now.</summary>
        public SlotItem Find(in DragPayload seen)
        {
            if (seen.Kind != DragKind.Item)
            {
                return default;
            }

            return _items.Find(seen.Container.Kind, seen.Slot);
        }

        /// <summary>How the newest tick's attempt on an item ended; only in the frame that saw that tick first.</summary>
        public bool TryFindResult(in DragPayload item, out ItemEnhancedEvent found)
        {
            found = default;
            if (!_clock.IsNewTick || _results.IsEmptyIgnoreFilter)
            {
                return false;
            }

            using var results = _results.ToComponentDataArray<ItemEnhancedEvent>(Allocator.Temp);
            foreach (var result in results)
            {
                if (result.Slot == item.Slot && result.ItemId == item.ItemId && result.Container.Equals(item.Container))
                {
                    found = result;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether an upgraded item's instance is gone, and the item with it.</summary>
        public bool IsGone(Entity instance)
        {
            return instance != Entity.Null && !_entityManager.Exists(instance);
        }

        /// <summary>The rule that is against it, in the simulation's words.</summary>
        private string? FindRefusal(bool isDead, int level, int chance, ItemAsset? item, ItemAsset? scroll)
        {
            if (isDead)
            {
                return ItemRefusals.DeadCharacter;
            }

            if (item == null)
            {
                return null;
            }

            if (level >= item.MaxEnhancementLevel)
            {
                return ItemRefusals.MaxLevel;
            }

            if (chance <= 0)
            {
                return ItemRefusals.NoChance;
            }

            return scroll != null && !Fits(scroll, item) ? ItemRefusals.WrongScroll : null;
        }

        private bool ReadBonuses(EnhancementSnapshot shown, ItemAsset? item, int level)
        {
            int count = 0;
            bool isChanged = false;
            for (int i = 0; item != null && i < _config.StatLines.Length; i++)
            {
                var stat = _config.StatLines[i].Stat;
                var now = default(ItemModifiers).SumOf(item, stat, level);
                var next = default(ItemModifiers).SumOf(item, stat, level + 1);
                if (next.Flat != now.Flat)
                {
                    isChanged |= shown.SetBonus(count++, new EnhancementBonus(i, false, now.Flat, next.Flat));
                }

                if (next.Percent != now.Percent)
                {
                    isChanged |= shown.SetBonus(count++, new EnhancementBonus(i, true, now.Percent, next.Percent));
                }
            }

            return shown.EndBonusesAt(count) || isChanged;
        }

        private bool ReadScrolls(EnhancementSnapshot shown, ItemAsset? item)
        {
            if (_items.Version == _scrollsVersion && item == _scrollsItem)
            {
                return false;
            }

            _scrollsVersion = _items.Version;
            _scrollsItem = item;
            int count = 0;
            bool isChanged = false;
            for (int i = 0; i < _items.ScrollPlaces; i++)
            {
                int slot = _items.SlotAt(i, out var found);
                var scroll = AssetOf(found);
                if (scroll != null && scroll.Kind == ItemKind.Scroll && (item == null || Fits(scroll, item)))
                {
                    isChanged |= shown.SetScroll(count++, new OfferedScroll(slot, found));
                }
            }

            return shown.EndScrollsAt(count) || isChanged;
        }

        private ItemAsset? AssetOf(in SlotItem item)
        {
            return _assets.TryGetItem(item.Id, out var asset) ? asset : null;
        }

        private bool Fits(ItemAsset scroll, ItemAsset item)
        {
            return default(EquipmentFit).IsScrollFor(scroll.Rank, scroll.ScrollCategory, item.Rank, item.Equipment);
        }
    }
}
