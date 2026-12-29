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

        /// <summary>What arrives locked locks the stack it tops up; without a stack it takes a slot of its own.</summary>
        [Test]
        public void TryAddLocked_LocksTheStackItTopsUp()
        {
            var inv = Inventory(3);
            inv.TryAdd(Tail, 998);

            Assert.That(inv.TryAddLocked(Tail, 5), Is.EqualTo(5));
            Assert.That(inv.TryAddLocked(Sword, 2), Is.EqualTo(1), "one slot left");

            Assert.That((Slot(0).Count, Slot(0).IsLocked), Is.EqualTo((999, true)));
            Assert.That((Slot(1).Count, Slot(1).IsLocked), Is.EqualTo((4, true)));
            Assert.That((Slot(2).ItemId, Slot(2).IsLocked), Is.EqualTo((Sword, true)));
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

        /// <summary>The capacity counts filled slots, not the buffer's length.</summary>
        [Test]
        public void Growing_HolesAreRoom()
        {
            var inv = Growing(4, 1, 0, 0, 0, 1, 1);

            Assert.That(inv.CalculateCapacity(Sword), Is.EqualTo(1), "3 of 4 filled, 6 slots long");
            Assert.That(inv.TryAdd(Sword, 2), Is.EqualTo(1));
            Assert.That(Slot(1).ItemId, Is.EqualTo(Sword), "the first hole");
            Assert.That(Slot(2).IsEmpty, Is.True);
            Assert.That(Length, Is.EqualTo(6));
        }

        [Test]
        public void Growing_AppendsUpToCapacity()
        {
            var inv = Growing(3, 1);

            Assert.That(inv.CalculateCapacity(Sword), Is.EqualTo(2));
            Assert.That(inv.TryAdd(Sword, 5), Is.EqualTo(2));
            Assert.That(Length, Is.EqualTo(3));
            Assert.That(inv.CanAcceptAny(Sword), Is.False);
        }

        [Test]
        public void Growing_Full_StackStillTopsUp()
        {
            var inv = Growing(2, 990, 999);

            Assert.That(inv.CalculateCapacity(Tail), Is.EqualTo(9));
            Assert.That(inv.TryAdd(Tail, 20), Is.EqualTo(9));
            Assert.That(Slot(0).Count, Is.EqualTo(999));
            Assert.That(Length, Is.EqualTo(2));
        }

        [Test]
        public void Growing_Full_PlacesNoInstance()
        {
            var inv = Growing(2, 1, 0, 1);

            Assert.That(inv.TryPlace(new ItemStack { ItemId = Sword, Count = 1, Instance = _owner }), Is.False);
            Assert.That(Slot(1).IsEmpty, Is.True, "the hole is no room");
            Assert.That(Length, Is.EqualTo(3));
        }

        /// <summary>Over its capacity its limit is what it held when the editor was made: it never grows, but takes as many slots as were freed.</summary>
        [Test]
        public void Growing_OverCapacity_TakesOnlyWhatWasFreed()
        {
            var inv = Growing(2, 999, 999, 999, 5);
            Assert.That(inv.CalculateCapacity(Sword), Is.Zero);
            Assert.That(inv.TryAdd(Sword, 1), Is.Zero);

            Assert.That(inv.TryRemove(Tail, 5), Is.EqualTo(5));

            Assert.That(inv.TryAdd(Sword, 3), Is.EqualTo(1));
            Assert.That(Length, Is.EqualTo(4));
        }

        /// <summary>Slots about to be emptied count as room before they are.</summary>
        [Test]
        public void CalculateCapacity_FreedSlotsCount([Values(false, true)] bool isGrowing)
        {
            var inv = isGrowing ? Growing(2, 990, 999) : Inventory(2);
            if (!isGrowing)
            {
                inv.TryAdd(Tail, 990 + 999);
            }

            Assert.That(inv.CalculateCapacity(Tail, 2), Is.EqualTo(9 + (2 * 999)));
            Assert.That(inv.CalculateCapacity(Sword, 2), Is.EqualTo(2));
        }

        private int Length => _world.EntityManager.GetBuffer<InventorySlot>(_owner).Length;

        private InventoryEditor Inventory(int slotCount)
        {
            return new InventoryEditor(Slots(slotCount), _content);
        }

        /// <summary>A growing inventory of this capacity whose slots hold these counts of tails, 0 for an empty slot.</summary>
        private InventoryEditor Growing(int capacity, params int[] tails)
        {
            var slots = Slots(tails.Length);
            for (int i = 0; i < tails.Length; i++)
            {
                slots[i] = tails[i] > 0 ? new InventorySlot { ItemId = Tail, Count = tails[i] } : default;
            }

            return new InventoryEditor(slots, _content, capacity);
        }

        private DynamicBuffer<InventorySlot> Slots(int slotCount)
        {
            _owner = _world.EntityManager.CreateEntity();
            var slots = _world.EntityManager.AddBuffer<InventorySlot>(_owner);
            slots.Resize(slotCount, Unity.Collections.NativeArrayOptions.ClearMemory);
            return slots;
        }

        private InventorySlot Slot(int index)
        {
            return _world.EntityManager.GetBuffer<InventorySlot>(_owner)[index];
        }
    }
}
