using System;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// Autobattle spends mana on a looped buff only with a target to attack or a living enemy within LootSafeRadius (Plan 06
    /// M4). A hero alone at the arena entry (1.5, 1.5), its body 0.3 wide in radius, an empty skill bar the test fills, 50
    /// mana; Battle cry costs 12 (it is free in the test content); enemies stand still.
    /// </summary>
    public sealed class CostlyBuffAutobattleTests
    {
        private const string BattleCry = "battle_cry";
        private const string BattleCryEffect = "battle_cry_fx";
        private const string SecondWind = "second_wind";
        private const int Cost = 12;
        private const int StartMana = 50;
        private const int Ticks = 20;
        /// <summary>A search distance shorter than LootSafeRadius, so an enemy can be near without being a target.</summary>
        private const float SmallRadius = 3f;

        [TestCase(SkillTarget.Self)]
        [TestCase(SkillTarget.Group)]
        [TestCase(SkillTarget.Ally)]
        public void NoEnemy_CostlyBuff_NotUsed(SkillTarget target)
        {
            using var sim = World(cry => cry.Target = target);
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);

            Decide(sim, Ticks);

            AssertCryNotUsed(sim, hero);
        }

        /// <summary>The target may be farther than LootSafeRadius: the hero walks to it with the buff on.</summary>
        [TestCase(SkillTarget.Self)]
        [TestCase(SkillTarget.Group)]
        [TestCase(SkillTarget.Ally)]
        public void Target_CostlyBuff_Used(SkillTarget target)
        {
            using var sim = World(cry => cry.Target = target);
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            // Edge distance 6.4.
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 1.5f));
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.LessThan(6.4f), "precondition: the rat is beyond LootSafeRadius");

            Decide(sim, 2);

            AssertCryUsed(sim, hero);
        }

        [Test]
        public void NoTarget_LivingEnemyWithinSafeRadius_Used()
        {
            using var sim = World();
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            SpawnRatOutOfSearch(sim, hero);

            Decide(sim, 2);

            AssertCryUsed(sim, hero);
        }

        /// <summary>A calm passive enemy keeps nobody from loot, but it is near enough for the buff.</summary>
        [Test]
        public void NoTarget_CalmPassiveWithinSafeRadius_Used()
        {
            using var sim = World(configureRat: rat => rat.Temperament = Temperament.Passive);
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            SpawnRatOutOfSearch(sim, hero);

            Decide(sim, 2);

            AssertCryUsed(sim, hero);
        }

        /// <summary>One the hero spares on its way to loot is no reason to buff, a target or not; once the loot is picked up it is.</summary>
        [Test]
        public void CalmPassiveNear_OnWayToLoot_NotUsedBefore([Values] bool isTarget)
        {
            using var sim = World(configureRat: rat => rat.Temperament = Temperament.Passive);
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            SpawnRatOutOfSearch(sim, hero);
            if (isTarget)
            {
                sim.SetSearchRadius(hero, 12f);
            }

            sim.DropItem("rat_tail", 1, "arena", new float2(1.5f, 3.5f));

            Decide(sim, 1);
            for (int tick = 0; tick < Ticks && sim.CountOf(hero, "rat_tail") == 0; tick++)
            {
                AssertCryNotUsed(sim, hero);
                sim.Tick();
            }

            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
            sim.Tick(2);
            AssertCryUsed(sim, hero);
        }

        [Test]
        public void NoTarget_EnemyOutsideSafeRadius_NotUsed()
        {
            using var sim = World();
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            sim.SetSearchRadius(hero, SmallRadius);
            // Edge distance 6.4.
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 1.5f));
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.LessThan(6.4f), "precondition: the rat is beyond LootSafeRadius");

            Decide(sim, Ticks);

            AssertCryNotUsed(sim, hero);
        }

        [Test]
        public void NoTarget_DeadEnemyWithinSafeRadius_NotUsed()
        {
            using var sim = World();
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            // It stays in the location, dead.
            sim.DisableSystem<EnemyDeathSystem>();
            var rat = SpawnRatOutOfSearch(sim, hero);
            sim.EntityManager.SetComponentEnabled<Dead>(rat, true);

            Decide(sim, Ticks);

            Assert.That(sim.EntityManager.Exists(rat), Is.True, "precondition: the dead rat is still there");
            AssertCryNotUsed(sim, hero);
        }

        /// <summary>The cost is the one of the level the hero knows the buff at: free at level 1, costly at level 2.</summary>
        [Test]
        public void NoEnemy_CostAtKnownLevel_Counts([Values(1, 2)] int level)
        {
            using var sim = World(cry =>
            {
                cry.ManaCost = 0;
                cry.Raises.Add(new SkillLevelDefinition { Level = 2, CooldownTicks = cry.CooldownTicks, EffectPowerPercent = 110, ManaCost = Cost });
            });
            var hero = HeldHero(sim);
            sim.SetKnownLevel(hero, BattleCry, level);
            Loop(sim, hero, 0, BattleCry);

            Decide(sim, 2);

            Assert.That(HasCry(sim, hero), Is.EqualTo(level == 1));
            Assert.That(ManaOf(sim, hero), Is.EqualTo(StartMana));
        }

        [Test]
        public void NoEnemy_FreeBuff_Used()
        {
            using var sim = World(cry => cry.ManaCost = 0);
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);

            Decide(sim, 2);

            Assert.That(HasCry(sim, hero), Is.True);
        }

        [Test]
        public void NoEnemy_LoopedBuffPotion_Used()
        {
            using var sim = World();
            var hero = HeldHero(sim);
            sim.SetSkillBarSlot(hero, 0, null, "rage_potion", true);
            sim.Give(hero, "rage_potion", 1);

            Decide(sim, 2);

            Assert.That(sim.CountOf(hero, "rage_potion"), Is.Zero);
        }

        /// <summary>A costly heal, or mana restore, below its threshold is used with no enemy, one that carries a buff too.</summary>
        [Test]
        public void NoEnemy_CostlyRestore_Used([Values] bool isHeal, [Values] bool carriesBuff)
        {
            using var sim = World(configureSecondWind: wind =>
            {
                wind.ManaCost = Cost;
                wind.HealPercent = isHeal ? 30 : 0;
                wind.ManaPercent = isHeal ? 0 : 30;
                wind.Effect = carriesBuff ? BattleCryEffect : wind.Effect;
            });
            var hero = HeldHero(sim);
            sim.SetKnownLevel(hero, SecondWind, 1);
            Loop(sim, hero, 0, SecondWind);
            sim.EntityManager.SetHealth(hero, 10);
            sim.SetMana(hero, 20);

            Decide(sim, 3);

            Assert.That(new ExclusiveBuffStage(sim).IsReady(hero, SecondWind), Is.False);
        }

        [Test]
        public void NoEnemy_CostlyBuffByHand_Used()
        {
            using var sim = World();
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 0, SkillId = new ContentId(BattleCry) });

            Decide(sim, 2);

            AssertCryUsed(sim, hero);
        }

        /// <summary>Review focus 2: the buff passed over leaves the decision to the next looped skill in the same tick.</summary>
        [Test]
        public void NoEnemy_CostlyBuffPassedOver_NextLoopedSkillUsed()
        {
            using var sim = World();
            var hero = HeldHero(sim);
            sim.SetKnownLevel(hero, SecondWind, 1);
            Loop(sim, hero, 0, BattleCry);
            Loop(sim, hero, 1, SecondWind);
            sim.EntityManager.SetHealth(hero, 10);

            Decide(sim, 1);

            Assert.That(new ExclusiveBuffStage(sim).IsReady(hero, SecondWind), Is.False, "the next looped skill is used in the first decision");
            AssertCryNotUsed(sim, hero);
        }

        /// <summary>Review focus 2: the hero doesn't stand still for the buff passed over, it goes for the loot.</summary>
        [Test]
        public void NoEnemy_CostlyBuffPassedOver_WalksToLoot()
        {
            using var sim = World();
            var hero = HeldHero(sim);
            Loop(sim, hero, 0, BattleCry);
            sim.DropItem("rat_tail", 1, "arena", new float2(3.5f, 1.5f));

            Decide(sim, Ticks);

            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
            AssertCryNotUsed(sim, hero);
        }

        private SimTestWorld World(Action<SkillDefinition>? configureCry = null, Action<SkillDefinition>? configureSecondWind = null, Action<EnemyDefinition>? configureRat = null)
        {
            var content = new TestContent().Create();
            var cry = content.Skills.Find(skill => skill.Key == BattleCry);
            cry.ManaCost = Cost;
            configureCry?.Invoke(cry);
            configureSecondWind?.Invoke(content.Skills.Find(skill => skill.Key == SecondWind));
            configureRat?.Invoke(content.Enemies.Find(enemy => enemy.Key == "rat"));
            return new SimTestWorld(content, decisions: false);
        }

        /// <summary>The hero in the arena with nothing on its skill bar; no decision is made until Decide.</summary>
        private Entity HeldHero(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                bar[slot] = default;
            }

            sim.SetMana(hero, StartMana);
            return hero;
        }

        /// <summary>A rat at the edge distance 3.4, beyond the hero's shortened search distance and within LootSafeRadius.</summary>
        private Entity SpawnRatOutOfSearch(SimTestWorld sim, Entity hero)
        {
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.GreaterThan(3.4f), "precondition: the rat is within LootSafeRadius");
            sim.SetSearchRadius(hero, SmallRadius);
            return sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
        }

        private void Loop(SimTestWorld sim, Entity hero, int slot, string skillKey)
        {
            sim.SetSkillBarSlot(hero, slot, skillKey, null, true);
        }

        private void Decide(SimTestWorld sim, int ticks)
        {
            sim.EnableSystem<CharacterDecisionSystem>();
            sim.Tick(ticks);
        }

        private void AssertCryUsed(SimTestWorld sim, Entity hero)
        {
            Assert.That(HasCry(sim, hero), Is.True, "Battle cry is used");
            Assert.That(ManaOf(sim, hero), Is.EqualTo(StartMana - Cost));
        }

        private void AssertCryNotUsed(SimTestWorld sim, Entity hero)
        {
            Assert.That(HasCry(sim, hero), Is.False, "Battle cry is not used");
            Assert.That(ManaOf(sim, hero), Is.EqualTo(StartMana), "the mana stays");
        }

        private bool HasCry(SimTestWorld sim, Entity hero)
        {
            return new ExclusiveBuffStage(sim).LevelOf(hero, BattleCryEffect) > 0;
        }

        private int ManaOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Mana>(hero).Current;
        }
    }
}
