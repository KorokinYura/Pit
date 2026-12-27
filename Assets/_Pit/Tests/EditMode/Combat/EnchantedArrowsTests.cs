using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// The arcane archer's Enchanted arrows (Plan 07 M1 Task 4) and its stat, ShotMagic, on the shipped content. In the arena
    /// the archer stands at the entry (1.5, 1.5) with a Short bow, its base stats neutral: 30 physical and 12 magic attack, so its
    /// bow's own shot deals 75 (250%) and Enchanted arrows adds 7.2 (60% of 12). It crits only where a test says so, the rats have 100 000 health, no
    /// defense and stand still, 10 ticks make a second and no mana comes back.
    /// </summary>
    public sealed class EnchantedArrowsTests
    {
        private const string Arena = "arena";
        private const int RatHealth = 100_000;
        private const int Second = 10;
        /// <summary>In hundredths of a point, as the other damages here: 250% of the Short bow's 30 attack.</summary>
        private const int PlainShot = 7500;
        /// <summary>60% of its 12 magic attack on top.</summary>
        private const int EnchantedShot = PlainShot + 720;
        private const string EnchantedArrows = ArcaneArcherContent.EnchantedArrows;
        private const string RustySword = "rusty_sword";
        private const string Slash = "slash";

        [Test]
        public void On_ShotCarriesMagicPart()
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);
            Assert.That(StatsOf(sim, archer).MagicAttack, Is.EqualTo(12), "precondition");

            sim.SwitchToggle(archer, EnchantedArrows, true);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(DamageOf(sim, archer, BowContent.Shot), Is.EqualTo(EnchantedShot));
        }

        [Test]
        public void Off_PlainShot()
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);
            sim.SwitchToggle(archer, EnchantedArrows, true);
            Assert.That(StatsOf(sim, archer).ShotMagic, Is.EqualTo(60), "precondition");

            sim.SwitchToggle(archer, EnchantedArrows, false);

            Assert.That(DamageOf(sim, archer, BowContent.Shot), Is.EqualTo(PlainShot));
        }

        /// <summary>Each part meets its own defense, which leaves the other part alone.</summary>
        [TestCase(100, 200, PlainShot + 360)]
        [TestCase(100, 1000, PlainShot + 72)]
        [TestCase(200, 100, 3750 + 720)]
        [TestCase(1000, 100, 750 + 720)]
        public void MagicDefense_LowersOnlyItsPart(int defense, int magicDefense, int damage)
        {
            var content = Content();
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            rat.Stats.Defense = defense;
            rat.Stats.MagicDefense = magicDefense;
            using var sim = NewSim(content);
            var archer = SendArcher(sim);

            sim.SwitchToggle(archer, EnchantedArrows, true);

            Assert.That(DamageOf(sim, archer, BowContent.Shot), Is.EqualTo(damage));
        }

        /// <summary>The whole hit, its magic part too, crits by the basic pair; the magic pair, sure to crit here with three times the damage, has no say.</summary>
        [TestCase(1000, 2 * EnchantedShot)]
        [TestCase(0, EnchantedShot)]
        public void WholeHit_CritsAsBasicAttack(int basicCritChance, int damage)
        {
            var content = Content();
            var stats = ArcherOf(content);
            (stats.BaseStats.BasicCritChance, stats.BaseStats.BasicCritPower) = (basicCritChance, 200);
            (stats.BaseStats.MagicCritChance, stats.BaseStats.MagicCritPower) = (1000, 300);
            using var sim = NewSim(content);
            var archer = SendArcher(sim);

            sim.SwitchToggle(archer, EnchantedArrows, true);

            Assert.That(DamageOf(sim, archer, BowContent.Shot), Is.EqualTo(damage));
        }

        /// <summary>A skill that flies has its own magic percent and nothing on top: 200% of 30 and 150% of 12, on or off.</summary>
        [Test]
        public void SkillShots_Unchanged([Values] bool isOn)
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);

            sim.SwitchToggle(archer, EnchantedArrows, isOn);

            Assert.That(StatsOf(sim, archer).ShotMagic, Is.EqualTo(isOn ? 60 : 0), "precondition");
            Assert.That(DamageOf(sim, archer, ArcherContent.ArcaneArrow), Is.EqualTo(6000 + 1800));
        }

        [Test]
        public void BowOff_Sleeps_SwordHasNoMagicPart_BowOn_Wakes()
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);
            sim.SwitchToggle(archer, EnchantedArrows, true);
            Assert.That(IsAsleep(sim, archer), Is.False, "precondition");

            sim.Equip(archer, RustySword, MainHand);
            sim.Tick(2);
            Assert.That((IsAsleep(sim, archer), StatsOf(sim, archer).ShotMagic), Is.EqualTo((true, 0)));
            Assert.That(DamageOf(sim, archer, Slash, distance: 0.9f), Is.EqualTo(PointReads.Hundredths(StatsOf(sim, archer).Attack)), "100% of the physical attack");

            sim.Equip(archer, BowContent.ShortBow, MainHand);
            sim.Tick(2);
            Assert.That((IsAsleep(sim, archer), StatsOf(sim, archer).ShotMagic), Is.EqualTo((false, 60)));
            Assert.That(DamageOf(sim, archer, BowContent.Shot), Is.EqualTo(EnchantedShot));
        }

        /// <summary>The stat is for shots: a blow doesn't have the part even while the stat is there, here from the bare effect.</summary>
        [Test]
        public void SwordBlow_WithTheStat_NoMagicPart()
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);
            sim.Equip(archer, RustySword, MainHand);
            sim.LandEffect(archer, ArcaneArcherContent.EnchantedArrowsEffect);
            Assert.That(StatsOf(sim, archer).ShotMagic, Is.EqualTo(60), "precondition");

            Assert.That(DamageOf(sim, archer, Slash, distance: 0.9f), Is.EqualTo(PointReads.Hundredths(StatsOf(sim, archer).Attack)));
        }

        /// <summary>The shooter's stats are fixed when the arrow leaves (Yura, 2026-12-22).</summary>
        [Test]
        public void ArrowInFlight_KeepsItsPart()
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));
            sim.SwitchToggle(archer, EnchantedArrows, true);
            sim.OrderSkill(archer, BowContent.Shot, rat);
            for (int i = 0; i < Second && sim.CountEntitiesWith<Projectile>() == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.EqualTo(1), "precondition: it left");

            sim.SwitchToggle(archer, EnchantedArrows, false);
            Assert.That((StatsOf(sim, archer).ShotMagic, HealthOf(sim, rat)), Is.EqualTo((0, PointReads.Hundredths(RatHealth))), "precondition: off, and the arrow still flies");
            sim.Tick(Second);

            Assert.That(PointReads.Hundredths(RatHealth) - HealthOf(sim, rat), Is.EqualTo(EnchantedShot));
        }

        /// <summary>Half a point a second; what can't be paid any more puts it to sleep, and the shots are plain again.</summary>
        [Test]
        public void DrainsMana_SleepsAtZero()
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);
            sim.SwitchToggle(archer, EnchantedArrows, true);
            sim.SetMana(archer, 1);

            sim.Tick(Second);
            Assert.That((ManaOf(sim, archer), IsAsleep(sim, archer)), Is.EqualTo(((0, 50), false)));
            sim.Tick(Second);
            Assert.That((ManaOf(sim, archer), IsAsleep(sim, archer)), Is.EqualTo(((0, 0), false)));
            sim.Tick(Second);
            Assert.That((IsAsleep(sim, archer), StatsOf(sim, archer).ShotMagic), Is.EqualTo((true, 0)));

            Assert.That(DamageOf(sim, archer, BowContent.Shot), Is.EqualTo(PlainShot));
        }

        /// <summary>The effect at 130%: 78% of 12 magic attack.</summary>
        [Test]
        public void Level3_Stronger()
        {
            using var sim = NewSim(Content());
            var archer = SendArcher(sim);
            sim.SetKnownLevel(archer, EnchantedArrows, 3);

            sim.SwitchToggle(archer, EnchantedArrows, true);

            Assert.That(StatsOf(sim, archer).ShotMagic, Is.EqualTo(78));
            Assert.That(DamageOf(sim, archer, BowContent.Shot), Is.EqualTo(PlainShot + 936));
        }

        private int MainHand => default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);

        private SimTestWorld NewSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, decisions: false, enemyDecisions: false);
        }

        /// <summary>
        /// The shipped content on the test maps: rats that a hit deals its attack to, and the arcane archer without the crits
        /// its shots use.
        /// </summary>
        private ContentDefinitions Content()
        {
            var content = new ShippedContent().CreateOnTestMaps(RatHealth);
            var archer = ArcherOf(content);
            archer.BaseStats.BasicCritChance = 0;
            archer.BaseStats.MagicCritChance = 0;
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.Defense, rat.Stats.MagicDefense) = (100, 100);
            return content;
        }

        private ClassDefinition ArcherOf(ContentDefinitions content)
        {
            return content.Classes.Find(characterClass => characterClass.Key == ArcaneArcherContent.ArcaneArcher);
        }

        /// <summary>An arcane archer in the arena that knows Enchanted arrows and has it on its bar, switched off.</summary>
        private Entity SendArcher(SimTestWorld sim)
        {
            var archer = sim.HireAfterStarter("archer", ArcaneArcherContent.ArcaneArcher);
            sim.SetKnownLevel(archer, EnchantedArrows, 1);
            sim.PutOnBar(archer, 2, EnchantedArrows);
            sim.SendGroup(sim.CreateGroup(archer), Arena);
            sim.Tick();
            return archer;
        }

        /// <summary>What one use of the skill takes, in hundredths, from a new rat so many tiles away, center to center.</summary>
        private int DamageOf(SimTestWorld sim, Entity archer, string skill, float distance = 3f)
        {
            var rat = sim.SpawnEnemy("rat", Arena, new float2(1.5f + distance, 1.5f));
            sim.Tick();
            sim.OrderSkill(archer, skill, rat);
            sim.Tick(12);
            return PointReads.Hundredths(RatHealth) - HealthOf(sim, rat);
        }

        private bool IsAsleep(SimTestWorld sim, Entity archer)
        {
            return sim.EntityManager.GetBuffer<ActiveToggle>(archer, true).AsNativeArray().ToArray().Single().IsAsleep;
        }

        private StatBlock StatsOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthInHundredths(unit);
        }

        private (int Current, int Fraction) ManaOf(SimTestWorld sim, Entity unit)
        {
            var mana = sim.EntityManager.GetComponentData<Mana>(unit);
            return (mana.Current, mana.Fraction);
        }
    }
}
