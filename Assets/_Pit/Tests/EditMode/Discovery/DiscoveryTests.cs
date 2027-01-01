using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Pit.Sim.Loot;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Discovery
{
    /// <summary>What the wiki opens by: the enemies met with their kills, their drops and the items found.</summary>
    public sealed class DiscoveryTests
    {
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Tail = "rat_tail";
        private const string Cap = "leather_cap";
        private const string Shield = "wooden_shield";
        private const string Sword = "iron_sword";
        private const string Shop = "general_store";

        [Test]
        public void FirstTick_MakesTheEmptyLists()
        {
            using var sim = new SimTestWorld(ticks: 1);

            Assert.That(sim.CountEntitiesWith<Discoveries>(), Is.EqualTo(1));
            Assert.That(Met(sim), Is.Empty);
            Assert.That(Drops(sim), Is.Empty);
            Assert.That(Items(sim), Is.Empty);
        }

        [Test]
        public void Hit_ByACharacter_MeetsTheEnemy()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();

            Hit(sim, Spawn(sim, King), hero);

            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(King), 0) }));
        }

        [Test]
        public void Hit_OnACharacter_MeetsTheEnemy()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();

            Hit(sim, hero, Spawn(sim, King));

            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(King), 0) }));
        }

        /// <summary>Poison alone: no blow landed before it.</summary>
        [Test]
        public void Hit_OverTime_MeetsTheEnemy([Values] bool isOnTheEnemy)
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            var king = Spawn(sim, King);

            Poison(sim, isOnTheEnemy ? king : hero, isOnTheEnemy ? hero : king);
            sim.Tick(10);

            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(King), 0) }));
        }

        [Test]
        public void Hit_OnTheDummy_MeetsNobody()
        {
            using var sim = new SimTestWorld(new DummyContent().Add(new TestContent().Create()), decisions: false);
            var hero = sim.HireInArena();

            sim.RequestDamage(Spawn(sim, DummyContent.Dummy), 1, source: hero);
            Hit(sim, Spawn(sim, King), hero);

            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(King), 0) }), "the rat king alone");
        }

        [Test]
        public void HitAgain_ListsItOnce_AndWritesNothing()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            var king = Spawn(sim, King);
            Hit(sim, king, hero);
            uint version = sim.ChangeVersionOf<MetEnemy>(Lists(sim));

            Hit(sim, king, hero);

            Assert.That(Met(sim), Has.Length.EqualTo(1));
            Assert.That(sim.ChangeVersionOf<MetEnemy>(Lists(sim)), Is.EqualTo(version));
        }

        [Test]
        public void Kill_Credited_CountsOne()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();

            Kill(sim, Spawn(sim, Rat), hero);

            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(Rat), 1) }));
        }

        [Test]
        public void TwoKillsInOneTick_CountTwo()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();

            sim.RequestDamage(Spawn(sim, Rat), 1000, source: hero);
            Kill(sim, Spawn(sim, Rat), hero);

            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(Rat), 2) }));
        }

        [Test]
        public void Kills_StopAtTheMostAnIntHolds()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            sim.EntityManager.GetBuffer<MetEnemy>(Lists(sim)).Add(new MetEnemy { EnemyId = new ContentId(Rat), Kills = int.MaxValue - 1 });

            Kill(sim, Spawn(sim, Rat), hero);
            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(Rat), int.MaxValue) }));

            Kill(sim, Spawn(sim, Rat), hero);
            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(Rat), int.MaxValue) }));
        }

        /// <summary>The rat king's kill before it counts, so what stays closed is the rat's alone.</summary>
        [Test]
        public void Kill_ByPoisonOfOneWhoLeft_CountsNothing_AndOpensNoDrop()
        {
            using var sim = new SimTestWorld(Dropping(ratDrops: Cap, kingDrops: Tail), decisions: false);
            var hero = sim.HireInArena();
            Kill(sim, Spawn(sim, King), hero);
            var rat = Spawn(sim, Rat);
            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.EntityManager.SetHealth(rat, 1);
            Poison(sim, rat, hero);

            sim.Tick(10);

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: the poison killed it");
            Assert.That(OnTheGround(sim), Has.Member(new ContentId(Cap)), "it drops as any other");
            Assert.That(Met(sim), Is.EqualTo(new[] { (new ContentId(King), 1) }));
            Assert.That(Drops(sim), Is.EqualTo(new[] { (new ContentId(King), new ContentId(Tail)) }));
            Assert.That(Items(sim), Has.No.Member(new ContentId(Cap)));
        }

        /// <summary>The item opens as any other in a bag; who dropped it stays unknown.</summary>
        [Test]
        public void UncreditedDrop_PickedUp_OpensTheItemAlone()
        {
            using var sim = new SimTestWorld(Dropping(ratDrops: Cap, kingDrops: Tail), decisions: false);
            var hero = sim.HireInArena();
            Kill(sim, Spawn(sim, Rat), source: Entity.Null);
            Assert.That(OnTheGround(sim), Is.EqualTo(new[] { new ContentId(Cap) }), "precondition: it dropped");
            Assert.That(Items(sim), Is.Empty, "precondition: on the ground it opens nothing");

            sim.Teleport(hero, new float2(7.5f, 7.5f));
            sim.Tick(2);

            Assert.That(sim.CountOf(hero, Cap), Is.EqualTo(1), "precondition: picked up");
            Assert.That(Items(sim), Is.EqualTo(new[] { new ContentId(Cap) }));
            Assert.That(Drops(sim), Is.Empty);
        }

        /// <summary>Of an entry and of a roll.</summary>
        [Test]
        public void Drop_OpensTheLineAndTheItem_OnTheGroundToo()
        {
            var content = Dropping(ratDrops: Tail, kingDrops: Tail);
            content.LootTables.Find(table => table.Key == "rat_loot").Rolls.Add(new LootRollDefinition { ChancePerMillion = 1_000_000, Items = { Cap } });
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = sim.HireInArena();

            Kill(sim, Spawn(sim, Rat), hero);

            Assert.That(OnTheGround(sim), Is.EquivalentTo(new[] { new ContentId(Tail), new ContentId(Cap) }), "precondition: nobody took them");
            Assert.That(Drops(sim), Is.EquivalentTo(new[] { (new ContentId(Rat), new ContentId(Tail)), (new ContentId(Rat), new ContentId(Cap)) }));
            Assert.That(Items(sim), Is.EquivalentTo(new[] { new ContentId(Tail), new ContentId(Cap) }));
        }

        /// <summary>From another enemy it is a line of its own, and the item stays listed once.</summary>
        [Test]
        public void SameDropAgain_ListsItOnce()
        {
            using var sim = new SimTestWorld(Dropping(ratDrops: Tail, kingDrops: Tail), decisions: false);
            var hero = sim.HireInArena();

            Kill(sim, Spawn(sim, Rat), hero);
            sim.RequestDamage(Spawn(sim, Rat), 1000, source: hero);
            Kill(sim, Spawn(sim, King), hero);

            Assert.That(Drops(sim), Is.EquivalentTo(new[] { (new ContentId(Rat), new ContentId(Tail)), (new ContentId(King), new ContentId(Tail)) }));
            Assert.That(Items(sim), Is.EqualTo(new[] { new ContentId(Tail) }));
        }

        [Test]
        public void SameDropAgain_WritesNothing()
        {
            using var sim = new SimTestWorld(Dropping(ratDrops: Tail, kingDrops: Tail), decisions: false);
            var hero = sim.HireInArena();
            Kill(sim, Spawn(sim, Rat), hero);
            Assert.That(Drops(sim), Is.EqualTo(new[] { (new ContentId(Rat), new ContentId(Tail)) }), "precondition: the first one is listed");
            var versions = Versions();

            Kill(sim, Spawn(sim, Rat), hero);

            Assert.That(OnTheGround(sim), Has.Count.EqualTo(2), "precondition: it dropped again");
            Assert.That(Versions(), Is.EqualTo(versions));

            (uint Drops, uint Items) Versions()
            {
                return (sim.ChangeVersionOf<FoundDrop>(Lists(sim)), sim.ChangeVersionOf<FoundItem>(Lists(sim)));
            }
        }

        /// <summary>A world without the lists plays the same.</summary>
        [Test]
        public void NoLists_StillDrops()
        {
            using var sim = new SimTestWorld(Dropping(ratDrops: Tail, kingDrops: Tail), decisions: false);
            var hero = sim.HireInArena();
            sim.EntityManager.DestroyEntity(Lists(sim));

            Kill(sim, Spawn(sim, Rat), hero);

            Assert.That(OnTheGround(sim), Is.EqualTo(new[] { new ContentId(Tail) }));
        }

        [Test]
        public void Item_Bought_Opens()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.Gold = 1_000_000;

            sim.Buy(Shop, Sword, 1, sim.InventoryOf(sim.Stash));

            Assert.That(sim.CountOf(sim.Stash, Sword), Is.EqualTo(1), "precondition: bought");
            Assert.That(Items(sim), Is.EqualTo(new[] { new ContentId(Sword) }));
        }

        [Test]
        public void Item_OfStartingGear_Opens()
        {
            var content = new TestContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").StartingGear.Add(Shield);
            using var sim = new SimTestWorld(content);

            sim.Hire("a", "warrior");

            Assert.That(Items(sim), Is.EqualTo(new[] { new ContentId(Shield) }));
        }

        /// <summary>Written between ticks, as a load does.</summary>
        [Test]
        public void Item_InALoadedBag_Opens()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();

            sim.Give(hero, Cap, 1);
            sim.Tick();

            Assert.That(Items(sim), Is.EqualTo(new[] { new ContentId(Cap) }));
        }

        [Test]
        public void Item_SoldAndGone_StaysOpen()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.Gold = 1_000_000;
            sim.Buy(Shop, Sword, 1, sim.InventoryOf(sim.Stash));

            sim.Sell(0, Sword);

            Assert.That(sim.CountOf(sim.Stash, Sword), Is.EqualTo(0), "precondition: sold");
            Assert.That(Items(sim), Is.EqualTo(new[] { new ContentId(Sword) }));
        }

        /// <summary>A list emptied by hand stays empty while nothing moves, though the characters decide and walk: no slot is read again.</summary>
        [Test]
        public void QuietTicks_ReadNoSlots()
        {
            var content = new TestContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").StartingGear.Add(Shield);
            using var sim = new SimTestWorld(content);
            var hero = sim.HireInArena();
            sim.Give(hero, Cap, 1);
            sim.Tick(2);
            Assert.That(Items(sim), Is.EquivalentTo(new[] { new ContentId(Shield), new ContentId(Cap) }), "precondition");
            sim.EntityManager.GetBuffer<FoundItem>(Lists(sim)).Clear();

            sim.Tick(20);

            Assert.That(Items(sim), Is.Empty);
        }

        /// <summary>The test content whose rats and rat kings always drop one of these and nothing else.</summary>
        private ContentDefinitions Dropping(string ratDrops, string kingDrops)
        {
            var content = new TestContent().Create();
            foreach (var (table, item) in new[] { ("rat_loot", ratDrops), ("rat_king_loot", kingDrops) })
            {
                var entries = content.LootTables.Find(loot => loot.Key == table).Entries;
                entries.Clear();
                entries.Add(new LootEntryDefinition { Item = item, ChancePermille = 1000, Min = 1, Max = 1 });
            }

            return content;
        }

        /// <summary>Far from the entry, where the hero stands.</summary>
        private Entity Spawn(SimTestWorld sim, string enemyKey)
        {
            return sim.SpawnEnemy(enemyKey, "arena", new float2(7.5f, 7.5f));
        }

        private void Hit(SimTestWorld sim, Entity target, Entity source)
        {
            sim.RequestDamage(target, 1, source: source);
            sim.Tick();
        }

        private void Kill(SimTestWorld sim, Entity target, Entity source)
        {
            sim.RequestDamage(target, 1000, source: source);
            sim.Tick();
        }

        /// <summary>Hits on the next whole-second tick and every second after it.</summary>
        private void Poison(SimTestWorld sim, Entity target, Entity source)
        {
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId("poison"), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), Source = source, RemainingTicks = 50 });
        }

        private Entity Lists(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Discoveries>());
            Assert.That(query.CalculateEntityCount(), Is.EqualTo(1), "the lists' entity");
            return query.GetSingletonEntity();
        }

        private (ContentId Enemy, int Kills)[] Met(SimTestWorld sim)
        {
            return Read<MetEnemy>(sim).Select(met => (met.EnemyId, met.Kills)).ToArray();
        }

        private (ContentId Enemy, ContentId Item)[] Drops(SimTestWorld sim)
        {
            return Read<FoundDrop>(sim).Select(drop => (drop.EnemyId, drop.ItemId)).ToArray();
        }

        private ContentId[] Items(SimTestWorld sim)
        {
            return Read<FoundItem>(sim).Select(item => item.ItemId).ToArray();
        }

        private T[] Read<T>(SimTestWorld sim) where T : unmanaged, IBufferElementData
        {
            return sim.EntityManager.GetBuffer<T>(Lists(sim), true).AsNativeArray().ToArray();
        }

        private List<ContentId> OnTheGround(SimTestWorld sim)
        {
            return sim.Events<GroundItem>().Select(item => item.ItemId).ToList();
        }
    }
}
