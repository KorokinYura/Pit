using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Integration
{
    public sealed class EconomyLoopTests
    {
        private const long TopUp = 3500;
        private const long Spent = 500 + 1500 + 1200 + 250;

        [Test]
        public void EconomyLoop_FarmUnloadClaimSellBuyEnhanceCraft()
        {
            using var sim = new SimTestWorld();
            var loop = PlayLoop(sim);
            var hero = sim.FindCharacter("hero");

            Assert.That(loop.Hired, Is.True, "the first hire is free");
            Assert.That(loop.TailsUnloaded, Is.GreaterThanOrEqualTo(3), "rat tails reached the stash");
            Assert.That(loop.ClaimGold, Is.EqualTo(30));
            Assert.That(loop.SaleGold, Is.EqualTo(loop.TailsUnloaded), "a tail sells for 25% of 4 gold");
            Assert.That(loop.BuybackPrice, Is.EqualTo(1), "a sale is bought back for what it paid");
            Assert.That(loop.BoughtBackTails, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.EqualTo(30), "pack_mule adds 10 slots");
            var helmet = sim.EntityManager.GetBuffer<EquipmentSlot>(hero)[EquipmentIndex(EquipmentSlotKind.Helmet)];
            Assert.That(helmet.ItemId, Is.EqualTo(new ContentId("iron_helmet")));
            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(helmet.Instance).Level, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<EquipmentSlot>(hero)[EquipmentIndex(EquipmentSlotKind.MainHand)].ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(CountOf(sim, sim.Stash, "armor_scroll"), Is.EqualTo(0), "the scroll was used up");
            Assert.That(CountOf(sim, sim.Stash, "long_sword"), Is.EqualTo(1));
            foreach (var ingredient in new[] { "long_sword_blade", "iron_ore", "coal", "crystal" })
            {
                Assert.That(CountOf(sim, sim.Stash, ingredient), Is.EqualTo(0), ingredient + " was used up");
            }

            var potions = Slot(sim, hero, "rage_potion");
            Assert.That(potions.Count, Is.EqualTo(3));
            Assert.That(potions.IsLocked, Is.True);
            long income = loop.FarmGold + loop.ClaimGold + loop.SaleGold + TopUp;
            Assert.That(sim.Gold, Is.EqualTo(income - Spent - loop.BuybackPrice));
        }

        [Test]
        public void SameSeedSameRequests_SameHash()
        {
            Assert.That(HashAfterLoop(seed: 5), Is.EqualTo(HashAfterLoop(seed: 5)));
        }

        [Test]
        public void NoOrphanInstances_AfterLoop()
        {
            using var sim = new SimTestWorld();
            PlayLoop(sim);
            AssertEveryInstanceReferencedOnce(sim, "after the loop");

            // The enhanced helmet goes to the stash, is sold (its buyback entry keeps the instance) and is bought back.
            var hero = sim.FindCharacter("hero");
            sim.MoveItem(sim.EquipmentOf(hero), EquipmentIndex(EquipmentSlotKind.Helmet), sim.InventoryOf(hero), EmptySlotIndex(sim, hero));
            sim.Unload(hero);
            sim.Sell(SlotIndex(sim, sim.Stash, "iron_helmet"), "iron_helmet");
            Assert.That(sim.BuybackList[^1].Instance, Is.Not.EqualTo(Entity.Null), "the sold helmet keeps its instance");
            AssertEveryInstanceReferencedOnce(sim, "after selling the helmet");
            sim.Buyback(sim.BuybackList.Length - 1, "iron_helmet");
            var helmet = Slot(sim, sim.Stash, "iron_helmet");
            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(helmet.Instance).Level, Is.EqualTo(1));
            AssertEveryInstanceReferencedOnce(sim, "after buying it back");
        }

        /// <summary>Every ItemInstance is held by exactly one container slot or buyback entry, and nothing holds a destroyed one.</summary>
        private void AssertEveryInstanceReferencedOnce(SimTestWorld sim, string moment)
        {
            var references = new Dictionary<Entity, int>();
            using (var owners = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<InventorySlot>()))
            using (var entities = owners.ToEntityArray(Allocator.Temp))
            {
                foreach (var owner in entities)
                {
                    foreach (var slot in sim.EntityManager.GetBuffer<InventorySlot>(owner))
                    {
                        Count(references, slot.Instance);
                    }

                    if (sim.EntityManager.HasBuffer<EquipmentSlot>(owner))
                    {
                        foreach (var slot in sim.EntityManager.GetBuffer<EquipmentSlot>(owner))
                        {
                            Count(references, slot.Instance);
                        }
                    }
                }
            }

            foreach (var entry in sim.BuybackList)
            {
                Count(references, entry.Instance);
            }

            using var instanceQuery = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ItemInstance>());
            using var instances = instanceQuery.ToEntityArray(Allocator.Temp);
            Assert.That(instances.Length, Is.EqualTo(1), $"{moment}: only the enhanced helmet has an instance");
            foreach (var instance in instances)
            {
                Assert.That(references.TryGetValue(instance, out int count) ? count : 0, Is.EqualTo(1), $"{moment}: {instance} is referenced once");
            }

            Assert.That(references.Keys.All(entity => instances.Contains(entity)), Is.True, $"{moment}: nothing points at a destroyed instance");
        }

        [Test]
        public void SaveLoad_AfterLoop_SameRecords()
        {
            var writer = new SaveWriter();
            var serializer = new SaveSerializer();
            string json;
            using (var played = new SimTestWorld())
            {
                PlayLoop(played);
                json = serializer.Serialize(writer.Write(played.World));
            }

            using var sim = new SimTestWorld();
            sim.Tick();
            var report = new SaveLoader().Load(sim.World, serializer.Deserialize(json));

            Assert.That(report.Warnings, Is.Empty);
            var saved = serializer.Deserialize(json);
            var reloaded = writer.Write(sim.World);
            Assert.That(reloaded.NextPersistentId, Is.GreaterThanOrEqualTo(saved.NextPersistentId), "enemies of the first tick get ids after the loaded ones");
            reloaded.NextPersistentId = saved.NextPersistentId;
            Assert.That(serializer.Serialize(reloaded), Is.EqualTo(json));
        }

        /// <summary>
        /// The player's loop with economy rules of the real game (first hire free, then 1000): hire, take rat_hunt, lock 3
        /// rage potions on the hero, farm the field for 3000 ticks, unload there, recall; claim the quest, sell one rat
        /// tail and then the rest, buy the single tail back, top up gold (recorded), learn pack_mule, buy and equip an iron
        /// sword and helmet, enhance the helmet with a bought armor scroll, give the long sword's ingredients (recorded)
        /// and craft it. Every step is a request, so the same seed replays it exactly.
        /// </summary>
        private Loop PlayLoop(SimTestWorld sim)
        {
            var loop = new Loop();
            var economy = sim.GetSingleton<EconomyRules>();
            economy.StartingGold = 0;
            economy.HireCost = 1000;
            economy.FreeHires = 1;
            sim.SetSingleton(economy);

            var hero = sim.Hire("hero", "warrior");
            loop.Hired = hero != Entity.Null;
            sim.TakeQuest("rat_hunt");
            var inventory = sim.InventoryOf(hero);
            sim.Give(hero, "rage_potion", 3);
            sim.SetItemLock(inventory, SlotIndex(sim, hero, "rage_potion"), true);
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Tick(3000);
            sim.Unload(hero);
            loop.TailsUnloaded = CountOf(sim, sim.Stash, "rat_tail");
            sim.Recall(group);
            loop.FarmGold = sim.Gold;

            sim.TurnInQuest("rat_hunt");
            loop.ClaimGold = sim.Gold - loop.FarmGold;
            long beforeSales = sim.Gold;
            sim.Sell(SlotIndex(sim, sim.Stash, "rat_tail"), "rat_tail", 1);
            sim.Sell(SlotIndex(sim, sim.Stash, "rat_tail"), "rat_tail");
            loop.SaleGold = sim.Gold - beforeSales;
            var buyback = sim.BuybackList;
            int singleTail = buyback.Length - 2;
            loop.BuybackPrice = buyback[singleTail].Price;
            sim.Buyback(singleTail, "rat_tail");
            loop.BoughtBackTails = CountOf(sim, sim.Stash, "rat_tail");

            sim.Gold += TopUp;
            sim.Learn(hero, "pack_mule");
            sim.Buy("general_store", "iron_sword", 1, inventory);
            sim.Buy("general_store", "iron_helmet", 1, inventory);
            var stash = sim.InventoryOf(sim.Stash);
            sim.Buy("general_store", "armor_scroll", 1, stash);
            int helmetSlot = EquipmentIndex(EquipmentSlotKind.Helmet);
            sim.MoveItem(inventory, SlotIndex(sim, hero, "iron_sword"), sim.EquipmentOf(hero), EquipmentIndex(EquipmentSlotKind.MainHand));
            sim.MoveItem(inventory, SlotIndex(sim, hero, "iron_helmet"), sim.EquipmentOf(hero), helmetSlot);
            sim.Enhance(sim.EquipmentOf(hero), helmetSlot, stash, SlotIndex(sim, sim.Stash, "armor_scroll"));

            sim.Give(sim.Stash, "long_sword_blade", 1);
            sim.Give(sim.Stash, "iron_ore", 3);
            sim.Give(sim.Stash, "coal", 2);
            sim.Give(sim.Stash, "crystal", 5);
            sim.Craft("long_sword");
            sim.Tick();
            return loop;
        }

        private ulong HashAfterLoop(uint seed)
        {
            using var sim = new SimTestWorld(seed: seed);
            PlayLoop(sim);
            return new SimStateHasher().Hash(sim);
        }

        private int SlotIndex(SimTestWorld sim, Entity owner, string itemKey)
        {
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(owner);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].ItemId == new ContentId(itemKey))
                {
                    return i;
                }
            }

            Assert.Fail($"no {itemKey} in {owner}");
            return -1;
        }

        private int EmptySlotIndex(SimTestWorld sim, Entity owner)
        {
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(owner);
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].IsEmpty)
                {
                    return i;
                }
            }

            Assert.Fail($"no empty slot in {owner}");
            return -1;
        }

        /// <summary>The first equipment slot of a kind in the fixed layout.</summary>
        private int EquipmentIndex(EquipmentSlotKind kind)
        {
            var layout = default(EquipmentLayout);
            for (int i = 0; i < layout.Count; i++)
            {
                if (layout.KindAt(i) == kind)
                {
                    return i;
                }
            }

            Assert.Fail($"no {kind} slot");
            return -1;
        }

        private InventorySlot Slot(SimTestWorld sim, Entity owner, string itemKey)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(owner)[SlotIndex(sim, owner, itemKey)];
        }

        private int CountOf(SimTestWorld sim, Entity owner, string itemKey)
        {
            int count = 0;
            foreach (var slot in sim.EntityManager.GetBuffer<InventorySlot>(owner))
            {
                if (slot.ItemId == new ContentId(itemKey))
                {
                    count += slot.Count;
                }
            }

            return count;
        }

        private void Count(Dictionary<Entity, int> references, Entity instance)
        {
            if (instance != Entity.Null)
            {
                references[instance] = references.TryGetValue(instance, out int count) ? count + 1 : 1;
            }
        }

        /// <summary>What the loop earned and saw on the way, for the final checks.</summary>
        private sealed class Loop
        {
            public bool Hired;
            public int TailsUnloaded;
            public long FarmGold;
            public long ClaimGold;
            public long SaleGold;
            public long BuybackPrice;
            public int BoughtBackTails;
        }
    }
}
