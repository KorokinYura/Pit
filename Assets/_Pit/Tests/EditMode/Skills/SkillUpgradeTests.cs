using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Combat;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Skills
{
    /// <summary>
    /// Passives that upgrade one skill (Plan 06 M6), known by a warrior who uses it: more hits, Interval ticks apart, or an
    /// area around the target, wider or of its own (an effect: ExtraEffectTests). The upgrades are the shipped ones' twins on
    /// the test's area skills.
    /// </summary>
    public sealed class SkillUpgradeTests : AreaHitFixture
    {
        private const string Spin = AreaContent.Spin;
        private const string Blast = AreaContent.Blast;
        private const string Shoot = ShootContent.Shoot;
        private const string Strike = "whirlwind";
        /// <summary>One more hit of spin.</summary>
        private const string SecondSpin = "second_spin";
        /// <summary>A tile of area for shoot, which has none.</summary>
        private const string BurstingShot = "bursting_shot";
        private const int Interval = 3;
        private const int Lethal = 1_000_000;
        private static readonly float2 Start = new float2(2.5f, 5.5f);
        private static readonly float2 There = new float2(6.5f, 5.5f);

        [Test]
        public void ExtraHit_BladeStormTwice()
        {
            using var sim = NewSim(Upgrades());
            var hero = HeroWith(sim, SecondSpin);
            var rats = Ring(sim, 3);

            Use(sim, hero, Spin, rats[0]);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage), "the first");
            sim.Tick(Interval - 1);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage), "between them");
            sim.Tick();
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(2 * Damage), "the second");
            sim.Tick(2 * Interval);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(2 * Damage), "no third");
        }

        [Test]
        public void ExtraArea_PowerShotBursts()
        {
            using var sim = NewSim(Upgrades());
            var hero = HeroWith(sim, BurstingShot);
            sim.Teleport(hero, Start);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f), There + new float2(0f, -1.4f));

            Use(sim, hero, Shoot, rats[0]);
            Assert.That(Areas(sim), Is.Empty, "nothing at the launch");
            TickUntilBurst(sim);

            AssertArea(sim, hero, Shoot, rats[0]);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage, 0 }));
        }

        /// <summary>A shot without an area ends with its target; one that has its area from an upgrade bursts as one of its own.</summary>
        [Test]
        public void ExtraArea_TargetDies_FliesOn()
        {
            using var sim = NewSim(Upgrades());
            var hero = HeroWith(sim, BurstingShot);
            sim.Teleport(hero, Start);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f));

            Use(sim, hero, Shoot, rats[0]);
            sim.RequestDamage(rats[0], Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rats[0]), Is.False, "precondition: dead");
            TickUntilBurst(sim);

            Assert.That(math.distance(Areas(sim).Single().Position, sim.ToWorld(Arena, There)), Is.LessThan(0.01f), "where it last was");
            Assert.That(Lost(sim, rats[1]), Is.EqualTo(Damage));
        }

        /// <summary>A blow with no area of its own hits around its target too, and its area is shown.</summary>
        [Test]
        public void ExtraArea_Blow_HitsAroundTarget()
        {
            var content = Upgrades();
            Upgrade(content, "wide_strike", Strike, area: 1f);
            using var sim = NewSim(content);
            var hero = HeroWith(sim, "wide_strike");
            var target = Center + new float2(1f, 0f);
            var rats = Rats(sim, target, target + new float2(0f, 1.2f), target + new float2(0f, -1.4f));

            Use(sim, hero, Strike, rats[0]);

            AssertArea(sim, hero, Strike, rats[0]);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage * 3 / 2, Damage * 3 / 2, 0 }));
        }

        /// <summary>Blast reaches a body 1.3 from the middle by itself, 1.8 with half a tile more.</summary>
        [Test]
        public void ExtraArea_WidensOwnArea()
        {
            var content = Upgrades();
            Upgrade(content, "wide_blast", Blast, area: 0.5f);
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var target = Center + new float2(2f, 0f);
            var rats = Rats(sim, target, target + new float2(0f, 1.6f), target + new float2(0f, -2f));

            Use(sim, hero, Blast, rats[0]);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, 0, 0 }), "precondition: by itself");
            sim.Tick(10);
            sim.SetKnownLevel(hero, "wide_blast", 1);
            Use(sim, hero, Blast, rats[0]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 2 * Damage, Damage, 0 }));
        }

        /// <summary>The target must be in the skill's own range: the area doesn't make a use reach farther.</summary>
        [Test]
        public void ExtraArea_TargetOutOfRange_Refused()
        {
            var content = Upgrades();
            Upgrade(content, "wide_strike", Strike, area: 1f);
            using var sim = NewSim(content);
            var hero = HeroWith(sim, "wide_strike");
            var rat = Rats(sim, Center + new float2(1.4f, 0f))[0];

            Use(sim, hero, Strike, rat);

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange));
            Assert.That(Lost(sim, rat), Is.Zero);
        }

        [Test]
        public void TwoUpgrades_AddUp()
        {
            var content = Upgrades();
            Upgrade(content, "third_spin", Spin, hits: 2);
            Upgrade(content, "wider_shot", Shoot, area: 0.5f);
            using var sim = NewSim(content);
            var hero = HeroWith(sim, SecondSpin, "third_spin", BurstingShot, "wider_shot");
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Spin, rat);
            sim.Tick(5 * Interval);
            Assert.That(Lost(sim, rat), Is.EqualTo(4 * Damage), "its own hit, one more and two more");

            sim.Teleport(hero, Start);
            Use(sim, hero, Shoot, rat);
            Assert.That(sim.EntityManager.GetComponentData<Projectile>(sim.Projectiles().Single()).AreaRadius, Is.EqualTo(1.5f));
        }

        /// <summary>The upgrade's own requirements, whatever the skill's: without its weapon it gives nothing, with it at once.</summary>
        [Test]
        public void RequirementUnmet_NoBonus()
        {
            var content = Upgrades();
            Skill(content, SecondSpin).Weapons = WeaponType.OneHandedSword;
            using var sim = NewSim(content);
            var hero = HeroWith(sim, SecondSpin);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Assert.That(HitsOfUse(sim, hero, Spin, rat), Is.EqualTo(1), "no sword");
            sim.Equip(hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));

            Assert.That(HitsOfUse(sim, hero, Spin, rat), Is.EqualTo(2), "a sword");
        }

        [Test]
        public void LearnedMidSwing_CountsFromNext()
        {
            var content = Upgrades();
            (Skill(content, Spin).ImpactTicks, Skill(content, Shoot).ImpactTicks) = (2, 2);
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Spin, rat);
            sim.SetKnownLevel(hero, SecondSpin, 1);
            sim.Tick(10);
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage), "one hit");
            Assert.That(HitsOfUse(sim, hero, Spin, rat), Is.EqualTo(2), "the next use");

            sim.Teleport(hero, Start);
            Use(sim, hero, Shoot, rat);
            sim.SetKnownLevel(hero, BurstingShot, 1);
            sim.Tick(2);
            Assert.That(sim.EntityManager.GetComponentData<Projectile>(sim.Projectiles().Single()).AreaRadius, Is.Zero, "launched as it started");
        }

        /// <summary>The same swing, counting the hits the upgrade gave it at its start, though the upgrade is gone.</summary>
        [Test]
        public void ForgottenMidSwing_SwingKeepsBonus()
        {
            using var sim = NewSim(Upgrades());
            var hero = HeroWith(sim, SecondSpin);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Spin, rat);
            sim.EntityManager.GetBuffer<KnownSkill>(hero).Clear();
            sim.Tick(Interval);

            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage));
        }

        [Test]
        public void NotKnown_NoBonus()
        {
            using var sim = NewSim(Upgrades());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Assert.That(HitsOfUse(sim, hero, Spin, rat), Is.EqualTo(1));
        }

        [Test]
        public void OtherSkill_Unchanged()
        {
            using var sim = NewSim(Upgrades());
            var hero = HeroWith(sim, SecondSpin, BurstingShot);
            var rats = Rats(sim, At(0f, 1f), At(0f, 1f) + new float2(0f, 1.2f));

            Assert.That(HitsOfUse(sim, hero, Strike, rats[0]), Is.EqualTo(1));
            Assert.That(Lost(sim, rats[1]), Is.Zero);
        }

        /// <summary>An upgrade's own modifiers are a passive's: they work for one who doesn't know the skill it upgrades.</summary>
        [Test]
        public void Modifiers_WorkWithoutTheSkill()
        {
            var content = Upgrades();
            Skill(content, SecondSpin).PassiveModifiers.Add(new StatModifier { Stat = StatType.Attack, Flat = 5 });
            using var sim = NewSim(content);
            var hero = Hero(sim);
            sim.Tick(2);
            int before = AttackOf(sim, hero);

            sim.SetKnownLevel(hero, SecondSpin, 1);
            sim.Tick(2);

            Assert.That(sim.EntityManager.GetBuffer<KnownSkill>(hero).AsNativeArray().ToArray().Select(known => known.SkillId), Has.None.EqualTo(new ContentId(Spin)), "precondition");
            Assert.That(AttackOf(sim, hero), Is.EqualTo(before + 5));
        }

        /// <summary>So every shipped upgrade gives something to one who doesn't know the skill it upgrades yet (Yura, 2026-12-23).</summary>
        [Test]
        public void ShippedUpgrades_BonusWithoutTheSkill()
        {
            var shipped = new ShippedContent().Create();
            var skills = shipped.Skills;
            var upgrades = skills.Where(skill => !string.IsNullOrEmpty(skill.UpgradedSkill)).ToArray();
            Assert.That(upgrades, Is.Not.Empty, "precondition");
            foreach (var upgrade in upgrades)
            {
                var content = new TestContent().Create();
                content.Skills.RemoveAll(skill => skill.Key == upgrade.Key || skill.Key == upgrade.UpgradedSkill);
                content.Skills.Add(upgrade);
                content.Skills.Add(skills.Find(skill => skill.Key == upgrade.UpgradedSkill));
                content.Effects.RemoveAll(effect => effect.Key == upgrade.ExtraEffect);
                content.Effects.AddRange(shipped.Effects.Where(effect => effect.Key == upgrade.ExtraEffect));
                using var sim = new SimTestWorld(content, decisions: false);
                var hero = sim.Hire("hero", "warrior");
                sim.Tick(2);
                var before = sim.EntityManager.StatsInPoints(hero);

                sim.SetKnownLevel(hero, upgrade.Key, 1);
                sim.Tick(2);

                var after = sim.EntityManager.StatsInPoints(hero);
                Assert.That(sim.EntityManager.GetBuffer<KnownSkill>(hero).AsNativeArray().ToArray().Select(known => known.SkillId), Has.None.EqualTo(new ContentId(upgrade.UpgradedSkill)), $"precondition: {upgrade.Key}");
                Assert.That(upgrade.PassiveModifiers, Is.Not.Empty.And.All.Matches<StatModifier>(modifier => modifier.Flat > 0 && modifier.Percent == 0), $"{upgrade.Key}: flat bonuses");
                foreach (var modifier in upgrade.PassiveModifiers)
                {
                    Assert.That(after.Get(modifier.Stat), Is.EqualTo(before.Get(modifier.Stat) + modifier.Flat), $"{upgrade.Key}: {modifier.Stat}");
                }
            }
        }

        /// <summary>An enemy knows no skills, so nothing upgrades one it uses.</summary>
        [Test]
        public void Enemy_NoBonus()
        {
            using var sim = NewSim(Upgrades());
            var hero = HeroWith(sim, SecondSpin);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Assert.That(HitsOfUse(sim, rat, Spin, hero), Is.EqualTo(1));
        }

        /// <summary>The area skills with a time between spin's and the strike's hits, shoot, and the two upgrades.</summary>
        private ContentDefinitions Upgrades()
        {
            var content = new ShootContent().Add(AreaSkills());
            Skill(content, Spin).HitIntervalTicks = Interval;
            Skill(content, Strike).HitIntervalTicks = Interval;
            Upgrade(content, SecondSpin, Spin, hits: 1);
            Upgrade(content, BurstingShot, Shoot, area: 1f);
            return content;
        }

        private int AttackOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.StatsInPoints(hero).Attack;
        }

        private void Upgrade(ContentDefinitions content, string key, string skill, int hits = 0, float area = 0f)
        {
            content.Skills.Add(new SkillDefinition { Key = key, IsPassive = true, UpgradedSkill = skill, ExtraHits = hits, ExtraAreaRadius = area });
        }

        /// <summary>A warrior in the middle of the arena who knows these skills too.</summary>
        private Entity HeroWith(SimTestWorld sim, params string[] skills)
        {
            var hero = Hero(sim);
            foreach (string skill in skills)
            {
                sim.SetKnownLevel(hero, skill, 1);
            }

            return hero;
        }

        /// <summary>How many ticks of one use of the skill, from its start until it is over and ready again, hurt the target.</summary>
        private int HitsOfUse(SimTestWorld sim, Entity user, string skill, Entity target)
        {
            int hits = 0;
            Use(sim, user, skill, target);
            Assert.That(Result(sim, user), Is.EqualTo(SkillUseResult.Used), "precondition: used");
            for (int i = 0; i < 10; i++)
            {
                hits += Hits(sim).Length > 0 ? 1 : 0;
                sim.Tick();
            }

            return hits;
        }

        private void TickUntilBurst(SimTestWorld sim)
        {
            for (int i = 0; i < 10 && Areas(sim).Length == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(Areas(sim), Is.Not.Empty, "it burst");
        }
    }
}
