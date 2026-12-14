using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Items
{
    /// <summary>The debug panel's give requests: a test tool that puts items into a character's inventory anywhere.</summary>
    public sealed class GiveItemTests
    {
        private const int BagSize = 20;

        [Test]
        public void GiveStackable_AddsToInventory_TopsUpExistingStack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 3, "rat_tail", 990);

            Give(sim, hero, "rat_tail", 20);

            Assert.That(Reasons(sim), Is.Empty);
            AssertSlot(sim, hero, 3, "rat_tail", 999);
            AssertSlot(sim, hero, 0, "rat_tail", 11);
        }

        [Test]
        public void GiveEquipment_IsFresh_NoInstance_OneStackPerSlot()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            int instances = sim.CountEntitiesWith<ItemInstance>();

            Give(sim, hero, "iron_sword", 3);

            Assert.That(Reasons(sim), Is.Empty);
            for (int slot = 0; slot < 3; slot++)
            {
                AssertSlot(sim, hero, slot, "iron_sword", 1);
                Assert.That(Get(sim, hero, slot).Instance, Is.EqualTo(Entity.Null), $"slot {slot}: a fresh item");
                Assert.That(Get(sim, hero, slot).IsLocked, Is.False);
            }

            Assert.That(Get(sim, hero, 3).IsEmpty, Is.True);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(instances), "no instance entity is made");
        }

        [Test]
        public void GiveStackable_FullInventory_TopsUpExistingStack_RejectionSaysHowMany()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Fill(sim, hero, "rusty_sword");
            sim.Put(sim.InventoryOf(hero), 5, "rat_tail", 995);

            Give(sim, hero, "rat_tail", 10);

            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The inventory is full: 4 of 10 added." }));
            AssertSlot(sim, hero, 5, "rat_tail", 999);
        }

        [Test]
        public void Give_ToPoolCharacter_NoUnit_Works()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(Entity.Null), "precondition: in the pool");

            Give(sim, hero, "heal_potion", 4);

            Assert.That(Reasons(sim), Is.Empty);
            AssertSlot(sim, hero, 0, "heal_potion", 4);
        }

        [Test]
        public void Give_InLocation_AndToDeadCharacter_Works()
        {
            using var sim = new SimTestWorld();
            var dead = sim.CreateDeadMember();
            var living = sim.FindCharacter("b");

            sim.Queue(new GiveItemRequest { Character = living, ItemId = new ContentId("rat_tail"), Count = 2 });
            sim.Queue(new GiveItemRequest { Character = dead, ItemId = new ContentId("leather_cap"), Count = 1 });
            sim.Tick();

            Assert.That(Reasons(sim), Is.Empty);
            AssertSlot(sim, living, 0, "rat_tail", 2);
            AssertSlot(sim, dead, 0, "leather_cap", 1);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "still dead");
        }

        [Test]
        public void Give_MoreThanFits_AddsWhatFits_RejectionSaysHowMany()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            Give(sim, hero, "iron_sword", BagSize + 5);

            Assert.That(Reasons(sim), Is.EqualTo(new[] { $"The inventory is full: {BagSize} of {BagSize + 5} added." }));
            for (int slot = 0; slot < BagSize; slot++)
            {
                AssertSlot(sim, hero, slot, "iron_sword", 1);
            }
        }

        [Test]
        public void Give_FullInventory_Rejected_NothingChanges()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Fill(sim, hero, "rusty_sword");

            Give(sim, hero, "leather_cap", 1);

            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The inventory is full." }));
            for (int slot = 0; slot < BagSize; slot++)
            {
                AssertSlot(sim, hero, slot, "rusty_sword", 1);
            }
        }

        [Test]
        public void Give_UnknownItem_ZeroCount_MissingCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            Give(sim, hero, "no_such_item", 1);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The item doesn't exist." }), "unknown item");

            Give(sim, hero, "rat_tail", 0);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Invalid item count." }), "zero count");

            Give(sim, hero, "rat_tail", -2);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Invalid item count." }), "negative count");

            Give(sim, Entity.Null, "rat_tail", 1);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The character doesn't exist." }), "no character");

            Give(sim, sim.Stash, "rat_tail", 1);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The character doesn't exist." }), "the stash is not a character");

            Assert.That(Get(sim, hero, 0).IsEmpty, Is.True, "nothing given");
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0), "nothing in the stash");
            Assert.That(sim.CountEntitiesWith<GiveItemRequest>(), Is.EqualTo(0), "every request is used up");
        }

        /// <summary>
        /// One free slot, two gives of one item in one tick: the smaller count goes first whatever order they were sent in,
        /// so the bigger one is cut to what is left.
        /// </summary>
        [Test]
        public void TwoGivesOneTick_OrderedByContent_NotCreationOrder()
        {
            Assert.That(GiveTwoInOneTick(960, 950), Is.EqualTo(new[] { "The inventory is full: 49 of 960 added." }), "sent bigger first");
            Assert.That(GiveTwoInOneTick(950, 960), Is.EqualTo(new[] { "The inventory is full: 49 of 960 added." }), "sent smaller first");
        }

        private string[] GiveTwoInOneTick(int first, int second)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Fill(sim, hero, "rusty_sword");
            sim.CreateItemContainers().Set(sim.InventoryOf(hero), BagSize - 1, default);

            sim.Queue(new GiveItemRequest { Character = hero, ItemId = new ContentId("rat_tail"), Count = first });
            sim.Queue(new GiveItemRequest { Character = hero, ItemId = new ContentId("rat_tail"), Count = second });
            sim.Tick();

            AssertSlot(sim, hero, BagSize - 1, "rat_tail", 999);
            return Reasons(sim);
        }

        private void Give(SimTestWorld sim, Entity character, string itemKey, int count)
        {
            sim.Queue(new GiveItemRequest { Character = character, ItemId = new ContentId(itemKey), Count = count });
            sim.Tick();
        }

        /// <summary>Puts one of the item into every bag slot.</summary>
        private void Fill(SimTestWorld sim, Entity character, string itemKey)
        {
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(character).Length, Is.EqualTo(BagSize), "precondition: the bag's size");
            for (int slot = 0; slot < BagSize; slot++)
            {
                sim.Put(sim.InventoryOf(character), slot, itemKey, 1);
            }
        }

        private ItemStack Get(SimTestWorld sim, Entity character, int slot)
        {
            return sim.CreateItemContainers().Get(sim.InventoryOf(character), slot);
        }

        private void AssertSlot(SimTestWorld sim, Entity character, int slot, string itemKey, int count)
        {
            var stack = Get(sim, character, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(count), $"count in slot {slot}");
        }

        /// <summary>The reasons of this tick's rejections.</summary>
        private string[] Reasons(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }
    }
}
