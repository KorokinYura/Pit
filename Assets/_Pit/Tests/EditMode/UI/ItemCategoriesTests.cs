using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The shop's filter categories (decision 19): every item in exactly one, from its kind and equipment type, once per content.</summary>
    public sealed class ItemCategoriesTests
    {
        private ContentAssetIndex _assets = null!;
        private ItemCategories _categories = null!;

        [SetUp]
        public void SetUp()
        {
            _assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            _categories = new ItemCategories(_assets);
        }

        /// <summary>Review Focus 5: a new kind or equipment type fails here until it has its category; only trophies are Other.</summary>
        [Test]
        public void EveryKindAndType_MapsToExactlyOneCategory()
        {
            foreach (ItemKind kind in Enum.GetValues(typeof(ItemKind)))
            {
                if (kind == ItemKind.Equipment)
                {
                    foreach (EquipmentType type in Enum.GetValues(typeof(EquipmentType)))
                    {
                        if (type == EquipmentType.None)
                        {
                            continue;
                        }

                        var category = _categories.Categorize(kind, type);
                        Assert.That(category, Is.Not.EqualTo(ItemCategory.All), type.ToString());
                        Assert.That(category, Is.Not.EqualTo(ItemCategory.Other), type.ToString());
                    }

                    Assert.That(_categories.Categorize(kind, EquipmentType.None), Is.EqualTo(ItemCategory.All), "equipment without a type: the content can't have it");
                    continue;
                }

                var found = _categories.Categorize(kind, EquipmentType.None);
                Assert.That(found, Is.Not.EqualTo(ItemCategory.All), kind.ToString());
                Assert.That(found == ItemCategory.Other, Is.EqualTo(kind == ItemKind.Trophy), $"{kind}: only trophies are Other");
            }

            Assert.That(_categories.Categorize(ItemKind.BossKey, EquipmentType.None), Is.EqualTo(ItemCategory.Materials));
            Assert.That(_categories.Categorize(ItemKind.Equipment, EquipmentType.OneHandedWeapon), Is.EqualTo(ItemCategory.Weapons));
            Assert.That(_categories.Categorize(ItemKind.Equipment, EquipmentType.TwoHandedWeapon), Is.EqualTo(ItemCategory.Weapons));
            Assert.That(_categories.Categorize(ItemKind.Equipment, EquipmentType.Shield), Is.EqualTo(ItemCategory.Armor));
            Assert.That(_categories.Categorize(ItemKind.Equipment, EquipmentType.Cloak), Is.EqualTo(ItemCategory.Armor));
            Assert.That(_categories.Categorize(ItemKind.Equipment, EquipmentType.Earring), Is.EqualTo(ItemCategory.Jewelry));
            Assert.That(_categories.Categorize(ItemKind.Consumable, EquipmentType.None), Is.EqualTo(ItemCategory.Consumables));
            Assert.That(_categories.Categorize(ItemKind.SkillBook, EquipmentType.None), Is.EqualTo(ItemCategory.ScrollsAndBooks));
            Assert.That(_categories.Categorize(ItemKind.Recipe, EquipmentType.None), Is.EqualTo(ItemCategory.ScrollsAndBooks));
            Assert.That(_categories.Categorize(ItemKind.Part, EquipmentType.None), Is.EqualTo(ItemCategory.Materials));
        }

        /// <summary>Decision 19: the off hand holds weapons and armor (a one-handed weapon and a shield); every other slot one category.</summary>
        [Test]
        public void EverySlotKind_HoldsOneCategory_OffHandWeaponsAndArmor()
        {
            var fit = default(EquipmentFit);
            foreach (EquipmentSlotKind slot in Enum.GetValues(typeof(EquipmentSlotKind)))
            {
                if (slot == EquipmentSlotKind.None)
                {
                    continue;
                }

                var held = Enum.GetValues(typeof(EquipmentType)).Cast<EquipmentType>()
                    .Where(type => type != EquipmentType.None && fit.Fits(type, slot))
                    .Select(type => _categories.Categorize(ItemKind.Equipment, type))
                    .Distinct()
                    .OrderBy(category => category)
                    .ToArray();
                var expected = slot == EquipmentSlotKind.OffHand ? new[] { ItemCategory.Weapons, ItemCategory.Armor } : null;
                if (expected != null)
                {
                    Assert.That(held, Is.EqualTo(expected), slot.ToString());
                }
                else
                {
                    Assert.That(held, Has.Length.EqualTo(1), slot.ToString());
                }
            }
        }

        [Test]
        public void ShippedItems_InTheirCategories()
        {
            var expected = new Dictionary<string, ItemCategory>
            {
                ["iron_sword"] = ItemCategory.Weapons,
                ["great_axe"] = ItemCategory.Weapons,
                ["wooden_shield"] = ItemCategory.Armor,
                ["copper_ring"] = ItemCategory.Jewelry,
                ["heal_potion"] = ItemCategory.Consumables,
                ["weapon_scroll"] = ItemCategory.ScrollsAndBooks,
                ["rare_spellbook"] = ItemCategory.ScrollsAndBooks,
                ["coal"] = ItemCategory.Materials,
                ["wolf_pelt"] = ItemCategory.Materials,
                ["long_sword_blade"] = ItemCategory.Materials,
                ["rat_tail"] = ItemCategory.Other,
                ["wolf_tail"] = ItemCategory.Other,
            };

            foreach (var pair in expected)
            {
                Assert.That(_categories.Of(new ContentId(pair.Key)), Is.EqualTo(pair.Value), pair.Key);
            }

            foreach (var id in _assets.ItemIds)
            {
                Assert.That(_categories.Of(id), Is.Not.EqualTo(ItemCategory.All), $"{id}: every shipped item has a category");
            }
        }

        [Test]
        public void Of_UnknownItem_All_ShownOnlyUnderAll()
        {
            var unknown = new ContentId("no_such_item");

            Assert.That(_categories.Of(unknown), Is.EqualTo(ItemCategory.All));
            foreach (var filter in _categories.Row)
            {
                Assert.That(_categories.Shows(filter, unknown), Is.EqualTo(filter == ItemCategory.All), filter.ToString());
            }

            var sword = new ContentId("iron_sword");
            Assert.That(_categories.Shows(ItemCategory.All, sword), Is.True, "All shows everything");
            Assert.That(_categories.Shows(ItemCategory.Weapons, sword), Is.True);
            Assert.That(_categories.Shows(ItemCategory.Armor, sword), Is.False);
        }

        /// <summary>Decision 22: All shows an item without a lookup, so a fresh map is not even filled (the fill allocates).</summary>
        [Test]
        public void Shows_All_LooksNothingUp()
        {
            var sword = new ContentId("iron_sword");

            Assert.That(() => { _categories.Shows(ItemCategory.All, sword); }, Is.Not.AllocatingGCMemory(), "no fill on All");
            Assert.That(() => { _categories.Shows(ItemCategory.Weapons, sword); }, Is.AllocatingGCMemory(), "the first lookup fills the map");
        }

        /// <summary>Decision 24: a name contains the search, case ignored; no search finds everything, without a name read.</summary>
        [Test]
        public void IsFound_NameContainsSearch_CaseIgnored()
        {
            var sword = new ContentId("iron_sword");

            Assert.That(_categories.IsFound(sword, ""), Is.True, "no search");
            Assert.That(_categories.IsFound(sword, "SWO"), Is.True);
            Assert.That(_categories.IsFound(sword, "axe"), Is.False);
            Assert.That(_categories.IsFound(new ContentId("no_such_item"), ""), Is.True);
        }

        /// <summary>Decision 22: the map is filled at the first call; later lookups allocate nothing.</summary>
        [Test]
        public void Of_AfterWarmUp_NoAllocation()
        {
            var sword = new ContentId("iron_sword");
            var tail = new ContentId("rat_tail");
            var unknown = new ContentId("no_such_item");
            _categories.Of(sword);

            Assert.That(() =>
            {
                _categories.Of(sword);
                _categories.Of(tail);
                _categories.Of(unknown);
            }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>Decision 22: the map is filled once, even when the content has no items; later lookups allocate nothing.</summary>
        [Test]
        public void Of_EmptyContent_FilledOnce_NoAllocationAfter()
        {
            var empty = UnityEngine.ScriptableObject.CreateInstance<ContentCatalog>();
            try
            {
                var categories = new ItemCategories(new ContentAssetIndex(empty));
                var sword = new ContentId("iron_sword");
                Assert.That(categories.Of(sword), Is.EqualTo(ItemCategory.All));

                Assert.That(() => { categories.Of(sword); }, Is.Not.AllocatingGCMemory(), "no second fill");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(empty);
            }
        }

        [Test]
        public void Row_AllFirst_EveryCategoryOnce_SameListEachCall()
        {
            var row = _categories.Row;

            Assert.That(row, Is.EqualTo(new[]
            {
                ItemCategory.All, ItemCategory.Weapons, ItemCategory.Armor, ItemCategory.Jewelry, ItemCategory.Consumables,
                ItemCategory.ScrollsAndBooks, ItemCategory.Materials, ItemCategory.Other,
            }));
            Assert.That(row, Is.EquivalentTo(Enum.GetValues(typeof(ItemCategory)).Cast<ItemCategory>()), "every category once");
            Assert.That(_categories.Row, Is.SameAs(row), "made once");
        }
    }
}
