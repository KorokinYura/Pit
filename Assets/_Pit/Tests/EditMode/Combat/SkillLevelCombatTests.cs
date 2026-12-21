using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// A known skill's level in play (Plan 06 M3): the damage, heal and cooldown of a use come from the level the user
    /// knows the skill at, fixed when the swing starts. LevelledContent's strike deals 100/150/200% (a warrior's Attack is
    /// 12, a rat has 30 HP and no Defense) with cooldowns 10/8/6.
    /// </summary>
    public sealed class SkillLevelCombatTests
    {
        private const string Arena = "arena";
        private static readonly float2 RatPosition = new float2(2.5f, 1.5f);

        [Test]
        public void Skill_Level3_DamageFromLevel3()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.SetKnownLevel(hero, LevelledContent.Strike, 3);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, LevelledContent.Strike, rat);
            sim.Tick();

            Assert.That(Hp(sim, rat), Is.EqualTo(6), "30 - 12 * 200%");
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Level, Is.EqualTo(3));
        }

        /// <summary>second_wind heals 30% of max HP on level 1, 50% on level 2.</summary>
        [Test]
        public void Skill_Level2_HealFromLevel2()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.SetKnownLevel(hero, "second_wind", 2);
            sim.EntityManager.SetComponentData(hero, new Health { Current = 10 });

            sim.OrderSkill(hero, "second_wind", hero);
            sim.Tick();

            Assert.That(Hp(sim, hero), Is.EqualTo(60), "10 + 50% of 100");
        }

        [Test]
        public void Skill_Level2_CooldownFromLevel2()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.SetKnownLevel(hero, LevelledContent.Strike, 2);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, LevelledContent.Strike, rat);
            sim.Tick();

            Assert.That(ReadyTick(sim, hero, LevelledContent.Strike), Is.EqualTo(sim.CurrentTick + 8));
        }

        /// <summary>
        /// The level is fixed at the swing's start: a raise between the start and the impact changes nothing until the next
        /// swing (the raise system comes in Task 4, so the level is set directly).
        /// </summary>
        [Test]
        public void Swing_RaisedMidSwing_LandsAtStartLevel()
        {
            var content = new LevelledContent().Create();
            content.Skills.Find(skill => skill.Key == LevelledContent.Strike).ImpactTicks = 3;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            sim.SetKnownLevel(hero, LevelledContent.Strike, 1);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, LevelledContent.Strike, rat);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: mid-swing");
            sim.SetKnownLevel(hero, LevelledContent.Strike, 3);
            sim.Tick(3);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "landed");
            Assert.That(Hp(sim, rat), Is.EqualTo(18), "30 - 12 * 100%, level 1's damage");
        }

        /// <summary>
        /// An enemy has no known skills, so even a skill with levels counts at level 1 when it uses one (a rat ordered to
        /// strike: Attack 6 × 100% − the warrior's Defense 4 = 2; level 3 would deal 8).
        /// </summary>
        [Test]
        public void Enemy_SkillWithLevels_LandsAtLevelOne()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(rat, LevelledContent.Strike, hero);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Swing>(rat).Level, Is.EqualTo(1));
            Assert.That(Hp(sim, hero), Is.EqualTo(98));
        }

        /// <summary>A consumable's use counts at its item's EffectPriority, 1 unless set (ExclusiveBuffSwingTests has one set to 3).</summary>
        [Test]
        public void ItemUse_CountsAtLevelOne()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.Give(hero, "rage_potion", 1);

            sim.OrderSkill(hero, "drink_rage", hero, "rage_potion");
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Level, Is.EqualTo(1));
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? new LevelledContent().Create(), decisions: false);
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        private int Hp(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        private uint ReadyTick(SimTestWorld sim, Entity unit, string skillKey)
        {
            var id = new ContentId(skillKey);
            foreach (var cooldown in sim.EntityManager.GetBuffer<SkillCooldown>(unit))
            {
                if (cooldown.SkillId == id)
                {
                    return cooldown.ReadyTick;
                }
            }

            Assert.Fail($"No cooldown for '{skillKey}'.");
            return 0;
        }
    }
}
