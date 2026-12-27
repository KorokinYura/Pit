using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Loot;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Loot
{
    public sealed class LootTests
    {
        private const string Tail = "rat_tail";
        private const string Sword = "rusty_sword";

        [Test]
        public void DeadRat_DropsTail()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            sim.Tick();
            var rat = sim.SpawnEnemy("rat", "arena", new float2(5.5f, 5.5f));
            var ratPosition = sim.EntityManager.GetComponentData<LocalTransform>(rat).Position.xy;

            Kill(sim, rat);

            var tails = ItemsOf(sim, Tail);
            Assert.That(tails.Count, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<GroundItem>(tails[0]).Count, Is.EqualTo(1));
            var offset = math.abs(sim.EntityManager.GetComponentData<LocalTransform>(tails[0]).Position.xy - ratPosition);
            Assert.That(math.all(offset <= 0.3f + 1e-4f), Is.True, $"offset {offset}");
        }

        [Test]
        public void HeroKill_DropsNothingFromHero()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);

            Kill(sim, hero);

            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.EqualTo(0));
        }

        [Test]
        public void GroundItem_DespawnsAfter600()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            sim.Tick();
            Kill(sim, sim.SpawnEnemy("rat", "arena", new float2(5.5f, 5.5f)));
            var tail = ItemsOf(sim, Tail)[0];

            sim.Tick(599);
            Assert.That(sim.EntityManager.Exists(tail), Is.True);

            sim.Tick();
            Assert.That(sim.EntityManager.Exists(tail), Is.False);
        }

        [Test]
        public void Pickup_AddsToInventory()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);
            var tail = sim.DropItem(Tail, 1, "arena", new float2(4.5f, 1.5f));

            sim.OrderMove(hero, new float2(4.5f, 1.5f));
            sim.Tick(20);

            Assert.That(Inventory(sim, hero).CountOf(new ContentId(Tail)), Is.EqualTo(1));
            Assert.That(sim.EntityManager.Exists(tail), Is.False);
        }

        [Test]
        public void FullInventory_StacksResource_LeavesEquipment_ThenDespawns()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);
            var inventory = Inventory(sim, hero);
            inventory.TryAdd(new ContentId(Tail), 1);
            inventory.TryAdd(new ContentId(Sword), 19);

            sim.DropItem(Tail, 1, "arena", sim.LocalPosition(hero));
            var sword = sim.DropItem(Sword, 1, "arena", sim.LocalPosition(hero));
            sim.Tick();

            Assert.That(Inventory(sim, hero).CountOf(new ContentId(Tail)), Is.EqualTo(2));
            Assert.That(sim.EntityManager.Exists(sword), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<GroundItem>(sword).Count, Is.EqualTo(1));

            sim.Tick(599);
            Assert.That(sim.EntityManager.Exists(sword), Is.False);
            Assert.That(Inventory(sim, hero).CountOf(new ContentId(Sword)), Is.EqualTo(19));
        }

        [Test]
        public void PartialStack_RemainderStaysWithSameDespawnTick()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);
            var inventory = Inventory(sim, hero);
            inventory.TryAdd(new ContentId(Sword), 19);
            inventory.TryAdd(new ContentId(Tail), 990);
            var tails = sim.DropItem(Tail, 20, "arena", sim.LocalPosition(hero));
            uint despawnTick = sim.EntityManager.GetComponentData<GroundItem>(tails).DespawnTick;

            sim.Tick();

            Assert.That(Inventory(sim, hero).CountOf(new ContentId(Tail)), Is.EqualTo(999));
            var remainder = sim.EntityManager.GetComponentData<GroundItem>(tails);
            Assert.That(remainder.Count, Is.EqualTo(11));
            Assert.That(remainder.DespawnTick, Is.EqualTo(despawnTick));
        }

        [Test]
        public void ItemInAnotherLocation_NotPickedUp()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);
            var tail = sim.DropItem(Tail, 1, "hub", sim.LocalPosition(hero));

            sim.Tick();

            Assert.That(sim.EntityManager.Exists(tail), Is.True);
            Assert.That(Inventory(sim, hero).CountOf(new ContentId(Tail)), Is.EqualTo(0));
        }

        [Test]
        public void PickupRange_IsMeasuredFromTheBodyEdge()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);
            var position = sim.LocalPosition(hero);

            // Radius 0.3 + PickupRadius 0.3: 0.55 from the center is in reach, 0.65 is not.
            var near = sim.DropItem(Tail, 1, "arena", position + new float2(0.55f, 0f));
            var far = sim.DropItem(Tail, 1, "arena", position + new float2(0f, 0.65f));
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(near), Is.False);
            Assert.That(sim.EntityManager.Exists(far), Is.True);
        }

        [Test]
        public void TwoHeroesOnOneItem_SmallerPersistentIdGetsIt()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");
            sim.SendGroup(sim.CreateGroup(first, second), "arena");
            var between = (sim.LocalPosition(first) + sim.LocalPosition(second)) * 0.5f;
            sim.DropItem(Sword, 1, "arena", between);

            sim.Tick();

            Assert.That(Inventory(sim, first).CountOf(new ContentId(Sword)), Is.EqualTo(1));
            Assert.That(Inventory(sim, second).CountOf(new ContentId(Sword)), Is.EqualTo(0));
        }

        [Test]
        public void AutoWarrior_KillsRat_AndPicksUpTail()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");

            for (int tick = 0; tick < 600 && Inventory(sim, hero).CountOf(new ContentId(Tail)) == 0; tick++)
            {
                sim.Tick();
            }

            Assert.That(Inventory(sim, hero).CountOf(new ContentId(Tail)), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Auto_DoesNotLootWithEnemyNearby()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim);
            var tail = sim.DropItem(Tail, 1, "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(4.5f, 1.5f));

            sim.Tick(5);

            // The rat is within LootSafeRadius, so the hero heads for it instead of the tail.
            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(1.7f));
            Assert.That(sim.LocalPosition(hero).y, Is.EqualTo(1.5f).Within(0.1f));
            Assert.That(sim.EntityManager.Exists(tail), Is.True);
        }

        [Test]
        public void Auto_LootsWhenNoEnemyNearby()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim);
            sim.DropItem(Tail, 1, "arena", new float2(1.5f, 4.5f));

            sim.Tick(20);

            Assert.That(Inventory(sim, hero).CountOf(new ContentId(Tail)), Is.EqualTo(1));
        }

        [Test]
        public void Pickup_NothingInRange_InventoryVersionUnchanged()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);
            var tail = sim.DropItem(Tail, 1, "arena", new float2(4.5f, 4.5f));
            uint version = sim.ChangeVersionOf<InventorySlot>(hero);

            sim.Tick();

            Assert.That(sim.EntityManager.Exists(tail), Is.True);
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(version));
        }

        /// <summary>A full bag next to an item it can't take is not written every tick until the item despawns.</summary>
        [Test]
        public void Pickup_NoRoom_InventoryVersionUnchanged()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim);
            Inventory(sim, hero).TryAdd(new ContentId(Sword), 20);
            var sword = sim.DropItem(Sword, 1, "arena", sim.LocalPosition(hero));
            uint version = sim.ChangeVersionOf<InventorySlot>(hero);

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<GroundItem>(sword).Count, Is.EqualTo(1));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(version));
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            return hero;
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new DamageRequest { Target = unit, Amount = PointReads.Hundredths(1000) });
            sim.Tick();
        }

        private InventoryEditor Inventory(SimTestWorld sim, Entity character)
        {
            return new InventoryEditor(sim.EntityManager.GetBuffer<InventorySlot>(character), sim.GetSingleton<ContentDatabase>().Blob);
        }

        private List<Entity> ItemsOf(SimTestWorld sim, string itemKey)
        {
            var id = new ContentId(itemKey);
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GroundItem>());
            using var items = query.ToEntityArray(Allocator.Temp);
            var matching = new List<Entity>();
            foreach (var item in items)
            {
                if (sim.EntityManager.GetComponentData<GroundItem>(item).ItemId == id)
                {
                    matching.Add(item);
                }
            }

            return matching;
        }
    }
}
