using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Common;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.DevTools
{
    /// <summary>The Debug window's items (decision 78): the content's, by their display names, under the shop's tabs and search.</summary>
    public sealed class DevItemsTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public void Find_EveryItem_ByDisplayName_CaseIgnored()
        {
            var items = Make(("b_key", "apple", ItemKind.Resource), ("z_key", "Banana", ItemKind.Trophy), ("a_key", "cherry", ItemKind.Consumable), ("c_key", "Apple pie", ItemKind.Consumable));

            Assert.That(Find(items, ItemCategory.All, ""), Is.EqualTo(Ids("b_key", "c_key", "z_key", "a_key")));
        }

        /// <summary>Many items, as a sort that doesn't keep the order of equal names still keeps a short list's.</summary>
        [Test]
        public void Find_SameNames_InTheContentsOrder()
        {
            var listed = new (string Key, string Name, ItemKind Kind)[40];
            for (int i = 0; i < listed.Length; i++)
            {
                listed[i] = ($"item_{i}", i % 2 == 0 ? "Same" : "same", ItemKind.Resource);
            }

            Assert.That(Find(Make(listed), ItemCategory.All, ""), Is.EqualTo(Ids(Array.ConvertAll(listed, item => item.Key))));
        }

        [Test]
        public void Find_TabAndSearch_BothApply_OrderKept_ListFilledAnew()
        {
            var items = Make(("ore", "Iron ore", ItemKind.Resource), ("bar", "Iron bar", ItemKind.Part), ("tea", "Iron tea", ItemKind.Consumable), ("wood", "Wood", ItemKind.Resource));
            var found = new List<ContentId> { new ContentId("old") };

            items.Find(ItemCategory.Materials, "IRON", found);
            Assert.That(found, Is.EqualTo(Ids("bar", "ore")));
            items.Find(ItemCategory.Jewelry, "", found);
            Assert.That(found, Is.Empty);
        }

        /// <summary>Sorted once per content: a search reads the order made with it.</summary>
        [Test]
        public void Find_Warm_NoAllocation()
        {
            var assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            var items = new DevItems(assets, new ItemCategories(assets));
            var found = new List<ContentId>();
            items.Find(ItemCategory.All, "", found);
            Assert.That(found, Is.EquivalentTo(assets.ItemIds));
            TestDelegate find = () => items.Find(ItemCategory.Weapons, "sword", found);
            // The categories are made at the first lookup, and the delegate's own text at its first call.
            find();

            Assert.That(find, Is.Not.AllocatingGCMemory());
            Assert.That(found, Is.Not.Empty);
        }

        private DevItems Make(params (string Key, string Name, ItemKind Kind)[] listed)
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            _created.Add(catalog);
            foreach (var (key, name, kind) in listed)
            {
                var item = ScriptableObject.CreateInstance<ItemAsset>();
                _created.Add(item);
                item.name = key;
                item.DisplayName = name;
                item.Kind = kind;
                catalog.Assets.Add(item);
            }

            var assets = new ContentAssetIndex(catalog);
            return new DevItems(assets, new ItemCategories(assets));
        }

        private ContentId[] Find(DevItems items, ItemCategory category, string search)
        {
            var found = new List<ContentId>();
            items.Find(category, search, found);
            return found.ToArray();
        }

        private ContentId[] Ids(params string[] keys)
        {
            return Array.ConvertAll(keys, key => new ContentId(key));
        }
    }
}
