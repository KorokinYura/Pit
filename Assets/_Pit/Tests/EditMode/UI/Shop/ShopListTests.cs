using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.UI.Shop;
using Unity.Entities;

namespace Pit.Tests.UI.Shop
{
    /// <summary>A shop tab's list (decision 14): lines merged by key, a capacity, and a version that changes with every edit.</summary>
    public sealed class ShopListTests
    {
        private readonly SlotItem _tail = new SlotItem(new ContentId("rat_tail"), 7, Entity.Null, 0, false);
        private readonly SlotItem _sword = new SlotItem(new ContentId("iron_sword"), 1, Entity.Null, 0, false);

        [Test]
        public void Add_SameKey_MergesIntoOneLine()
        {
            var list = new ShopList(4);

            Assert.That(list.Add(3, _tail, 1, 4), Is.EqualTo(ListAdd.Added));
            Assert.That(list.Add(3, _tail, 5, 4), Is.EqualTo(ListAdd.Added));

            Assert.That(list.Lines, Has.Count.EqualTo(1));
            Assert.That(list.Lines[0].Key, Is.EqualTo(3UL));
            Assert.That(list.Lines[0].Count, Is.EqualTo(6));
            Assert.That(list.Lines[0].Price, Is.EqualTo(4L));
            Assert.That(list.Lines[0].Seen, Is.EqualTo(_tail));
        }

        [Test]
        public void Add_NewKeyWhenFull_Full_ListedLineStillGrows()
        {
            var list = new ShopList(2);
            list.Add(1, _tail, 1, 4);
            list.Add(2, _sword, 1, 1500);

            Assert.That(list.Add(5, _sword, 1, 1500), Is.EqualTo(ListAdd.Full));
            Assert.That(list.Add(1, _tail, 2, 4), Is.EqualTo(ListAdd.Added), "a line already listed");
            Assert.That(list.Add(1, _tail, 0, 4), Is.EqualTo(ListAdd.Nothing), "no unit");

            Assert.That(list.Lines.Select(line => (line.Key, line.Count)), Is.EqualTo(new[] { (1UL, 3), (2UL, 1) }));
        }

        /// <summary>The Sell list's capacity follows the rules at each read: a lower one keeps the lines listed.</summary>
        [Test]
        public void Capacity_Lowered_KeepsLines_RefusesNewOnes()
        {
            var list = new ShopList(3);
            list.Add(1, _tail, 1, 4);
            list.Add(2, _sword, 1, 1500);

            list.Capacity = 1;

            Assert.That(list.Lines, Has.Count.EqualTo(2), "kept");
            Assert.That(list.Add(3, _sword, 1, 1500), Is.EqualTo(ListAdd.Full));
            Assert.That(list.Add(2, _sword, 1, 1500), Is.EqualTo(ListAdd.Added), "a listed line still grows");
            list.Drop(1);
            list.Drop(0);
            Assert.That(list.Add(3, _sword, 1, 1500), Is.EqualTo(ListAdd.Added));
            Assert.That(list.Capacity, Is.EqualTo(1));
        }

        [Test]
        public void Take_One_ThenAll_LineGoes()
        {
            var list = new ShopList(4);
            list.Add(1, _sword, 1, 1500);
            list.Add(3, _tail, 2, 4);
            list.Add(7, _sword, 1, 1500);

            list.Take(1, 1);
            Assert.That(list.Lines.Select(line => (line.Key, line.Count)), Is.EqualTo(new[] { (1UL, 1), (3UL, 1), (7UL, 1) }));

            list.Take(1, 1);
            Assert.That(list.Lines.Select(line => line.Key), Is.EqualTo(new[] { 1UL, 7UL }), "the line goes at its count");
            Assert.That(list.CountOf(7), Is.EqualTo(1), "the lines after it found by key");
            Assert.That(list.CountOf(3), Is.EqualTo(0));
            list.Drop(0);
            Assert.That(list.Lines.Select(line => line.Key), Is.EqualTo(new[] { 7UL }));
            Assert.That(list.CountOf(7), Is.EqualTo(1));
        }

        [Test]
        public void CountOf_ListedUnits_VersionChangesOnEveryEdit()
        {
            var list = new ShopList(4);
            uint version = list.Version;

            list.Add(3, _tail, 2, 4);
            Assert.That(list.Version, Is.Not.EqualTo(version), "added");
            Assert.That(list.CountOf(3), Is.EqualTo(2));
            Assert.That(list.CountOf(4), Is.EqualTo(0));
            version = list.Version;
            list.Add(3, _tail, 1, 4);
            Assert.That(list.Version, Is.Not.EqualTo(version), "grown");
            Assert.That(list.CountOf(3), Is.EqualTo(3));
            version = list.Version;
            list.Take(0, 1);
            Assert.That(list.Version, Is.Not.EqualTo(version), "taken");
            version = list.Version;
            list.Drop(0);
            Assert.That(list.Version, Is.Not.EqualTo(version), "dropped");
            list.Add(3, _tail, 1, 4);
            version = list.Version;
            list.Clear();
            Assert.That(list.Version, Is.Not.EqualTo(version), "cleared");
            version = list.Version;
            Assert.That(list.Add(9, _tail, 0, 4), Is.EqualTo(ListAdd.Nothing));
            Assert.That(list.Version, Is.EqualTo(version), "nothing added, nothing changed");
        }

        [Test]
        public void Clear_Empties()
        {
            var list = new ShopList(4);
            list.Add(1, _tail, 2, 4);
            list.Add(2, _sword, 1, 1500);

            list.Clear();

            Assert.That(list.Lines, Is.Empty);
            Assert.That(list.CountOf(1), Is.EqualTo(0));
            Assert.That(list.Add(2, _sword, 1, 1500), Is.EqualTo(ListAdd.Added));
            Assert.That(list.Lines.Single().Count, Is.EqualTo(1), "a new line, not the old one grown");
        }
    }
}
