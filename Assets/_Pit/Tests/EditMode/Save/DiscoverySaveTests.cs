using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Save
{
    /// <summary>The enemies met, their kills and drops and the items found in a save, and a save from before the wiki.</summary>
    public sealed class DiscoverySaveTests
    {
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Tail = "rat_tail";
        private const string Cap = "leather_cap";
        private const string Shield = "wooden_shield";
        private const string Sword = "iron_sword";
        private const string Gone = "gone_from_content";

        private readonly SaveWriter _writer = new SaveWriter();
        private readonly SaveSerializer _serializer = new SaveSerializer();
        private readonly SaveLoader _loader = new SaveLoader();

        /// <summary>The world lists them from the highest id down, so the order in the save is the writer's.</summary>
        [Test]
        public void RoundTrip_KeepsAllThree()
        {
            var enemies = new[] { (Id: Id(Rat), Kills: 12), (Id: Id(King), Kills: 0) }.OrderByDescending(enemy => enemy.Id).ToArray();
            var items = new[] { Id(Tail), Id(Cap), Id(Sword) }.OrderByDescending(id => id).ToArray();
            var drops = enemies.SelectMany(enemy => items.Take(2).Select(item => (Enemy: enemy.Id, Item: item))).ToArray();
            var save = SaveOf(original =>
            {
                original.Hire("a", "warrior");
                foreach (var (id, kills) in enemies)
                {
                    ListOf<MetEnemy>(original).Add(new MetEnemy { EnemyId = new ContentId(id), Kills = kills });
                }

                foreach (var (enemy, item) in drops)
                {
                    ListOf<FoundDrop>(original).Add(new FoundDrop { EnemyId = new ContentId(enemy), ItemId = new ContentId(item) });
                }

                foreach (int item in items)
                {
                    ListOf<FoundItem>(original).Add(new FoundItem { ItemId = new ContentId(item) });
                }
            });
            AssertHolds(save, enemies.Reverse(), drops.Reverse(), items.Reverse());

            using var sim = Loaded(_serializer.Serialize(save), new TestContent().Create(), out var report);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            AssertHolds(_writer.Write(sim.World), enemies.Reverse(), drops.Reverse(), items.Reverse());
        }

        /// <summary>Review Focus 1: with full bags, what the bag, the equipment and the stash hold opens by itself; no kill is made up.</summary>
        [Test]
        public void OldSave_MeetsNobody_AndOpensWhatItHolds()
        {
            var save = SaveOf(original =>
            {
                var hero = original.Hire("a", "warrior");
                var bag = original.InventoryOf(hero);
                for (int slot = 0; slot < original.EntityManager.GetBuffer<InventorySlot>(hero).Length; slot++)
                {
                    original.Put(bag, slot, slot == 0 ? Cap : Tail, 1);
                }

                original.Equip(hero, Shield, 1);
                original.Put(original.InventoryOf(original.Stash), 0, Sword, 1);
            });
            var json = JObject.Parse(_serializer.Serialize(save));
            foreach (string field in new[] { nameof(SaveGame.MetEnemies), nameof(SaveGame.FoundDrops), nameof(SaveGame.FoundItems) })
            {
                Assert.That(json.Remove(field), Is.True, $"precondition: {field} is written, empty too");
            }

            using var sim = Loaded(json.ToString(), new TestContent().Create(), out var report);
            sim.Tick();

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(Met(sim), Is.Empty);
            Assert.That(Drops(sim), Is.Empty);
            Assert.That(Items(sim), Is.EquivalentTo(new[] { Id(Cap), Id(Tail), Id(Shield), Id(Sword) }));
        }

        /// <summary>Without a character it begins a new game, whatever it lists.</summary>
        [Test]
        public void SaveWithoutCharacters_OpensNothing()
        {
            var save = new SaveGame
            {
                RandomState = 1,
                MetEnemies = new List<MetEnemyRecord> { Enemy(Rat, 2) },
                FoundDrops = new List<FoundDropRecord> { Drop(Rat, Tail) },
                FoundItems = new List<int> { Id(Tail) },
            };

            using var sim = Loaded(_serializer.Serialize(save), new TestContent().Create(), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(Met(sim), Is.Empty);
            Assert.That(Drops(sim), Is.Empty);
            Assert.That(Items(sim), Is.Empty);
        }

        [Test]
        public void UnknownEnemyOrItem_IsSkippedWithAWarning()
        {
            var save = SaveOf(original => original.Hire("a", "warrior"));
            save.MetEnemies = new List<MetEnemyRecord> { Enemy(Gone, 3), Enemy(Rat, 2) };
            save.FoundDrops = new List<FoundDropRecord> { Drop(Gone, Tail), Drop(Rat, Gone), Drop(Rat, Tail) };
            save.FoundItems = new List<int> { Id(Gone), Id(Tail) };

            using var sim = Loaded(_serializer.Serialize(save), new TestContent().Create(), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(4).And.All.Contains(Id(Gone).ToString()));
            Assert.That(Met(sim), Is.EqualTo(new[] { (Id(Rat), 2) }));
            Assert.That(Drops(sim), Is.EqualTo(new[] { (Id(Rat), Id(Tail)) }));
            Assert.That(Items(sim), Is.EqualTo(new[] { Id(Tail) }));
        }

        [Test]
        public void EmptyEntry_IsSkippedWithAWarning()
        {
            var save = SaveOf(original => original.Hire("a", "warrior"));
            save.MetEnemies = new List<MetEnemyRecord> { null!, Enemy(Rat, 2) };
            save.FoundDrops = new List<FoundDropRecord> { null!, Drop(Rat, Tail) };

            using var sim = Loaded(_serializer.Serialize(save), new TestContent().Create(), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(2));
            Assert.That(Met(sim), Is.EqualTo(new[] { (Id(Rat), 2) }));
            Assert.That(Drops(sim), Is.EqualTo(new[] { (Id(Rat), Id(Tail)) }));
        }

        /// <summary>Beside today's item, or beside another that it took over as well; the rat king's line has no other to meet.</summary>
        [Test]
        public void FormerItem_OpensAsTodaysOne_Once([Values(Sword, "older_sword")] string other, [Values] bool isFormerFirst)
        {
            const string former = "old_sword";
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == Sword).FormerKeys.AddRange(new[] { former, "older_sword" });
            var (first, second) = isFormerFirst ? (former, other) : (other, former);
            var save = SaveOf(original => original.Hire("a", "warrior"));
            save.FoundDrops = new List<FoundDropRecord> { Drop(Rat, first), Drop(Rat, second), Drop(King, former) };
            save.FoundItems = new List<int> { Id(first), Id(second) };

            using var sim = Loaded(_serializer.Serialize(save), content, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(Drops(sim), Is.EquivalentTo(new[] { (Id(Rat), Id(Sword)), (Id(King), Id(Sword)) }));
            Assert.That(Items(sim), Is.EqualTo(new[] { Id(Sword) }));
        }

        [Test]
        public void NegativeKills_LoadAsZero_WithAWarning()
        {
            var save = SaveOf(original => original.Hire("a", "warrior"));
            save.MetEnemies = new List<MetEnemyRecord> { Enemy(Rat, -5) };

            using var sim = Loaded(_serializer.Serialize(save), new TestContent().Create(), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(1).And.All.Contains("-5"));
            Assert.That(Met(sim), Is.EqualTo(new[] { (Id(Rat), 0) }));
        }

        [Test]
        public void RepeatedEntry_KeepsTheFirst_WithAWarning()
        {
            var save = SaveOf(original => original.Hire("a", "warrior"));
            save.MetEnemies = new List<MetEnemyRecord> { Enemy(Rat, 2), Enemy(Rat, 9) };
            save.FoundDrops = new List<FoundDropRecord> { Drop(Rat, Tail), Drop(Rat, Cap), Drop(Rat, Tail) };
            save.FoundItems = new List<int> { Id(Tail), Id(Cap), Id(Tail) };

            using var sim = Loaded(_serializer.Serialize(save), new TestContent().Create(), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(3));
            Assert.That(Met(sim), Is.EqualTo(new[] { (Id(Rat), 2) }));
            Assert.That(Drops(sim), Is.EqualTo(new[] { (Id(Rat), Id(Tail)), (Id(Rat), Id(Cap)) }));
            Assert.That(Items(sim), Is.EqualTo(new[] { Id(Tail), Id(Cap) }));
        }

        private SaveGame SaveOf(Action<SimTestWorld> fill)
        {
            using var original = new SimTestWorld(ticks: 1);
            fill(original);
            return _writer.Write(original.World);
        }

        private SimTestWorld Loaded(string json, ContentDefinitions content, out SaveLoadReport report)
        {
            var sim = new SimTestWorld(content, ticks: 1);
            try
            {
                report = _loader.Load(sim.World, _serializer.Deserialize(json));
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private void AssertHolds(SaveGame save, IEnumerable<(int Id, int Kills)> enemies, IEnumerable<(int Enemy, int Item)> drops, IEnumerable<int> items)
        {
            Assert.That(save.MetEnemies?.Select(met => (met.EnemyId, met.Kills)), Is.EqualTo(enemies));
            Assert.That(save.FoundDrops?.Select(drop => (drop.EnemyId, drop.ItemId)), Is.EqualTo(drops));
            Assert.That(save.FoundItems, Is.EqualTo(items));
        }

        private (int Enemy, int Kills)[] Met(SimTestWorld sim)
        {
            return ListOf<MetEnemy>(sim).AsNativeArray().Select(met => (met.EnemyId.Value, met.Kills)).ToArray();
        }

        private (int Enemy, int Item)[] Drops(SimTestWorld sim)
        {
            return ListOf<FoundDrop>(sim).AsNativeArray().Select(drop => (drop.EnemyId.Value, drop.ItemId.Value)).ToArray();
        }

        private int[] Items(SimTestWorld sim)
        {
            return ListOf<FoundItem>(sim).AsNativeArray().Select(item => item.ItemId.Value).ToArray();
        }

        private DynamicBuffer<T> ListOf<T>(SimTestWorld sim) where T : unmanaged, IBufferElementData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Discoveries>());
            return sim.EntityManager.GetBuffer<T>(query.GetSingletonEntity());
        }

        private MetEnemyRecord Enemy(string key, int kills)
        {
            return new MetEnemyRecord { EnemyId = Id(key), Kills = kills };
        }

        private FoundDropRecord Drop(string enemy, string item)
        {
            return new FoundDropRecord { EnemyId = Id(enemy), ItemId = Id(item) };
        }

        private int Id(string key)
        {
            return new ContentId(key).Value;
        }
    }
}
