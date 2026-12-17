using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.Tests.UI
{
    /// <summary>
    /// A pick list (the shop's tabs, the forge's Dismantle tab): lines merged by key, or split by a stack size as the slots they will take (the Buy
    /// list, [Yura, 2026-12-13]), a capacity in lines, and a version that changes with every edit.
    /// </summary>
    public sealed class PickListTests
    {
        private readonly SlotItem _tail = new SlotItem(new ContentId("rat_tail"), 7, Entity.Null, 0, false);
        private readonly SlotItem _sword = new SlotItem(new ContentId("iron_sword"), 1, Entity.Null, 0, false);

        [Test]
        public void Add_SameKey_MergesIntoOneLine()
        {
            var list = new PickList(4);

            Assert.That(list.Add(3, _tail, 1, 4), Is.EqualTo(PickAdd.Added));
            Assert.That(list.Add(3, _tail, 5, 4), Is.EqualTo(PickAdd.Added));

            Assert.That(list.Lines, Has.Count.EqualTo(1));
            Assert.That(list.Lines[0].Key, Is.EqualTo(3UL));
            Assert.That(list.Lines[0].Count, Is.EqualTo(6));
            Assert.That(list.Lines[0].Price, Is.EqualTo(4L));
            Assert.That(list.Lines[0].Seen, Is.EqualTo(_tail));
        }

        [Test]
        public void Add_NewKeyWhenFull_Full_ListedLineStillGrows()
        {
            var list = new PickList(2);
            list.Add(1, _tail, 1, 4);
            list.Add(2, _sword, 1, 1500);

            Assert.That(list.Add(5, _sword, 1, 1500), Is.EqualTo(PickAdd.Full));
            Assert.That(list.Add(1, _tail, 2, 4), Is.EqualTo(PickAdd.Added), "a line already listed");
            Assert.That(list.Add(1, _tail, 0, 4), Is.EqualTo(PickAdd.Nothing), "no unit");

            Assert.That(list.Lines.Select(line => (line.Key, line.Count)), Is.EqualTo(new[] { (1UL, 3), (2UL, 1) }));
        }

        [Test]
        public void Take_One_ThenAll_LineGoes()
        {
            var list = new PickList(4);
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
            var list = new PickList(4);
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
            Assert.That(list.Add(9, _tail, 0, 4), Is.EqualTo(PickAdd.Nothing));
            Assert.That(list.Version, Is.EqualTo(version), "nothing added, nothing changed");
        }

        [Test]
        public void Clear_Empties()
        {
            var list = new PickList(4);
            list.Add(1, _tail, 2, 4);
            list.Add(2, _sword, 1, 1500);

            list.Clear();

            Assert.That(list.Lines, Is.Empty);
            Assert.That(list.CountOf(1), Is.EqualTo(0));
            Assert.That(list.Add(2, _sword, 1, 1500), Is.EqualTo(PickAdd.Added));
            Assert.That(list.Lines.Single().Count, Is.EqualTo(1), "a new line, not the old one grown");
        }

        /// <summary>[Yura, 2026-12-13]: an item that doesn't stack takes a line per unit.</summary>
        [Test]
        public void BuyList_UnstackableTakesASlotPerUnit()
        {
            var list = new PickList(4);

            Assert.That(list.Add(3, _sword, 1, 1500, 1), Is.EqualTo(PickAdd.Added));
            Assert.That(list.Add(3, _sword, 1, 1500, 1), Is.EqualTo(PickAdd.Added));

            Assert.That(list.Lines.Select(line => (line.Key, line.Count)), Is.EqualTo(new[] { (3UL, 1), (3UL, 1) }));
            Assert.That(list.CountOf(3), Is.EqualTo(2), "the sum over the key's lines");
            Assert.That(list.Lines.Select(line => line.Seen), Has.All.EqualTo(_sword));
        }

        /// <summary>[Yura, 2026-12-13]: a stackable item fills its last line up to its stack size, then starts a new one.</summary>
        [Test]
        public void BuyList_StackableSplitsAtMaxStack()
        {
            var list = new PickList(5);

            list.Add(5, _tail, 25, 4, 20);
            Assert.That(list.Lines.Select(line => line.Count), Is.EqualTo(new[] { 20, 5 }));
            list.Add(5, _tail, 20, 4, 20);
            Assert.That(list.Lines.Select(line => line.Count), Is.EqualTo(new[] { 20, 20, 5 }), "the last line filled, the rest spilled");
            Assert.That(list.CountOf(5), Is.EqualTo(45));
        }

        [Test]
        public void BuyList_TakeFromOneLine_NextUnitGoesToTheKeysLastLine()
        {
            var list = new PickList(5);
            list.Add(5, _tail, 20, 4, 20);
            list.Add(3, _sword, 1, 1500, 1);
            list.Add(5, _tail, 3, 4, 20);

            list.Take(0, 1);
            Assert.That(list.Lines.Select(line => (line.Key, line.Count)), Is.EqualTo(new[] { (5UL, 19), (3UL, 1), (5UL, 3) }), "only that line");
            list.Add(5, _tail, 1, 4, 20);
            Assert.That(list.Lines.Select(line => (line.Key, line.Count)), Is.EqualTo(new[] { (5UL, 19), (3UL, 1), (5UL, 4) }));

            list.Drop(2);
            Assert.That(list.CountOf(5), Is.EqualTo(19));
            list.Add(5, _tail, 2, 4, 20);
            Assert.That(list.Lines.Select(line => (line.Key, line.Count)), Is.EqualTo(new[] { (5UL, 20), (3UL, 1), (5UL, 1) }), "the key's last line is the first again");
            list.Drop(0);
            list.Drop(1);
            Assert.That(list.CountOf(5), Is.EqualTo(0));
            Assert.That(list.Lines.Select(line => line.Key), Is.EqualTo(new[] { 3UL }));
        }

        /// <summary>The capacity counts lines; a pick needing a line past it is refused whole.</summary>
        [Test]
        public void Full_WhenSlotsRunOut()
        {
            var list = new PickList(3);
            list.Add(3, _sword, 1, 1500, 1);
            list.Add(5, _tail, 25, 4, 20);
            uint version = list.Version;

            Assert.That(list.Add(3, _sword, 1, 1500, 1), Is.EqualTo(PickAdd.Full), "a new line for an unstackable");
            Assert.That(list.Add(5, _tail, 20, 4, 20), Is.EqualTo(PickAdd.Full), "15 fit, 5 would need a line");
            Assert.That(list.Lines.Select(line => line.Count), Is.EqualTo(new[] { 1, 20, 5 }), "nothing half-added");
            Assert.That(list.Version, Is.EqualTo(version));

            Assert.That(list.Add(5, _tail, 15, 4, 20), Is.EqualTo(PickAdd.Added), "the last line still fills");
            Assert.That(list.Lines.Select(line => line.Count), Is.EqualTo(new[] { 1, 20, 20 }));
            Assert.That(list.IsFull, Is.True);
        }

        /// <summary>Decision 27: the line a pick changed, the key's last; a Buy spill's last new line; none after a return or a clear.</summary>
        [Test]
        public void Touched_IsTheKeysLastLine_AfterAdd_MinusOneAfterTakeDropClear()
        {
            var list = new PickList(10);
            Assert.That(list.Touched, Is.EqualTo(-1), "nothing yet");

            list.Add(3, _sword, 1, 1500);
            list.Add(5, _tail, 1, 4);
            Assert.That(list.Touched, Is.EqualTo(1), "a new line");
            list.Add(3, _sword, 1, 1500);
            Assert.That(list.Touched, Is.EqualTo(0), "a unit joined a listed line");
            list.Add(7, _tail, 45, 4, 20);
            Assert.That(list.Touched, Is.EqualTo(4), "a stack spilled into three lines: the last");
            list.Add(7, _tail, 10, 4, 20);
            Assert.That(list.Touched, Is.EqualTo(4), "the key's last line filled up");
            Assert.That(list.Add(7, _tail, 200, 4, 20), Is.EqualTo(PickAdd.Full));
            Assert.That(list.Touched, Is.EqualTo(4), "a refused add changes nothing");

            list.Take(4, 1);
            Assert.That(list.Touched, Is.EqualTo(-1), "taken back");
            list.Add(3, _sword, 1, 1500);
            list.Drop(0);
            Assert.That(list.Touched, Is.EqualTo(-1), "dropped");
            list.Add(3, _sword, 1, 1500);
            list.Clear();
            Assert.That(list.Touched, Is.EqualTo(-1), "cleared");
        }

        /// <summary>Decision 25: a list of the shipped capacity takes 100 lines, then says full.</summary>
        [Test]
        public void Add_UpToCapacity100_ThenFull()
        {
            var list = new PickList(100);
            for (int i = 0; i < 100; i++)
            {
                Assert.That(list.Add((ulong)i + 1, _sword, 1, 1500), Is.EqualTo(PickAdd.Added), $"line {i}");
            }

            Assert.That(list.IsFull, Is.True);
            Assert.That(list.Add(500, _sword, 1, 1500), Is.EqualTo(PickAdd.Full));
            Assert.That(list.Add(100, _sword, 1, 1500), Is.EqualTo(PickAdd.Added), "a listed line still grows");
            Assert.That(list.Lines, Has.Count.EqualTo(100));
            Assert.That(list.Touched, Is.EqualTo(99));
        }

        /// <summary>Decision 25 (question (b)): Buyback's list takes BuybackCapacity, at most the room it was made with; a smaller one cuts lines from the end.</summary>
        [Test]
        public void SetCapacity_ClampedToItsRoom_CutsLinesFromTheEnd_SameCapacityChangesNothing()
        {
            var list = new PickList(5);
            list.SetCapacity(9);
            Assert.That(list.Capacity, Is.EqualTo(5), "clamped to its room");
            for (int i = 0; i < 5; i++)
            {
                list.Add((ulong)i + 1, _sword, 1, 1500);
            }

            list.SetCapacity(3);
            Assert.That(list.Capacity, Is.EqualTo(3));
            Assert.That(list.Lines.Select(line => line.Key), Is.EqualTo(new[] { 1UL, 2UL, 3UL }), "cut from the end");
            Assert.That(list.CountOf(5), Is.EqualTo(0));
            Assert.That(list.IsFull, Is.True);
            uint version = list.Version;
            list.SetCapacity(3);
            Assert.That(list.Version, Is.EqualTo(version), "the same capacity again changes nothing");
            list.SetCapacity(5);
            Assert.That(list.Add(9, _sword, 1, 1500), Is.EqualTo(PickAdd.Added), "room again");
        }
    }
}
