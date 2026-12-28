using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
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
        private const string Shield = "wooden_shield";
        private const string Cap = "leather_cap";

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

        /// <summary>The rolls come after the entries, both in content order: a drop's persistent id tells when it was laid.</summary>
        [Test]
        public void SureRolls_EachDropOnePieceOfItsList_AfterTheEntries()
        {
            using var sim = new SimTestWorld(RatDropping(new[] { Tail }, SureRoll(Sword, Shield), SureRoll(Cap)));

            Kill(sim, RatInArena(sim));

            var drops = Drops(sim);
            Assert.That(drops.Select(drop => drop.Count), Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(drops[0].ItemId, Is.EqualTo(new ContentId(Tail)));
            Assert.That(drops[1].ItemId, Is.EqualTo(new ContentId(Sword)).Or.EqualTo(new ContentId(Shield)));
            Assert.That(drops[2].ItemId, Is.EqualTo(new ContentId(Cap)));
        }

        [Test]
        public void RolledItem_LiesBesideTheVictim_AndDespawnsAsAnyDrop()
        {
            using var sim = new SimTestWorld(RatDropping(new string[0], SureRoll(Sword)));
            var rat = RatInArena(sim);
            var ratPosition = sim.EntityManager.GetComponentData<LocalTransform>(rat).Position.xy;

            Kill(sim, rat);

            var sword = ItemsOf(sim, Sword)[0];
            var offset = math.abs(sim.EntityManager.GetComponentData<LocalTransform>(sword).Position.xy - ratPosition);
            Assert.That(math.any(offset > 0f) && math.all(offset <= 0.3f + 1e-4f), Is.True, $"offset {offset}");
            sim.Tick(599);
            Assert.That(sim.EntityManager.Exists(sword), Is.True);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(sword), Is.False);
        }

        /// <summary>
        /// The victims die in a closed room of one cell, and the scatter reaches far past its walls onto ground no way leads to:
        /// what would land there lies on the victim's spot.
        /// </summary>
        [Test]
        public void ScatterIntoACutOffRegion_EntryAndRollLieOnTheVictimsSpot()
        {
            const int Kills = 10;
            var room = new int2(5, 5);
            var content = RatDropping(new[] { Tail }, SureRoll(Sword));
            var walls = content.Locations.Find(location => location.Key == "arena").BlockedCells;
            for (int i = 0; i < 9; i++)
            {
                var cell = room + new int2(i % 3 - 1, i / 3 - 1);
                if (!cell.Equals(room))
                {
                    walls.Add(cell);
                }
            }

            using var sim = new SimTestWorld(content);
            sim.DisableDecisions();
            sim.Tick();
            var config = sim.GetSingleton<SimConfig>();
            config.LootScatter = 3f;
            sim.SetSingleton(config);

            for (int i = 0; i < Kills; i++)
            {
                Kill(sim, sim.SpawnEnemy("rat", "arena", room + new float2(0.5f)));
            }

            foreach (var key in new[] { Tail, Sword })
            {
                var places = ItemsOf(sim, key).Select(sim.LocalPosition).ToList();
                Assert.That(places, Has.Count.EqualTo(Kills), key);
                Assert.That(places.Select(place => (int2)math.floor(place)), Is.All.EqualTo(room), $"{key}: none outside the room");
                // One place in 36 is inside the room and kept.
                Assert.That(places.Count(place => math.distance(place, room + new float2(0.5f)) < 0.01f), Is.GreaterThanOrEqualTo(Kills - 2), $"{key}: on the victim's spot");
            }
        }

        [Test]
        public void SureRoll_ManyKills_EveryItemAboutEquallyOften()
        {
            const int Rounds = 20;
            const int RatsARound = 30;
            string[] items = { Sword, Shield, Cap };
            using var sim = new SimTestWorld(RatDropping(new string[0], SureRoll(items)));
            sim.DisableDecisions();
            sim.Tick();

            for (int round = 0; round < Rounds; round++)
            {
                for (int i = 0; i < RatsARound; i++)
                {
                    sim.RequestDamage(sim.SpawnEnemy("rat", "arena", new float2(1.5f + (i % 6), 1.5f + (i / 6))), 1000);
                }

                sim.Tick();
            }

            var counts = items.Select(item => ItemsOf(sim, item).Count).ToArray();
            Assert.That(counts.Sum(), Is.EqualTo(Rounds * RatsARound), "one a kill");
            // 200 each, with a deviation of about 12.
            Assert.That(counts, Is.All.InRange(150, 250));
        }

        /// <summary>
        /// What a kill takes from the random numbers: an entry its chance, count and place, a roll its chance and, only when it
        /// hits, its item (one item too) and place. A table without rolls takes nothing for them, so every sequence stays.
        /// </summary>
        [Test]
        public void Kill_DrawsForItsEntriesAndRollsAlone()
        {
            var tail = new[] { Tail };

            Assert.That(RandomAfterKill(RatDropping(tail)), Is.EqualTo(Expected(isRolled: false, isHit: false)), "no rolls");
            Assert.That(RandomAfterKill(RatDropping(tail, new LootRollDefinition { ChancePerMillion = 1, Items = { Sword } })), Is.EqualTo(Expected(isRolled: true, isHit: false)), "a miss");
            Assert.That(RandomAfterKill(RatDropping(tail, SureRoll(Sword))), Is.EqualTo(Expected(isRolled: true, isHit: true)), "a hit");

            uint Expected(bool isRolled, bool isHit)
            {
                using var sim = new SimTestWorld(RatDropping(tail));
                RatInArena(sim);
                var random = sim.GetSingleton<SimRandom>();
                random.RollPermille(1000);
                random.Value.NextInt(1, 2);
                random.Value.NextFloat2();
                if (isRolled)
                {
                    random.RollPerMillion(1_000_000);
                }

                if (isHit)
                {
                    random.Value.NextInt(1);
                    random.Value.NextFloat2();
                }

                return random.Value.state;
            }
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

        /// <summary>The test content whose rat always drops one of each of these entries, then rolls these rolls.</summary>
        private ContentDefinitions RatDropping(string[] entries, params LootRollDefinition[] rolls)
        {
            var content = new TestContent().Create();
            var table = content.LootTables.Find(loot => loot.Key == "rat_loot");
            table.Entries.Clear();
            table.Entries.AddRange(entries.Select(item => new LootEntryDefinition { Item = item, ChancePermille = 1000, Min = 1, Max = 1 }));
            table.Rolls.AddRange(rolls);
            return content;
        }

        private LootRollDefinition SureRoll(params string[] items)
        {
            return new LootRollDefinition { ChancePerMillion = 1_000_000, Items = items.ToList() };
        }

        private Entity RatInArena(SimTestWorld sim)
        {
            sim.DisableDecisions();
            sim.Tick();
            return sim.SpawnEnemy("rat", "arena", new float2(5.5f, 5.5f));
        }

        private uint RandomAfterKill(ContentDefinitions content)
        {
            using var sim = new SimTestWorld(content);
            Kill(sim, RatInArena(sim));
            return sim.GetSingleton<SimRandom>().Value.state;
        }

        /// <summary>What lies on the ground, in the order it was dropped.</summary>
        private List<GroundItem> Drops(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GroundItem>(), ComponentType.ReadOnly<PersistentId>());
            using var items = query.ToEntityArray(Allocator.Temp);
            return items.ToArray()
                .OrderBy(item => sim.EntityManager.GetComponentData<PersistentId>(item).Value)
                .Select(item => sim.EntityManager.GetComponentData<GroundItem>(item))
                .ToList();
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
