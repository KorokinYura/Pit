using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Roster
{
    public sealed class ActiveCharacterLimitTests
    {
        [Test]
        public void Limit_StartsFromConfig()
        {
            using var sim = new SimTestWorld();
            var config = sim.GetSingleton<SimConfig>();
            config.StartingActiveCharacterLimit = 7;
            sim.SetSingleton(config);

            sim.Tick();

            Assert.That(sim.ActiveCharacterLimit, Is.EqualTo(7));
        }

        [Test]
        public void CreateGroup_OverLimit_Rejected()
        {
            using var sim = Started();
            sim.ActiveCharacterLimit = 2;
            var heroes = Enumerable.Range(0, 3).Select(i => sim.Hire($"c{i}", "warrior")).ToArray();

            var allowed = sim.CreateGroup(heroes[0], heroes[1]);
            var rejected = sim.CreateGroup(heroes[2]);

            Assert.That(allowed, Is.Not.EqualTo(Entity.Null));
            Assert.That(rejected, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void QuestReward_RaisesLimit()
        {
            using var sim = Started();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            sim.TakeQuest("rat_hunt");
            Kill(sim, hero, "rat", "field", 3);
            sim.TurnInQuest("rat_hunt");
            sim.TakeQuest("king_slayer");
            Kill(sim, hero, "rat_king", "field", 1);

            sim.TurnInQuest("king_slayer");

            Assert.That(sim.ActiveCharacterLimit, Is.EqualTo(5));
            Assert.That(CountInStash(sim, "long_sword_blade"), Is.EqualTo(1));
            var others = Enumerable.Range(0, 4).Select(i => sim.Hire($"c{i}", "warrior")).ToArray();
            Assert.That(sim.CreateGroup(others), Is.Not.EqualTo(Entity.Null), "five characters fit now");
        }

        private int CountInStash(SimTestWorld sim, string itemKey)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray().Where(slot => slot.ItemId == new ContentId(itemKey)).Sum(slot => slot.Count);
        }

        private SimTestWorld Started()
        {
            var sim = new SimTestWorld();
            try
            {
                sim.Tick();
                sim.DisableDecisions();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        private void Kill(SimTestWorld sim, Entity killer, string enemyKey, string locationKey, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var enemy = sim.SpawnEnemy(enemyKey, locationKey, new float2(3.5f + i, 5.5f));
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = enemy, Source = killer, Amount = PointReads.Hundredths(10000) });
            }

            sim.Tick();
        }
    }
}
