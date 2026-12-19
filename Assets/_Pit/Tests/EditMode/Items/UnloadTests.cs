using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    public sealed class UnloadTests
    {
        [Test]
        public void Lock_SetsAndClears()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 2, "rat_tail", 4);

            sim.SetItemLock(sim.InventoryOf(hero), 2, true);
            Assert.That(Get(sim, sim.InventoryOf(hero), 2).IsLocked, Is.True);

            sim.SetItemLock(sim.InventoryOf(hero), 2, false);
            Assert.That(Get(sim, sim.InventoryOf(hero), 2).IsLocked, Is.False);
            Assert.That(Get(sim, sim.InventoryOf(hero), 2).Count, Is.EqualTo(4));
            Assert.That(Rejections(sim), Is.EqualTo(0));
        }

        [Test]
        public void Lock_SlotHoldsAnotherItem_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 2, "rat_tail", 4);

            var request = new SetItemLockRequest { Container = sim.InventoryOf(hero), Slot = 2, ItemId = new ContentId("leather_cap"), IsLocked = true };
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), request);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(1));
            Assert.That(Get(sim, sim.InventoryOf(hero), 2).IsLocked, Is.False);
        }

        [Test]
        public void Lock_StashSlot()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "rat_tail", 4);

            sim.SetItemLock(sim.InventoryOf(sim.Stash), 0, true);

            Assert.That(Get(sim, sim.InventoryOf(sim.Stash), 0).IsLocked, Is.True);
        }

        [Test]
        public void Lock_InLocation_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 4);
            sim.SendGroup(sim.CreateGroup(hero), "arena");

            sim.SetItemLock(sim.InventoryOf(hero), 0, true);

            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsLocked, Is.True);
        }

        /// <summary>A lock moves nothing and decides what Unload leaves, so a dead member's slots still lock and unlock.</summary>
        [Test]
        public void Lock_DeadMember_Allowed()
        {
            using var sim = new SimTestWorld();
            var dead = sim.CreateDeadMember();
            sim.Put(sim.InventoryOf(dead), 0, "rat_tail", 4);

            sim.SetItemLock(sim.InventoryOf(dead), 0, true);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Get(sim, sim.InventoryOf(dead), 0).IsLocked, Is.True);

            sim.SetItemLock(sim.InventoryOf(dead), 0, false);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Get(sim, sim.InventoryOf(dead), 0).IsLocked, Is.False);
            AssertSlot(sim, sim.InventoryOf(dead), 0, "rat_tail", 4);
        }

        /// <summary>A worn item locks and unlocks as a bag item does (Yura, 2026-12-12).</summary>
        [Test]
        public void Lock_WornItem_SetsAndClears()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);

            sim.SetItemLock(sim.EquipmentOf(hero), 0, true);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsLocked, Is.True);

            sim.SetItemLock(sim.EquipmentOf(hero), 0, false);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsLocked, Is.False);
            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
        }

        [Test]
        public void Lock_WornSlotHoldsAnotherItem_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);

            var request = new SetItemLockRequest { Container = sim.EquipmentOf(hero), Slot = 0, ItemId = new ContentId("iron_sword"), IsLocked = true };
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), request);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The slot no longer holds that item."));
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsLocked, Is.False);
        }

        /// <summary>
        /// A lock and a taking off of the same worn item in one tick: moves are applied first (SetItemLockSystem runs after
        /// ItemCommandSystem), so the lock finds the slot empty and is refused; the item is in the bag, unlocked.
        /// </summary>
        [Test]
        public void Lock_WornItem_UnequippedSameTick_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            var sword = new ContentId("rusty_sword");
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SetItemLockRequest { Container = sim.EquipmentOf(hero), Slot = 0, ItemId = sword, IsLocked = true });
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new MoveItemRequest { From = sim.EquipmentOf(hero), FromSlot = 0, ItemId = sword, To = sim.InventoryOf(hero), ToSlot = -1 });

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Only a filled slot can be locked or unlocked."));
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsLocked, Is.False);
        }

        [Test]
        public void Lock_EmptySlot_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);

            sim.SetItemLock(sim.InventoryOf(hero), 5, true);
            Assert.That(Rejections(sim), Is.EqualTo(1), "empty slot");
            sim.SetItemLock(sim.EquipmentOf(hero), 2, true);
            Assert.That(Rejections(sim), Is.EqualTo(1), "empty equipment slot");
            sim.SetItemLock(sim.EquipmentOf(hero), 99, true);
            Assert.That(Rejections(sim), Is.EqualTo(1), "equipment out of range");
            sim.SetItemLock(sim.InventoryOf(hero), 20, true);
            Assert.That(Rejections(sim), Is.EqualTo(1), "out of range");

            sim.SetItemLock(sim.InventoryOf(Entity.Null), 0, true);
            Assert.That(Rejections(sim), Is.EqualTo(1), "missing container");

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
        }

        [Test]
        public void Unload_MovesUnlockedOnly()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            sim.Put(sim.InventoryOf(hero), 1, "rusty_sword", 1, isLocked: true);
            sim.Put(sim.InventoryOf(hero), 3, "leather_cap", 1);
            sim.Give(sim.Stash, "rat_tail", 10);

            sim.Unload(hero);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 15);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "leather_cap", 1);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(2));
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 1).IsLocked, Is.True);
            for (int slot = 0; slot < sim.EntityManager.GetBuffer<InventorySlot>(hero).Length; slot++)
            {
                if (slot != 1)
                {
                    Assert.That(Get(sim, sim.InventoryOf(hero), slot).IsEmpty, Is.True, $"slot {slot}");
                }
            }
        }

        [Test]
        public void Unload_InLocation_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");

            sim.Unload(hero);

            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
        }

        /// <summary>A dead character takes no item orders, but its unlocked items still unload to the stash from anywhere.</summary>
        [Test]
        public void Unload_DeadMember_Works()
        {
            using var sim = new SimTestWorld();
            var dead = sim.CreateDeadMember();
            sim.Put(sim.InventoryOf(dead), 0, "rat_tail", 5);
            sim.Put(sim.InventoryOf(dead), 1, "leather_cap", 1, isLocked: true);

            sim.Unload(dead);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);
            Assert.That(Get(sim, sim.InventoryOf(dead), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(dead), 1, "leather_cap", 1);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(dead), Is.True, "still dead");
        }

        [Test]
        public void Unload_KeepsEquipment()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);

            sim.Unload(hero);

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(15));
        }

        [Test]
        public void Unload_KeepsInstances()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var marker = sim.EntityManager.CreateEntity();
            sim.Put(sim.InventoryOf(hero), 4, "iron_sword", 1, instance: marker);
            sim.Give(sim.Stash, "leather_cap", 1);

            sim.Unload(hero);

            Assert.That(Get(sim, sim.InventoryOf(sim.Stash), 1).Instance, Is.EqualTo(marker));
            Assert.That(Get(sim, sim.InventoryOf(hero), 4).IsEmpty, Is.True);
        }

        [Test]
        public void Unload_InstanceFillsStashHole()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var marker = sim.EntityManager.CreateEntity();
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1, instance: marker);
            sim.Give(sim.Stash, "leather_cap", 1);
            sim.Give(sim.Stash, "leather_cap", 1);
            sim.CreateItemContainers().Set(sim.InventoryOf(sim.Stash), 0, default);

            sim.Unload(hero);

            Assert.That(Get(sim, sim.InventoryOf(sim.Stash), 0).Instance, Is.EqualTo(marker));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "leather_cap", 1);
        }

        [Test]
        public void Unload_TwoCharacters_StashInPersistentIdOrder()
        {
            using var sim = new SimTestWorld();
            var first = sim.Hire("a", "warrior");
            var second = sim.Hire("b", "warrior");
            sim.Put(sim.InventoryOf(first), 0, "leather_cap", 1);
            sim.Put(sim.InventoryOf(second), 0, "rusty_sword", 1);
            Assert.That(sim.EntityManager.GetComponentData<PersistentId>(first).Value, Is.LessThan(sim.EntityManager.GetComponentData<PersistentId>(second).Value));

            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new UnloadInventoryRequest { Character = second });
            sim.Unload(first);

            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "leather_cap", 1);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "rusty_sword", 1);
        }

        [Test]
        public void Unload_UnknownItem_StaysInInventory()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "no_such_item", 2);

            sim.Unload(hero);

            AssertSlot(sim, sim.InventoryOf(hero), 0, "no_such_item", 2);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Unload_NonCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "rat_tail", 3);

            sim.Unload(sim.Stash);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 3);
        }

        /// <summary>Slot by slot as many as fit: the tails top up and fill the last free slot, the rest of them and the cap stay.</summary>
        [Test]
        public void Unload_PartFits_RestStaysInItsSlots()
        {
            using var sim = new SimTestWorld(ticks: 1, stashCapacity: 2);
            var hero = sim.Hire("a", "warrior");
            var bag = sim.InventoryOf(hero);
            var stash = sim.InventoryOf(sim.Stash);
            sim.Put(stash, 0, "rat_tail", 995);
            sim.Put(bag, 1, "rat_tail", 999);
            sim.Put(bag, 3, "leather_cap", 1);
            sim.Put(bag, 4, "rat_tail", 10);

            sim.Unload(hero);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, stash, 0, "rat_tail", 999);
            AssertSlot(sim, stash, 1, "rat_tail", 999);
            Assert.That(Get(sim, bag, 1).IsEmpty, Is.True);
            AssertSlot(sim, bag, 3, "leather_cap", 1);
            AssertSlot(sim, bag, 4, "rat_tail", 6);
        }

        [Test]
        public void Unload_FullStash_NothingFits_Refused()
        {
            using var sim = FullStash(out var hero);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            sim.Put(sim.InventoryOf(hero), 1, "iron_sword", 1, instance: sim.EntityManager.CreateEntity());
            var before = new Belongings(sim);

            sim.Unload(hero);

            before.AssertRefused("The stash is full.");
        }

        /// <summary>Nothing to unload is no refusal, as with room in the stash.</summary>
        [Test]
        public void Unload_FullStash_OnlyLockedItems_NotRefused()
        {
            using var sim = FullStash(out var hero);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5, isLocked: true);
            var before = new Belongings(sim);

            sim.Unload(hero);

            Assert.That(Rejections(sim), Is.Zero);
            before.AssertUnchanged();
        }

        [Test]
        public void Unload_TwoInOneTick_SecondFindsStashFull()
        {
            using var sim = new SimTestWorld(ticks: 1, stashCapacity: 1);
            var first = sim.Hire("a", "warrior");
            var second = sim.Hire("b", "warrior");
            sim.Put(sim.InventoryOf(first), 0, "leather_cap", 1);
            sim.Put(sim.InventoryOf(second), 0, "rusty_sword", 1);
            sim.Queue(new UnloadInventoryRequest { Character = second });

            sim.Unload(first);

            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is full."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "leather_cap", 1);
            AssertSlot(sim, sim.InventoryOf(second), 0, "rusty_sword", 1);
        }

        /// <summary>Only locked and unknown items: nothing goes, so neither change version moves.</summary>
        [Test]
        public void Unload_NothingToUnload_StashVersionUnchanged()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5, isLocked: true);
            sim.Put(sim.InventoryOf(hero), 1, "no_such_item", 2);

            AssertVersionsKept(sim, hero);

            Assert.That(Rejections(sim), Is.Zero);
        }

        [Test]
        public void Unload_StashFull_StashVersionUnchanged()
        {
            using var sim = FullStash(out var hero);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            sim.Put(sim.InventoryOf(hero), 1, "iron_sword", 1, instance: sim.EntityManager.CreateEntity());

            AssertVersionsKept(sim, hero);

            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is full."));
        }

        /// <summary>Unloads the hero in one tick and checks that the stash's and its bag's slots were only read.</summary>
        private void AssertVersionsKept(SimTestWorld sim, Entity hero)
        {
            sim.Queue(new UnloadInventoryRequest { Character = hero });
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);
            uint bag = sim.ChangeVersionOf<InventorySlot>(hero);

            sim.Tick();

            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(bag), "the bag");
        }

        private SimTestWorld FullStash(out Entity hero)
        {
            var sim = new SimTestWorld(ticks: 1, stashCapacity: 1);
            try
            {
                hero = sim.Hire("a", "warrior");
                sim.Put(sim.InventoryOf(sim.Stash), 0, "leather_cap", 1);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private ItemStack Get(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            return sim.CreateItemContainers().Get(container, slot);
        }

        private void AssertSlot(SimTestWorld sim, ItemContainerRef container, int slot, string itemKey, int count)
        {
            var stack = Get(sim, container, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(count), $"count in slot {slot}");
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
