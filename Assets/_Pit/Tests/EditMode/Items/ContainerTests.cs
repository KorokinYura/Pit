using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Items
{
    public sealed class ContainerTests
    {
        private static readonly ContentId Tail = new ContentId("rat_tail");
        private static readonly ContentId Sword = new ContentId("rusty_sword");
        private static readonly ContentId Cap = new ContentId("leather_cap");

        [Test]
        public void Bootstrap_CreatesEmptyStash()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            Assert.That(sim.CountEntitiesWith<SharedStash>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
            sim.Tick();
            Assert.That(sim.CountEntitiesWith<SharedStash>(), Is.EqualTo(1));
        }

        [Test]
        public void Bootstrap_StashCapacityFromConfig()
        {
            using var sim = new SimTestWorld(ticks: 1, stashCapacity: 4);

            Assert.That(sim.GetSingleton<SharedStash>().Capacity, Is.EqualTo(4));
        }

        [Test]
        public void Stash_GrowsToItsCapacity()
        {
            using var sim = new SimTestWorld(ticks: 1, stashCapacity: 4);
            var stash = sim.InventoryOf(sim.Stash);
            Assert.That(sim.CreateItemContainers().IsStash(stash), Is.True);
            sim.Give(sim.Stash, "leather_cap", 3);
            Assert.That(sim.CreateItemContainers().SlotCount(stash), Is.EqualTo(4), "with the next free slot");
            Assert.That(sim.CreateItemContainers().GetInventory(stash, Content(sim)).CalculateCapacity(Cap), Is.EqualTo(1));

            sim.Give(sim.Stash, "leather_cap", 1);

            Assert.That(sim.CreateItemContainers().SlotCount(stash), Is.EqualTo(4), "no next free slot in a full stash");
            Assert.That(sim.CreateItemContainers().GetInventory(stash, Content(sim)).TryAdd(Cap, 1), Is.Zero);
        }

        /// <summary>A stash longer than its capacity has room while fewer slots are filled.</summary>
        [Test]
        public void Stash_LongerThanCapacityWithHoles_HasNextFreeSlot()
        {
            using var sim = new SimTestWorld(ticks: 1, stashCapacity: 3);
            var stash = sim.InventoryOf(sim.Stash);
            for (int slot = 0; slot < 5; slot++)
            {
                sim.Put(stash, slot, "leather_cap", 1);
            }

            Assert.That(sim.CreateItemContainers().SlotCount(stash), Is.EqualTo(5), "over the capacity");
            for (int slot = 0; slot < 3; slot++)
            {
                sim.CreateItemContainers().Set(stash, slot, default);
            }

            Assert.That(sim.CreateItemContainers().SlotCount(stash), Is.EqualTo(6));
            Assert.That(sim.CreateItemContainers().GetInventory(stash, Content(sim)).CalculateCapacity(Cap), Is.EqualTo(1));
        }

        [Test]
        public void Stash_SetAtNextFreeSlotAppends()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var containers = sim.CreateItemContainers();
            var stash = sim.InventoryOf(sim.Stash);

            containers.Set(stash, containers.SlotCount(stash) - 1, new ItemStack { ItemId = Tail, Count = 4 });

            Assert.That(containers.SlotCount(stash), Is.EqualTo(2));
            Assert.That(containers.Get(stash, 0).Count, Is.EqualTo(4));
            Assert.That(containers.Get(stash, 1).IsEmpty, Is.True);
        }

        [Test]
        public void Stash_RemovingTrailingItemTrims()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "leather_cap", 3);
            var containers = sim.CreateItemContainers();
            var stash = sim.InventoryOf(sim.Stash);

            containers.Set(stash, 2, default);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(2));

            containers.Set(stash, 0, default);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(2), "a hole keeps the filled slots in place");
            Assert.That(containers.Get(stash, 1).ItemId, Is.EqualTo(Cap));
        }

        [Test]
        public void Stash_TryRemoveTrims()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "rat_tail", 1050);
            var inventory = sim.CreateItemContainers().GetInventory(sim.InventoryOf(sim.Stash), Content(sim));

            Assert.That(inventory.TryRemove(Tail, 60), Is.EqualTo(60));

            var slots = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            Assert.That(slots.Length, Is.EqualTo(1));
            Assert.That(slots[0].Count, Is.EqualTo(990));
        }

        [Test]
        public void Capacity_CountsStacksAndEmptySlots()
        {
            using var sim = new SimTestWorld();
            var owner = CreateInventory(sim, 2);
            var inventory = Inventory(sim, owner);
            inventory.TryAdd(Tail, 998);

            Assert.That(inventory.CalculateCapacity(Tail), Is.EqualTo(1000));
            Assert.That(inventory.CalculateCapacity(Sword), Is.EqualTo(1));
            Assert.That(inventory.CalculateCapacity(new ContentId("nope")), Is.EqualTo(0));
        }

        [Test]
        public void TryRemove_TakesFromLastStackFirst()
        {
            using var sim = new SimTestWorld();
            var owner = CreateInventory(sim, 3);
            var inventory = Inventory(sim, owner);
            inventory.TryAdd(Tail, 1003);

            Assert.That(inventory.TryRemove(Tail, 10), Is.EqualTo(10));

            var slots = sim.EntityManager.GetBuffer<InventorySlot>(owner);
            Assert.That(slots[0].Count, Is.EqualTo(993));
            Assert.That(slots[1].IsEmpty, Is.True);
            Assert.That(slots[1].Count, Is.EqualTo(0));
        }

        [Test]
        public void TryRemove_MoreThanHeld_RemovesAll()
        {
            using var sim = new SimTestWorld();
            var owner = CreateInventory(sim, 2);
            var inventory = Inventory(sim, owner);
            inventory.TryAdd(Tail, 5);

            Assert.That(inventory.TryRemove(Tail, 8), Is.EqualTo(5));
            Assert.That(inventory.CountOf(Tail), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(owner)[0].IsEmpty, Is.True);
        }

        [Test]
        public void TryPlace_InstanceTakesEmptySlot()
        {
            using var sim = new SimTestWorld();
            var owner = CreateInventory(sim, 2);
            var marker = sim.EntityManager.CreateEntity();
            var inventory = Inventory(sim, owner);
            inventory.TryAdd(Tail, 1);

            Assert.That(inventory.TryPlace(new ItemStack { ItemId = Sword, Count = 1, Instance = marker, IsLocked = true }), Is.True);

            var placed = sim.EntityManager.GetBuffer<InventorySlot>(owner)[1];
            Assert.That(placed.ItemId, Is.EqualTo(Sword));
            Assert.That(placed.Instance, Is.EqualTo(marker));
            Assert.That(placed.IsLocked, Is.True);
            Assert.That(Inventory(sim, owner).TryPlace(new ItemStack { ItemId = Sword, Count = 1, Instance = marker }), Is.False, "full");
        }

        [Test]
        public void TryPlace_Stackable_AllOrNothing()
        {
            using var sim = new SimTestWorld();
            var owner = CreateInventory(sim, 2);
            var inventory = Inventory(sim, owner);
            inventory.TryAdd(Tail, 998);

            Assert.That(inventory.TryPlace(new ItemStack { ItemId = Tail, Count = 1001 }), Is.False);
            Assert.That(inventory.CountOf(Tail), Is.EqualTo(998));

            Assert.That(inventory.TryPlace(new ItemStack { ItemId = Tail, Count = 1000, IsLocked = true }), Is.True);
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(owner);
            Assert.That(slots[0].Count, Is.EqualTo(999));
            Assert.That(slots[1].Count, Is.EqualTo(999));
            Assert.That(slots[1].IsLocked, Is.True, "a new slot takes the stack's lock");
        }

        [Test]
        public void TryPlace_IntoStash_FillsHoleThenAppends()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "leather_cap", 3);
            var marker = sim.EntityManager.CreateEntity();
            var containers = sim.CreateItemContainers();
            var stash = sim.InventoryOf(sim.Stash);
            containers.Set(stash, 1, default);
            var inventory = containers.GetInventory(stash, Content(sim));

            Assert.That(inventory.TryPlace(new ItemStack { ItemId = Sword, Count = 1, Instance = marker }), Is.True);
            Assert.That(inventory.TryPlace(new ItemStack { ItemId = Sword, Count = 1 }), Is.True);

            var slots = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            Assert.That(slots.Length, Is.EqualTo(4));
            Assert.That(slots[1].Instance, Is.EqualTo(marker), "the hole is filled first");
            Assert.That(slots[3].ItemId, Is.EqualTo(Sword), "then a slot is appended");
        }

        [Test]
        public void TryPlace_OverfullSingleStack_Rejected()
        {
            using var sim = new SimTestWorld();
            var owner = CreateInventory(sim, 2);
            Assert.That(Inventory(sim, owner).TryPlace(new ItemStack { ItemId = Sword, Count = 2 }), Is.False);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(owner)[0].IsEmpty, Is.True);
        }

        [Test]
        public void InstancedSlot_NeverMergedCountedOrRemoved()
        {
            using var sim = new SimTestWorld();
            var owner = CreateInventory(sim, 3);
            var marker = sim.EntityManager.CreateEntity();
            var inventory = Inventory(sim, owner);
            Assert.That(inventory.TryPlace(new ItemStack { ItemId = Tail, Count = 5, Instance = marker }), Is.True);

            Assert.That(inventory.CalculateCapacity(Tail), Is.EqualTo(1998), "the instanced slot holds no free room");
            Assert.That(inventory.TryAdd(Tail, 3), Is.EqualTo(3));
            Assert.That(inventory.CountOf(Tail), Is.EqualTo(3));
            Assert.That(inventory.TryRemove(Tail, 10), Is.EqualTo(3));

            var slots = sim.EntityManager.GetBuffer<InventorySlot>(owner);
            Assert.That(slots[0].Count, Is.EqualTo(5));
            Assert.That(slots[0].Instance, Is.EqualTo(marker));
            Assert.That(slots[1].IsEmpty, Is.True);
        }

        [Test]
        public void EquipmentFit_HandsRules()
        {
            var fit = default(EquipmentFit);
            Assert.That(fit.Fits(EquipmentType.OneHandedWeapon, EquipmentSlotKind.MainHand), Is.True);
            Assert.That(fit.Fits(EquipmentType.OneHandedWeapon, EquipmentSlotKind.OffHand), Is.True);
            Assert.That(fit.Fits(EquipmentType.TwoHandedWeapon, EquipmentSlotKind.MainHand), Is.True);
            Assert.That(fit.Fits(EquipmentType.TwoHandedWeapon, EquipmentSlotKind.OffHand), Is.False);
            Assert.That(fit.Fits(EquipmentType.Shield, EquipmentSlotKind.OffHand), Is.True);
            Assert.That(fit.Fits(EquipmentType.Shield, EquipmentSlotKind.MainHand), Is.False);
            Assert.That(fit.Fits(EquipmentType.Ring, EquipmentSlotKind.Ring), Is.True);
            Assert.That(fit.Fits(EquipmentType.Ring, EquipmentSlotKind.Earring), Is.False);
            Assert.That(fit.Fits(EquipmentType.Helmet, EquipmentSlotKind.Helmet), Is.True);
            Assert.That(fit.Fits(EquipmentType.Helmet, EquipmentSlotKind.Armor), Is.False);
            Assert.That(fit.Fits(EquipmentType.None, EquipmentSlotKind.MainHand), Is.False);
        }

        /// <summary>Which hands may stand together: without a right, with a pair of swords, with a shield beside a spear, and with both.</summary>
        [Test]
        public void AreHandsValid_ByTheRights()
        {
            var none = default(HandRights);
            var dual = new HandRights { Paired = WeaponType.OneHandedSword };
            var beside = new HandRights { ShieldBeside = WeaponType.Spear };
            var both = new HandRights { Paired = WeaponType.OneHandedSword, ShieldBeside = WeaponType.Spear };
            var cases = new (WeaponType Main, WeaponType Off, HandRights[] Allowed)[]
            {
                (WeaponType.None, WeaponType.None, new[] { none, dual, beside, both }),
                (WeaponType.Spear, WeaponType.None, new[] { none, dual, beside, both }),
                (WeaponType.None, WeaponType.Shield, new[] { none, dual, beside, both }),
                (WeaponType.OneHandedSword, WeaponType.Shield, new[] { none, dual, beside, both }),
                (WeaponType.OneHandedAxe, WeaponType.Shield, new[] { none, dual, beside, both }),
                (WeaponType.None, WeaponType.OneHandedSword, new[] { dual, both }),
                (WeaponType.OneHandedSword, WeaponType.OneHandedSword, new[] { dual, both }),
                (WeaponType.OneHandedSword, WeaponType.OneHandedAxe, new HandRights[0]),
                (WeaponType.OneHandedAxe, WeaponType.OneHandedSword, new HandRights[0]),
                (WeaponType.OneHandedAxe, WeaponType.OneHandedAxe, new HandRights[0]),
                (WeaponType.OneHandedStaff, WeaponType.OneHandedStaff, new HandRights[0]),
                (WeaponType.None, WeaponType.OneHandedAxe, new HandRights[0]),
                (WeaponType.Spear, WeaponType.Shield, new[] { beside, both }),
                (WeaponType.Spear, WeaponType.OneHandedSword, new HandRights[0]),
                (WeaponType.TwoHandedSword, WeaponType.Shield, new HandRights[0]),
                (WeaponType.PhysicalBow, WeaponType.Shield, new HandRights[0]),
            };
            var fit = default(EquipmentFit);
            foreach (var (main, off, allowed) in cases)
            {
                foreach (var rights in new[] { none, dual, beside, both })
                {
                    Assert.That(fit.AreHandsValid(main, off, rights), Is.EqualTo(allowed.Contains(rights)), $"{main} and {off}, paired {rights.Paired}, a shield beside {rights.ShieldBeside}");
                }
            }
        }

        [Test]
        public void Equipment_AcceptsOnlyFittingItems()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var containers = sim.CreateItemContainers();
            var content = Content(sim);
            var equipment = sim.EquipmentOf(hero);
            var inventory = sim.InventoryOf(hero);

            Assert.That(containers.Accepts(equipment, 7, Stack("copper_ring"), content), Is.True);
            Assert.That(containers.Accepts(equipment, 7, Stack("leather_cap"), content), Is.False);
            Assert.That(containers.Accepts(equipment, 7, Stack("rat_tail"), content), Is.False);
            Assert.That(containers.Accepts(equipment, 7, default, content), Is.True);
            Assert.That(containers.Accepts(inventory, 0, Stack("copper_ring"), content), Is.True);
            Assert.That(containers.Accepts(inventory, 0, Stack("leather_cap"), content), Is.True);
            Assert.That(containers.Accepts(inventory, 0, Stack("rat_tail"), content), Is.True);
            Assert.That(containers.Accepts(inventory, 0, Stack("nope"), content), Is.False);
        }

        [Test]
        public void IsInHub_PoolAndStashYes_LocationNo()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(sim.CreateItemContainers().IsInHub(sim.InventoryOf(hero)), Is.True);
            Assert.That(sim.CreateItemContainers().IsInHub(sim.InventoryOf(sim.Stash)), Is.True);

            var group = sim.CreateGroup(hero);
            Assert.That(sim.CreateItemContainers().IsInHub(sim.EquipmentOf(hero)), Is.True, "a group in the hub");

            sim.SendGroup(group, "arena");
            Assert.That(sim.CreateItemContainers().IsInHub(sim.InventoryOf(hero)), Is.False);

            sim.Recall(group);
            Assert.That(sim.CreateItemContainers().IsInHub(sim.InventoryOf(hero)), Is.True);
        }

        /// <summary>
        /// A dead character takes no hub actions. A fallen member's group is in the hub only right after a load, before its
        /// send: the member counts as in the hub there, yet takes no hub action; its living fellow and the stash do.
        /// </summary>
        [Test]
        public void TakesHubActions_FallenMemberOfHubGroup_No()
        {
            using var sim = new SimTestWorld();
            var dead = sim.Hire("a", "warrior");
            var living = sim.Hire("b", "warrior");
            sim.CreateGroup(dead, living);
            sim.EntityManager.SetComponentEnabled<Fallen>(dead, true);
            var containers = sim.CreateItemContainers();
            var fallen = sim.GetLookup<Fallen>();

            Assert.That(containers.IsInHub(sim.InventoryOf(dead)), Is.True);
            Assert.That(containers.TakesHubActions(sim.InventoryOf(dead), fallen), Is.False);
            Assert.That(containers.TakesHubActions(sim.EquipmentOf(dead), fallen), Is.False);
            Assert.That(containers.TakesHubActions(sim.InventoryOf(living), fallen), Is.True);
            Assert.That(containers.TakesHubActions(sim.InventoryOf(sim.Stash), fallen), Is.True);
        }

        [Test]
        public void GetSet_RoundTripsBothKinds()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var containers = sim.CreateItemContainers();
            var equipment = sim.EquipmentOf(hero);
            var inventory = sim.InventoryOf(hero);

            containers.Set(equipment, 0, new ItemStack { ItemId = Sword, Count = 1, IsLocked = true });
            containers.Set(inventory, 2, new ItemStack { ItemId = Tail, Count = 3, IsLocked = true });

            var sword = containers.Get(equipment, 0);
            Assert.That(sword.ItemId, Is.EqualTo(Sword));
            Assert.That(sword.Count, Is.EqualTo(1));
            Assert.That(sword.IsLocked, Is.True, "the lock moves with the item");
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(hero)[0].Kind, Is.EqualTo(EquipmentSlotKind.MainHand));
            var tail = containers.Get(inventory, 2);
            Assert.That(tail.ItemId, Is.EqualTo(Tail));
            Assert.That(tail.Count, Is.EqualTo(3));
            Assert.That(tail.IsLocked, Is.True);
            Assert.That(containers.Get(equipment, 1).IsEmpty, Is.True);
            Assert.That(containers.SlotCount(equipment), Is.EqualTo(default(EquipmentLayout).Count));
            Assert.That(containers.SlotCount(inventory), Is.EqualTo(20));
            Assert.That(containers.Exists(equipment), Is.True);
            Assert.That(containers.Exists(sim.EquipmentOf(sim.Stash)), Is.False);
        }

        private ItemStack Stack(string itemKey)
        {
            return new ItemStack { ItemId = new ContentId(itemKey), Count = 1 };
        }

        private BlobAssetReference<ContentBlob> Content(SimTestWorld sim)
        {
            return sim.GetSingleton<ContentDatabase>().Blob;
        }

        private Entity CreateInventory(SimTestWorld sim, int slotCount)
        {
            var owner = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddBuffer<InventorySlot>(owner).Resize(slotCount, NativeArrayOptions.ClearMemory);
            return owner;
        }

        private InventoryEditor Inventory(SimTestWorld sim, Entity owner)
        {
            return new InventoryEditor(sim.EntityManager.GetBuffer<InventorySlot>(owner), Content(sim));
        }
    }
}
