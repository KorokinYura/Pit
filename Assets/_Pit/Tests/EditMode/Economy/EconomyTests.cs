using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Economy
{
    public sealed class EconomyTests
    {
        [Test]
        public void Wallet_StartsWithStartingGold()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules(startingGold: 70));

            sim.Tick();

            Assert.That(sim.Gold, Is.EqualTo(70));
        }

        [Test]
        public void FirstHire_FreeWithNoGold()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());

            var hero = sim.Hire("a", "warrior");

            Assert.That(hero, Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.Gold, Is.EqualTo(0));
            Assert.That(Rejections(sim), Is.EqualTo(0));
        }

        [Test]
        public void SecondHire_NotEnoughGold_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());
            sim.Hire("a", "warrior");
            sim.Gold = 999;

            var second = sim.Hire("b", "warrior");

            Assert.That(second, Is.EqualTo(Entity.Null));
            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.Gold, Is.EqualTo(999));
        }

        [Test]
        public void SecondHire_PaysCost()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());
            sim.Hire("a", "warrior");
            sim.Gold = 1200;

            var second = sim.Hire("b", "warrior");

            Assert.That(second, Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.Gold, Is.EqualTo(200));
        }

        [Test]
        public void FirstTick_TwoHires_OnlyFirstFree()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());

            RequestHire(sim, "b");
            RequestHire(sim, "a");
            sim.Tick();

            Assert.That(sim.FindCharacter("a"), Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.FindCharacter("b"), Is.EqualTo(Entity.Null));
            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void HiresInOneTick_GoldRunsOut_FirstByNameHired()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());
            sim.Hire("a", "warrior");
            sim.Gold = 1500;

            RequestHire(sim, "c");
            RequestHire(sim, "b");
            sim.Tick();

            Assert.That(sim.FindCharacter("b"), Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.FindCharacter("c"), Is.EqualTo(Entity.Null));
            Assert.That(sim.Gold, Is.EqualTo(500));
            Assert.That(Rejections(sim), Is.EqualTo(1));
        }

        [Test]
        public void HiresInOneTick_EnoughGold_EachPays()
        {
            using var sim = new SimTestWorld();
            sim.SetSingleton(Rules());
            sim.Tick();
            sim.Gold = 1000;

            RequestHire(sim, "a");
            RequestHire(sim, "b");
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<Character>(), Is.EqualTo(2));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void FirstHire_NonStarterClass_Rejected()
        {
            using var sim = new SimTestWorld();

            Assert.That(sim.Hire("a", "cleric"), Is.EqualTo(Entity.Null));
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a starter class can be the first character."));

            Assert.That(sim.Hire("b", "warrior"), Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.Hire("c", "cleric"), Is.Not.EqualTo(Entity.Null));
        }

        [Test]
        public void SellPrice_PercentOfTotal()
        {
            Assert.That(Rules().CalculateSellPrice(40, 3), Is.EqualTo(30));
        }

        [Test]
        public void SellPrice_RoundsDown()
        {
            Assert.That(Rules().CalculateSellPrice(3, 1), Is.EqualTo(0));
        }

        [Test]
        public void SellPrice_NoOverflow()
        {
            Assert.That(Rules().CalculateSellPrice(int.MaxValue, 999), Is.EqualTo((long)int.MaxValue * 999 / 4));
        }

        [Test]
        public void CrystalYield_FollowsPrice()
        {
            Assert.That(Rules().CalculateCrystalYield(1500), Is.EqualTo(3));
            Assert.That(Rules().CalculateCrystalYield(499), Is.EqualTo(0));
        }

        [Test]
        public void DismantleYield_OnlyForItemsThatCanBeEnhanced()
        {
            Assert.That(Rules().CalculateDismantleYield(1500, 10), Is.EqualTo(3));
            Assert.That(Rules().CalculateDismantleYield(1500, 0), Is.EqualTo(0));
        }

        [Test]
        public void HireCost_FreeHiresThenCost()
        {
            var rules = Rules();
            Assert.That(rules.CalculateHireCost(0), Is.EqualTo(0));
            Assert.That(rules.CalculateHireCost(1), Is.EqualTo(1000));
            Assert.That(rules.CalculateHireCost(5), Is.EqualTo(1000));
        }

        /// <summary>The plan's authoring economy, which charges for hiring unlike TestConfig.</summary>
        private EconomyRules Rules(long startingGold = 0)
        {
            var rules = new TestConfig().CreateEconomyRules();
            rules.StartingGold = startingGold;
            rules.HireCost = 1000;
            return rules;
        }

        private void RequestHire(SimTestWorld sim, string name)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new HireCharacterRequest { Name = name, ClassId = new ContentId("warrior") });
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
