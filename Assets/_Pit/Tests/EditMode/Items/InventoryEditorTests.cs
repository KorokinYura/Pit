using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    public sealed class InventoryEditorTests
    {
        private static readonly ContentId Tail = new ContentId("rat_tail");
        private static readonly ContentId Sword = new ContentId("rusty_sword");

        private World _world = null!;
        private BlobAssetReference<ContentBlob> _content;
        private Entity _owner;

        [SetUp]
        public void CreateWorld()
        {
            _world = new World("InventoryTest");
            _content = new ContentBlobBuilder().Build(new TestContent().Create());
        }

        [TearDown]
        public void DisposeWorld()
        {
            _world.Dispose();
            _content.Dispose();
        }

        [Test]
        public void Resources_StackInOneSlot()
        {
            var inv = Inventory(3);
            inv.TryAdd(Tail, 5);
            inv.TryAdd(Tail, 7);
            Assert.That(Slot(0).Count, Is.EqualTo(12));
            Assert.That(Slot(1).IsEmpty, Is.True);
        }

        [Test]
        public void Equipment_OnePerSlot()
        {
            var inv = Inventory(3);
            Assert.That(inv.TryAdd(Sword, 2), Is.EqualTo(2));
            Assert.That(Slot(1).ItemId, Is.EqualTo(Sword));
        }

        [Test]
        public void Full_ReturnsPartial()
        {
            var inv = Inventory(1);
            Assert.That(inv.TryAdd(Sword, 2), Is.EqualTo(1));
        }

        [Test]
        public void Full_ButExistingStack_StillAccepts()
        {
            var inv = Inventory(1);
            inv.TryAdd(Tail, 1);
            Assert.That(inv.CanAcceptAny(Tail), Is.True);
            Assert.That(inv.CanAcceptAny(Sword), Is.False);
        }

        [Test]
        public void StackOverflow_SpillsToNextSlot()
        {
            var inv = Inventory(2);
            inv.TryAdd(Tail, 998);
            inv.TryAdd(Tail, 5);
            Assert.That(Slot(0).Count, Is.EqualTo(999));
            Assert.That(Slot(1).Count, Is.EqualTo(4));
        }

        [Test]
        public void CountOf_SumsStacks()
        {
            var inv = Inventory(2);
            inv.TryAdd(Tail, 998);
            inv.TryAdd(Tail, 5);
            Assert.That(inv.CountOf(Tail), Is.EqualTo(1003));
        }

        [Test]
        public void UnknownItem_AddsNothing()
        {
            var inv = Inventory(2);
            Assert.That(inv.TryAdd(new ContentId("nope"), 3), Is.EqualTo(0));
            Assert.That(inv.CanAcceptAny(new ContentId("nope")), Is.False);
            Assert.That(Slot(0).IsEmpty, Is.True);
        }

        private InventoryEditor Inventory(int slotCount)
        {
            _owner = _world.EntityManager.CreateEntity();
            var slots = _world.EntityManager.AddBuffer<InventorySlot>(_owner);
            slots.Resize(slotCount, Unity.Collections.NativeArrayOptions.ClearMemory);
            return new InventoryEditor(slots, _content);
        }

        private InventorySlot Slot(int index)
        {
            return _world.EntityManager.GetBuffer<InventorySlot>(_owner)[index];
        }
    }
}
