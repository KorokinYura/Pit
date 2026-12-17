using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    /// <summary>The stash window's order: its sort keys and its search, made again only when the stash, the sort or the search changed.</summary>
    public sealed class StashOrderTests
    {
        private readonly List<Object> _created = new List<Object>();
        private SimTestWorld _sim = null!;
        private StashReader _reader = null!;
        private StashOrder _order = null!;

        private ItemContainerRef Stash => _sim.InventoryOf(_sim.Stash);

        [SetUp]
        public void SetUp()
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            _created.Add(catalog);
            catalog.Assets = new List<ScriptableObject>
            {
                Item("iron_sword", "Iron sword", ItemKind.Equipment, EquipmentType.OneHandedWeapon, 1, ItemRarity.Common),
                Item("rusty_sword", "Rusty sword", ItemKind.Equipment, EquipmentType.OneHandedWeapon, 0, ItemRarity.Common),
                Item("fine_sword", "Fine sword", ItemKind.Equipment, EquipmentType.OneHandedWeapon, 1, ItemRarity.Rare),
                Item("wooden_shield", "Wooden shield", ItemKind.Equipment, EquipmentType.Shield, 0, ItemRarity.Common),
                Item("rat_tail", "Rat tail", ItemKind.Resource, EquipmentType.None, 0, ItemRarity.Common),
                Item("wolf_pelt", "wolf pelt", ItemKind.Resource, EquipmentType.None, 0, ItemRarity.Common),
                Item("amber", "Amber", ItemKind.Resource, EquipmentType.None, 0, ItemRarity.Uncommon),
                Item("weapon_scroll", "Weapon scroll", ItemKind.Scroll, EquipmentType.None, 1, ItemRarity.Common),
                Item("rage_potion", "Rage potion", ItemKind.Consumable, EquipmentType.None, 0, ItemRarity.Common),
                Item("rare_spellbook", "Rare spellbook", ItemKind.SkillBook, EquipmentType.None, 0, ItemRarity.Rare),
                Item("wolf_tail", "Wolf tail", ItemKind.Trophy, EquipmentType.None, 0, ItemRarity.Common),
            };
            // NUnit runs no TearDown after a SetUp that threw: what was made so far is let go here.
            var assets = new ContentAssetIndex(catalog);
            _order = new StashOrder(assets, new ItemCategories(assets));
            try
            {
                _sim = new SimTestWorld();
                _sim.Tick();
                _reader = new StashReader(_sim.World);
            }
            catch
            {
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _order.Dispose();
            _sim?.Dispose();
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        /// <summary>Every kind, equipment type and rarity fits the bits StashOrder packs it in (4, 4 and 8, by tens).</summary>
        [Test]
        public void SortKeyFields_FitTheirBits()
        {
            foreach (int kind in System.Enum.GetValues(typeof(ItemKind)))
            {
                Assert.That(kind / 10, Is.InRange(0, 15), $"ItemKind {kind}");
            }

            foreach (int type in System.Enum.GetValues(typeof(EquipmentType)))
            {
                Assert.That(type / 10, Is.InRange(0, 15), $"EquipmentType {type}");
            }

            foreach (int rarity in System.Enum.GetValues(typeof(ItemRarity)))
            {
                Assert.That(rarity / 10, Is.InRange(0, 255), $"ItemRarity {rarity}");
            }
        }

        /// <summary>Kind first (the item's kind, then its equipment type), then rank, rarity, name, then the stash slot.</summary>
        [Test]
        public void Sort_Kind_TiesByRankRarityNameSlot()
        {
            Fill("iron_sword", "rat_tail", "rusty_sword", "rat_tail", "weapon_scroll", "wolf_pelt", "rage_potion", "fine_sword", "wooden_shield", "amber");

            Assert.That(Shown(), Is.EqualTo(new[] { 1, 3, 5, 9, 2, 0, 7, 8, 6, 4 }));
            Assert.That(_order.Sort, Is.EqualTo(StashSort.Kind), "it starts by kind");
        }

        /// <summary>A trophy's kind key (6) sorts it after the skill books (5), the last kind before it.</summary>
        [Test]
        public void Sort_Kind_TrophyAfterSkillBook()
        {
            Fill("wolf_tail", "rare_spellbook", "weapon_scroll");

            Assert.That(Shown(), Is.EqualTo(new[] { 2, 1, 0 }));
        }

        [Test]
        public void Sort_Name_CaseIgnored()
        {
            Fill("wolf_pelt", "amber", "rusty_sword", "iron_sword", "rat_tail", "rat_tail");

            _order.SortBy(StashSort.Name);

            // "Amber", "Iron sword", "Rat tail" (slots 4 and 5), "Rusty sword", "wolf pelt".
            Assert.That(Shown(), Is.EqualTo(new[] { 1, 3, 4, 5, 2, 0 }));
        }

        [Test]
        public void Search_DisplayNameContains_CaseIgnored_EmptyShowsAll_CountNofM()
        {
            Fill("iron_sword", "rat_tail", "rusty_sword", "weapon_scroll", "wolf_pelt");

            _order.Find("SWORD");
            Assert.That(Shown(), Is.EqualTo(new[] { 2, 0 }), "the swords, in the sort's order");
            Assert.That((_order.Count, _order.Total, _order.IsSearching), Is.EqualTo((2, 5, true)));

            _order.Find("tail");
            Assert.That(Shown(), Is.EqualTo(new[] { 1 }));
            _order.Find("rat tail ");
            Assert.That(Shown(), Is.Empty, "the name doesn't contain it");
            Assert.That((_order.Count, _order.Total), Is.EqualTo((0, 5)));

            _order.Find("");
            Assert.That(Shown(), Has.Length.EqualTo(5));
            Assert.That(_order.IsSearching, Is.False);
        }

        /// <summary>Review Focus 3: a frame with nothing changed sorts nothing and allocates nothing.</summary>
        [Test]
        public void Unchanged_NoResort_NoAllocation()
        {
            for (int i = 0; i < 1000; i++)
            {
                _sim.Put(Stash, i, i % 3 == 0 ? "iron_sword" : i % 3 == 1 ? "rat_tail" : "weapon_scroll", 1);
            }

            _reader.Read();
            _order.Update(_reader.Snapshot);
            uint version = _order.Version;
            _order.SortBy(StashSort.Name);
            _order.Update(_reader.Snapshot);
            _order.SortBy(StashSort.Kind);
            _order.Find("o");
            _order.Update(_reader.Snapshot);
            Assert.That(_order.Version, Is.EqualTo(version + 2), "a change sorts again");
            version = _order.Version;

            Assert.That(() =>
            {
                _reader.Read();
                _order.Update(_reader.Snapshot);
            }, Is.Not.AllocatingGCMemory(), "unchanged");
            Assert.That(_order.Version, Is.EqualTo(version), "nothing changed: no sort");

            // A sort and a search of a warm order allocate nothing either.
            TestDelegate sortAndSearch = () =>
            {
                _order.SortBy(StashSort.Rarity);
                _order.Update(_reader.Snapshot);
                _order.Find("O");
                _order.Update(_reader.Snapshot);
                _order.SortBy(StashSort.Kind);
                _order.Update(_reader.Snapshot);
                _order.Find("o");
                _order.Update(_reader.Snapshot);
            };
            sortAndSearch();
            Assert.That(sortAndSearch, Is.Not.AllocatingGCMemory(), "sorted and searched");
            Assert.That(_order.Version, Is.EqualTo(version + 8));
        }

        /// <summary>The Sell tab's order (decision 18): a stack wholly listed is left out, a partly listed one stays.</summary>
        [Test]
        public void Update_WholeStackListed_LeftOut_PartlyListedStays()
        {
            _sim.Put(Stash, 0, "rat_tail", 5);
            _sim.Put(Stash, 1, "iron_sword", 1);
            _sim.Put(Stash, 2, "wolf_pelt", 3);
            var listed = new Listed();
            listed.Set(0, 2);
            listed.Set(1, 1);
            listed.Set(2, 4);

            Assert.That(Shown(listed), Is.EqualTo(new[] { 0 }), "the sword and the pelts wholly listed, two tails of five");
            Assert.That((_order.Count, _order.Total, _order.Listed), Is.EqualTo((1, 3, 2)));

            listed.Set(0, 5);
            Assert.That(Shown(listed), Is.Empty);
            Assert.That((_order.Count, _order.Total, _order.Listed), Is.EqualTo((0, 3, 3)), "everything is in the list");
        }

        /// <summary>Review Focus 3: a list edit orders again, as a sort does, with no allocation.</summary>
        [Test]
        public void Update_ListChanged_Reorders_NoAllocation()
        {
            for (int i = 0; i < 1000; i++)
            {
                _sim.Put(Stash, i, i % 2 == 0 ? "iron_sword" : "rat_tail", 1);
            }

            var listed = new Listed();
            _reader.Read();
            _order.Update(_reader.Snapshot, listed);
            uint version = _order.Version;
            _order.Update(_reader.Snapshot, listed);
            Assert.That(_order.Version, Is.EqualTo(version), "unchanged");

            TestDelegate edit = () =>
            {
                listed.Set(0, 1);
                _order.Update(_reader.Snapshot, listed);
                listed.Set(0, 0);
                _order.Update(_reader.Snapshot, listed);
            };
            edit();
            Assert.That(edit, Is.Not.AllocatingGCMemory());
            Assert.That(_order.Version, Is.EqualTo(version + 4), "each edit ordered again");
            listed.Set(0, 1);
            _order.Update(_reader.Snapshot, listed);
            Assert.That(_order.Count, Is.EqualTo(999));
        }

        /// <summary>Review Focus 4: the stash window after the shop's Sell tab shows every item.</summary>
        [Test]
        public void Update_WithoutListed_AfterListedOrder_ShowsEverything()
        {
            Fill("iron_sword", "rat_tail");
            var listed = new Listed();
            listed.Set(0, 1);
            Assert.That(Shown(listed), Is.EqualTo(new[] { 1 }), "precondition");

            Assert.That(Shown(), Is.EqualTo(new[] { 1, 0 }), "no list: everything");
            Assert.That(_order.Listed, Is.EqualTo(0));

            Assert.That(Shown(listed), Is.EqualTo(new[] { 1 }), "the list again");
            uint version = _order.Version;
            _order.Reset();
            Assert.That(Shown(listed), Is.EqualTo(new[] { 1 }));
            Assert.That(_order.Version, Is.Not.EqualTo(version), "a reset orders afresh");
        }

        /// <summary>Decision 21: only the category's items; Listed counts the category's wholly listed items alone.</summary>
        [Test]
        public void Update_Category_OnlyItsItems_ListedCountsTheCategorysOnly()
        {
            Fill("iron_sword", "rat_tail", "rusty_sword", "weapon_scroll", "wolf_tail", "fine_sword");
            var listed = new Listed();
            listed.Set(2, 1);
            listed.Set(1, 1);

            Assert.That(Shown(listed, ItemCategory.Weapons), Is.EqualTo(new[] { 0, 5 }), "the swords left unlisted, in the sort's order");
            Assert.That((_order.Count, _order.Total, _order.Listed), Is.EqualTo((2, 6, 1)), "the rat tail listed is no weapon");

            Assert.That(Shown(listed, ItemCategory.Other), Is.EqualTo(new[] { 4 }), "the trophy alone");
            Assert.That(_order.Listed, Is.EqualTo(0));
            Assert.That(Shown(listed, ItemCategory.Jewelry), Is.Empty);
            Assert.That((_order.Count, _order.Total, _order.Listed), Is.EqualTo((0, 6, 0)));
        }

        /// <summary>Decision 21: an item shows when it is in the category and its name contains the text; Listed is before the search.</summary>
        [Test]
        public void Update_CategoryAndSearch_BothApply()
        {
            Fill("iron_sword", "weapon_scroll", "rusty_sword", "wooden_shield", "fine_sword");
            var listed = new Listed();
            listed.Set(4, 1);
            _order.Find("s");

            Assert.That(Shown(listed, ItemCategory.Weapons), Is.EqualTo(new[] { 2, 0 }), "weapons named with an s; the fine sword listed");
            _order.Find("rusty");
            Assert.That(Shown(listed, ItemCategory.Weapons), Is.EqualTo(new[] { 2 }));
            Assert.That(_order.Listed, Is.EqualTo(1), "counted before the search");
            _order.Find("scroll");
            Assert.That(Shown(listed, ItemCategory.Weapons), Is.Empty, "the scroll is no weapon");
            Assert.That(_order.IsSearching, Is.True);
        }

        /// <summary>Review Focus 3: a category change orders once; the same one doesn't; neither allocates once warm.</summary>
        [Test]
        public void Update_CategoryChanged_Reorders_UnchangedDoesNot_NoAllocation()
        {
            for (int i = 0; i < 1000; i++)
            {
                _sim.Put(Stash, i, i % 3 == 0 ? "iron_sword" : i % 3 == 1 ? "rat_tail" : "weapon_scroll", 1);
            }

            var listed = new Listed();
            _reader.Read();
            _order.Update(_reader.Snapshot, listed, ItemCategory.All);
            uint version = _order.Version;
            _order.Update(_reader.Snapshot, listed, ItemCategory.All);
            Assert.That(_order.Version, Is.EqualTo(version), "unchanged");
            _order.Update(_reader.Snapshot, listed, ItemCategory.Weapons);
            Assert.That(_order.Version, Is.EqualTo(version + 1), "a new category orders again");
            Assert.That(_order.Count, Is.EqualTo(334));
            _order.Update(_reader.Snapshot, listed, ItemCategory.Weapons);
            Assert.That(_order.Version, Is.EqualTo(version + 1), "the same one doesn't");

            TestDelegate switchFilter = () =>
            {
                _order.Update(_reader.Snapshot, listed, ItemCategory.ScrollsAndBooks);
                _order.Update(_reader.Snapshot, listed, ItemCategory.ScrollsAndBooks);
                _order.Update(_reader.Snapshot, listed, ItemCategory.Weapons);
            };
            switchFilter();
            Assert.That(switchFilter, Is.Not.AllocatingGCMemory());
            Assert.That(_order.Version, Is.EqualTo(version + 5));
        }

        /// <summary>Review Focus 4: the stash window after a filtered Sell tab shows every item.</summary>
        [Test]
        public void Update_WithoutCategory_AfterFilteredOrder_ShowsEverything()
        {
            Fill("iron_sword", "rat_tail", "wolf_tail");
            var listed = new Listed();
            Assert.That(Shown(listed, ItemCategory.Other), Is.EqualTo(new[] { 2 }), "precondition");

            Assert.That(Shown(), Is.EqualTo(new[] { 1, 0, 2 }), "the stash window: everything");
            Assert.That(Shown(listed), Is.EqualTo(new[] { 1, 0, 2 }), "the listed overload: everything too");
        }

        /// <summary>
        /// Decision 44: an item filter (the Dismantle tab's) shows only what it allows, before the listed count and the search;
        /// a new filter version orders again, the same doesn't; null shows everything, as before.
        /// </summary>
        [Test]
        public void Filter_ShowsOnlyWhatItAllows_VersionChangeReorders_NullUnchanged()
        {
            Fill("iron_sword", "rat_tail", "rusty_sword", "weapon_scroll", "fine_sword");
            var listed = new Listed();
            listed.Set(4, 1);
            var filter = new Allows("iron_sword", "rusty_sword", "fine_sword");

            Assert.That(Shown(listed, filter), Is.EqualTo(new[] { 2, 0 }), "the swords the filter allows, the listed one left out");
            Assert.That((_order.Count, _order.Total, _order.Listed), Is.EqualTo((2, 5, 1)), "the listed count is of what the filter allows");
            uint version = _order.Version;
            Assert.That(Shown(listed, filter), Is.EqualTo(new[] { 2, 0 }));
            Assert.That(_order.Version, Is.EqualTo(version), "the same filter and version: no order");

            filter.Set("rat_tail");
            Assert.That(Shown(listed, filter), Is.EqualTo(new[] { 1 }), "a new version orders again");
            Assert.That(_order.Version, Is.EqualTo(version + 1));
            Assert.That(_order.Listed, Is.EqualTo(0), "the listed sword is no longer allowed");

            _order.Find("rat");
            Assert.That(Shown(listed, new Allows("iron_sword")), Is.Empty, "another filter orders again, the search after it");
            Assert.That(_order.IsSearching, Is.True);
            _order.Find("");

            Assert.That(Shown(listed), Is.EqualTo(new[] { 1, 2, 0, 3 }), "without a filter: everything but the listed");
            Assert.That(Shown(), Is.EqualTo(new[] { 1, 2, 0, 4, 3 }), "the stash window: everything");
        }

        private void Fill(params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                _sim.Put(Stash, i, keys[i], 1);
            }
        }

        /// <summary>The stash slots the window shows, in its order.</summary>
        private int[] Shown(IListedUnits? listed, ItemCategory category)
        {
            _reader.Read();
            _order.Update(_reader.Snapshot, listed, category);
            var stash = _reader.Snapshot.Value;
            return Enumerable.Range(0, _order.Count).Select(place => stash.Slots[_order.IndexAt(place)]).ToArray();
        }

        private int[] Shown(IListedUnits? listed, IStashFilter filter)
        {
            _reader.Read();
            _order.Update(_reader.Snapshot, listed, ItemCategory.All, filter);
            var stash = _reader.Snapshot.Value;
            return Enumerable.Range(0, _order.Count).Select(place => stash.Slots[_order.IndexAt(place)]).ToArray();
        }

        private int[] Shown(IListedUnits? listed = null)
        {
            _reader.Read();
            if (listed != null)
            {
                _order.Update(_reader.Snapshot, listed);
            }
            else
            {
                _order.Update(_reader.Snapshot);
            }

            var stash = _reader.Snapshot.Value;
            return Enumerable.Range(0, _order.Count).Select(place => stash.Slots[_order.IndexAt(place)]).ToArray();
        }

        private ItemAsset Item(string key, string name, ItemKind kind, EquipmentType equipment, int rank, ItemRarity rarity)
        {
            var item = ScriptableObject.CreateInstance<ItemAsset>();
            item.name = key;
            item.DisplayName = name;
            item.Kind = kind;
            item.Equipment = equipment;
            item.Rank = rank;
            item.Rarity = rarity;
            _created.Add(item);
            return item;
        }

        /// <summary>Units listed per stash slot, as the Sell tab's list says them.</summary>
        private sealed class Listed : IListedUnits
        {
            private readonly Dictionary<int, int> _counts = new Dictionary<int, int>();

            public uint Version { get; private set; } = 1;

            public int ListedOf(int stashSlot)
            {
                return _counts.TryGetValue(stashSlot, out int count) ? count : 0;
            }

            public void Set(int stashSlot, int count)
            {
                _counts[stashSlot] = count;
                Version++;
            }
        }

        /// <summary>Allows only some items, as the Dismantle tab allows what can be dismantled.</summary>
        private sealed class Allows : IStashFilter
        {
            private readonly HashSet<ContentId> _items = new HashSet<ContentId>();

            public Allows(params string[] keys)
            {
                Set(keys);
            }

            public uint Version { get; private set; }

            public bool Shows(in SlotItem item)
            {
                return _items.Contains(item.Id);
            }

            public void Set(params string[] keys)
            {
                _items.Clear();
                foreach (string key in keys)
                {
                    _items.Add(new ContentId(key));
                }

                Version++;
            }
        }
    }
}
