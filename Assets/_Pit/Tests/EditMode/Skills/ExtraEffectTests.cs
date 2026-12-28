using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Combat;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Skills
{
    /// <summary>
    /// An upgrade that adds an effect to its skill (Plan 07 M2), Ignite's twin on the test's skills: known, whoever a hit of
    /// the skill reaches burns for 50% of the attack a second, five times.
    /// </summary>
    public sealed class ExtraEffectTests : AreaHitFixture
    {
        private const string Blast = AreaContent.Blast;
        private const string Shoot = ShootContent.Shoot;
        private const string Strike = "whirlwind";
        private const string FireBlast = "fire_blast";
        private const string FireShot = "fire_shot";
        private const string Burning = "burning";
        private const string Poison = "poison";
        private const int BurningTicks = 50;
        /// <summary>50% of <see cref="AreaHitFixture.Damage"/>, in hundredths of a point.</summary>
        private const int BurnDamage = 600;
        private const int CastTicks = 5;
        private static readonly float2 There = Center + new float2(2f, 0f);

        [Test]
        public void Area_EveryoneHitBurns_NobodyElse()
        {
            using var sim = NewSim(Fires());
            var hero = HeroWith(sim, FireBlast);
            var rats = Rats(sim, There, There + new float2(0f, 1.2f), There + new float2(0f, -2f));

            Use(sim, hero, Blast, rats[0]);
            sim.Tick();

            foreach (var rat in rats.Take(2))
            {
                var held = EffectsOn(sim, rat).Single();
                Assert.That((held.EffectId, held.Source, held.HitDamage, held.PowerPercent), Is.EqualTo((new ContentId(Burning), hero, BurnDamage, 100)));
            }

            Assert.That(EffectsOn(sim, rats[2]), Is.Empty, "out of the blast");
        }

        [Test]
        public void Burning_FiveHits_ASecondApart()
        {
            using var sim = NewSim(Fires());
            var hero = HeroWith(sim, FireBlast);
            var rat = Rats(sim, There).Single();
            Use(sim, hero, Blast, rat);

            var hits = new List<(ContentId, Entity, int)>();
            for (int i = 0; i < BurningTicks + 15; i++)
            {
                sim.Tick();
                hits.AddRange(Hits(sim).Where(hit => hit.IsOverTime).Select(hit => (hit.EffectId, hit.Source, hit.Amount)));
            }

            Assert.That(hits, Is.EqualTo(Enumerable.Repeat((new ContentId(Burning), hero, BurnDamage), 5)));
        }

        [Test]
        public void Shot_BurnsWhomItHits()
        {
            using var sim = NewSim(Fires());
            var hero = HeroWith(sim, FireShot);
            var rat = Rats(sim, There).Single();

            Use(sim, hero, Shoot, rat);
            Assert.That(EffectsOn(sim, rat), Is.Empty, "in the air");
            sim.Tick(5);

            Assert.That(EffectsOn(sim, rat).Single().EffectId, Is.EqualTo(new ContentId(Burning)));
        }

        [Test]
        public void NotKnown_OrOtherSkill_Nothing()
        {
            using var sim = NewSim(Fires());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1f)).Single();

            Use(sim, hero, Blast, rat);
            sim.Tick(10);
            Assert.That(EffectsOn(sim, rat), Is.Empty, "not known");
            sim.SetKnownLevel(hero, FireBlast, 1);
            Use(sim, hero, Strike, rat);
            sim.Tick();

            Assert.That(Lost(sim, rat), Is.GreaterThan(Damage), "precondition: both hit");
            Assert.That(EffectsOn(sim, rat), Is.Empty, "another skill");
        }

        /// <summary>The skill's own effect lands too, by its own chance: the upgrade's adds to it and takes nothing's place.</summary>
        [Test]
        public void BesideTheSkillsOwn_BothLand()
        {
            var content = Fires();
            Skill(content, Blast).Effect = Poison;
            using var sim = NewSim(content);
            var hero = HeroWith(sim, FireBlast);
            var rat = Rats(sim, There).Single();

            Use(sim, hero, Blast, rat);
            sim.Tick();

            Assert.That(EffectsOn(sim, rat).Select(held => held.EffectId), Is.EquivalentTo(new[] { new ContentId(Poison), new ContentId(Burning) }));
        }

        [Test]
        public void ItsOwnChance_NotTheSkills()
        {
            var content = Fires();
            Skill(content, FireBlast).EffectChancePermille = 0;
            using var sim = NewSim(content);
            var hero = HeroWith(sim, FireBlast);
            var rat = Rats(sim, There).Single();

            Use(sim, hero, Blast, rat);
            sim.Tick();

            Assert.That((Lost(sim, rat), EffectsOn(sim, rat).Length), Is.EqualTo((Damage, 0)));
        }

        [TestCase(Blast, FireBlast)]
        [TestCase(Shoot, FireShot)]
        public void LearnedMidCast_CountsFromNext(string skill, string upgrade)
        {
            using var sim = NewSim(SlowFires());
            var hero = Hero(sim);
            var rat = Rats(sim, There).Single();

            Use(sim, hero, skill, rat);
            sim.SetKnownLevel(hero, upgrade, 1);
            sim.Tick(15);
            Assert.That((Lost(sim, rat), EffectsOn(sim, rat).Length), Is.EqualTo((Damage, 0)), "the use it was learned in");
            Use(sim, hero, skill, rat);
            sim.Tick(15);

            Assert.That(EffectsOn(sim, rat), Has.Length.EqualTo(1), "the next");
        }

        [TestCase(Blast, FireBlast)]
        [TestCase(Shoot, FireShot)]
        public void ForgottenMidCast_UseKeepsIt(string skill, string upgrade)
        {
            using var sim = NewSim(SlowFires());
            var hero = HeroWith(sim, upgrade);
            var rat = Rats(sim, There).Single();

            Use(sim, hero, skill, rat);
            sim.EntityManager.GetBuffer<KnownSkill>(hero).Clear();
            sim.Tick(15);

            Assert.That(EffectsOn(sim, rat), Has.Length.EqualTo(1));
        }

        /// <summary>The upgrade's own requirements, as with every other bonus of one.</summary>
        [Test]
        public void RequirementUnmet_Nothing()
        {
            var content = Fires();
            Skill(content, FireBlast).Weapons = WeaponType.OneHandedSword;
            using var sim = NewSim(content);
            var hero = HeroWith(sim, FireBlast);
            var rat = Rats(sim, There).Single();

            Use(sim, hero, Blast, rat);
            sim.Tick();

            Assert.That((Lost(sim, rat), EffectsOn(sim, rat).Length), Is.EqualTo((Damage, 0)));
        }

        /// <summary>The area skills and shoot, burning, and the two upgrades that set on fire.</summary>
        private ContentDefinitions Fires()
        {
            var content = new ShootContent().Add(AreaSkills());
            content.Effects.Add(new EffectDefinition { Key = Burning, IsDebuff = true, DurationTicks = BurningTicks, HitAttackPercent = 50, HitIntervalTicks = 10 });
            content.Skills.Add(new SkillDefinition { Key = FireBlast, IsPassive = true, UpgradedSkill = Blast, ExtraEffect = Burning });
            content.Skills.Add(new SkillDefinition { Key = FireShot, IsPassive = true, UpgradedSkill = Shoot, ExtraEffect = Burning });
            return content;
        }

        /// <summary>The same with a cast before the hit or the launch.</summary>
        private ContentDefinitions SlowFires()
        {
            var content = Fires();
            (Skill(content, Blast).ImpactTicks, Skill(content, Shoot).ImpactTicks) = (CastTicks, CastTicks);
            return content;
        }

        private Entity HeroWith(SimTestWorld sim, string upgrade)
        {
            var hero = Hero(sim);
            sim.SetKnownLevel(hero, upgrade, 1);
            return hero;
        }

        private ActiveEffect[] EffectsOn(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray();
        }
    }
}
