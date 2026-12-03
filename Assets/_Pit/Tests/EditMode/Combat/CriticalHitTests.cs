using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    public sealed class CriticalHitTests
    {
        private const string Arena = "arena";

        [Test]
        public void Crit_ChanceZero_NeverCrits_DrawsNoRandom()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);
            var randomState = sim.GetSingleton<SimRandom>().Value.state;

            for (int i = 0; i < 5; i++)
            {
                sim.OrderSkill(hero, "slash", king);
                sim.Tick(10);
            }

            Assert.That(Hp(sim, king), Is.EqualTo(120 - 5 * 10), "slash: attack 12 - defense 2, never doubled");
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomState));
        }

        [Test]
        public void Crit_ChanceFull_DamageTimesPower()
        {
            using var sim = NewSim(WarriorCrits(basic: (1000, 250)));
            var hero = Solo(sim);
            var king = SpawnKing(sim);
            var randomState = sim.GetSingleton<SimRandom>().Value.state;

            sim.OrderSkill(hero, "slash", king);
            sim.Tick();

            Assert.That(Hp(sim, king), Is.EqualTo(120 - 25), "10 * 250 / 100");
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomState), "a sure crit draws nothing");
        }

        [Test]
        public void Crit_UsesThePairOfTheAttack()
        {
            using var sim = NewSim(WarriorCrits(magic: (1000, 200)));
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            Assert.That(HitFor(sim, hero, "slash", king), Is.EqualTo(10), "basic attack: no basic crit chance");
            Assert.That(HitFor(sim, hero, "whirlwind", king), Is.EqualTo(16), "physical: 12 * 150% - 2, no physical crit chance");
            Assert.That(HitFor(sim, hero, "spark", king), Is.EqualTo(20), "magic: 10, doubled");
        }

        [Test]
        public void Crit_PhysicalSkill_UsesPhysicalPair()
        {
            using var sim = NewSim(WarriorCrits(physical: (1000, 300)));
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            Assert.That(HitFor(sim, hero, "slash", king), Is.EqualTo(10));
            Assert.That(HitFor(sim, hero, "spark", king), Is.EqualTo(10));
            Assert.That(HitFor(sim, hero, "whirlwind", king), Is.EqualTo(48), "16 * 300 / 100");
        }

        [Test]
        public void Crit_BasicAttackUsesBasicPairWhateverItsKind()
        {
            var magicSlash = WarriorCrits(magic: (1000, 200));
            magicSlash.Skills.Find(skill => skill.Key == "slash").DamageKind = SkillDamageKind.Magic;
            using (var sim = NewSim(magicSlash))
            {
                var hero = Solo(sim);
                Assert.That(HitFor(sim, hero, "slash", SpawnKing(sim)), Is.EqualTo(10), "a magic basic attack ignores the magic pair");
            }

            var basicCrits = WarriorCrits(basic: (1000, 200));
            basicCrits.Skills.Find(skill => skill.Key == "slash").DamageKind = SkillDamageKind.Magic;
            using (var sim = NewSim(basicCrits))
            {
                var hero = Solo(sim);
                Assert.That(HitFor(sim, hero, "slash", SpawnKing(sim)), Is.EqualTo(20));
            }
        }

        [Test]
        public void EnemyBasicAttack_UsesEnemyCritStats()
        {
            var content = new TestContent().Create();
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            rat.Stats.BasicCritChance = 1000;
            rat.Stats.BasicCritPower = 200;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var ratUnit = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.Tick();

            sim.OrderSkill(ratUnit, "bite", hero);
            sim.Tick();

            Assert.That(Hp(sim, hero), Is.EqualTo(96), "bite: (6 - 4) * 2");
        }

        [Test]
        public void Crit_HealsNeverCrit()
        {
            using var sim = NewSim(WarriorCrits(basic: (1000, 200), physical: (1000, 200), magic: (1000, 200)));
            var hero = Solo(sim);
            sim.EntityManager.SetComponentData(hero, new Health { Current = 50 });

            sim.OrderSkill(hero, "second_wind", hero);
            sim.Tick();

            Assert.That(Hp(sim, hero), Is.EqualTo(80), "30% of 100, not doubled");
        }

        [Test]
        public void Crit_SameSeed_SameDamageSeries()
        {
            var first = DamageSeries(seed: 7);
            var second = DamageSeries(seed: 7);

            Assert.That(second, Is.EqualTo(first));
            Assert.That(first, Is.All.EqualTo(10).Or.EqualTo(20));
            Assert.That(first, Has.Member(10).And.Member(20), "the seed gives both normal hits and crits");
        }

        [Test]
        public void LevelGrowth_IncludesCritStats()
        {
            var baseStats = new StatBlock { BasicCritChance = 50, MagicCritPower = 200 };
            var growth = new StatBlock { BasicCritChance = 5, PhysicalCritChance = 2, MagicCritPower = 10 };

            var stats = new TestConfig().CreateLevelingRules().CalculateBaseStats(baseStats, growth, 3);

            Assert.That((stats.BasicCritChance, stats.PhysicalCritChance, stats.MagicCritPower), Is.EqualTo((60, 4, 220)));
        }

        private List<int> DamageSeries(uint seed)
        {
            using var sim = NewSim(WarriorCrits(basic: (500, 200)), seed);
            var hero = Solo(sim);
            var king = SpawnKing(sim);
            var series = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                series.Add(HitFor(sim, hero, "slash", king));
            }

            return series;
        }

        /// <summary>Orders the skill, runs the tick it hits in and returns the damage dealt; then waits out its cooldown.</summary>
        private int HitFor(SimTestWorld sim, Entity user, string skillKey, Entity target)
        {
            int before = Hp(sim, target);
            sim.OrderSkill(user, skillKey, target);
            sim.Tick();
            int damage = before - Hp(sim, target);
            sim.Tick(100);
            return damage;
        }

        /// <summary>Test content whose warrior has the given crit (chance permille, power percent) pairs; the rest stay 0.</summary>
        private ContentDefinitions WarriorCrits((int chance, int power) basic = default, (int chance, int power) physical = default, (int chance, int power) magic = default)
        {
            var content = new TestContent().Create();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.BaseStats.BasicCritChance = basic.chance;
            warrior.BaseStats.BasicCritPower = basic.power;
            warrior.BaseStats.PhysicalCritChance = physical.chance;
            warrior.BaseStats.PhysicalCritPower = physical.power;
            warrior.BaseStats.MagicCritChance = magic.chance;
            warrior.BaseStats.MagicCritPower = magic.power;
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions content, uint seed = 1)
        {
            var sim = new SimTestWorld(content, seed);
            sim.DisableDecisions();
            return sim;
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        /// <summary>A rat king (120 HP, defense 2) next to the hero, with its own AI switched off like the hero's.</summary>
        private Entity SpawnKing(SimTestWorld sim)
        {
            return sim.SpawnEnemy("rat_king", Arena, new float2(2.5f, 1.5f));
        }

        private int Hp(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }
    }
}
