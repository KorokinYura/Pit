using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// A shield blocks (Plan 07 M4): which hits, what is left of them, and that whatever can't be blocked draws nothing from the
    /// random. Most blockers are rats with a block of their own, as large as their defense, so a blocked hit does half.
    /// </summary>
    public sealed class BlockTests : AreaHitFixture
    {
        private const string Shield = "wooden_shield";
        private const int OffHand = 1;
        private const int Always = 1000;
        /// <summary>A chance that has to be rolled.</summary>
        private const int Half = 500;
        private const int Blocked = Damage / 2;

        [TestCase("slash", Blocked)]
        [TestCase("whirlwind", 9)]
        public void BlowOrPhysicalSkill_Blocked(string skill, int damage)
        {
            using var sim = NewSim(Blocking(AreaSkills()));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1f))[0];
            uint random = RandomOf(sim);

            Use(sim, hero, skill, rat);

            var hit = Hits(sim).Single();
            Assert.That((hit.Points(), hit.IsBlocked), Is.EqualTo((damage, true)));
            Assert.That(Lost(sim, rat), Is.EqualTo(damage));
            Assert.That(RandomOf(sim), Is.EqualTo(random), "a chance of 1000 is not rolled");
        }

        /// <summary>A worn shield: 6 attack against 300 is 2, against 300 and the shield's 300 it is 1.</summary>
        [Test]
        public void HeldShield_BlocksABite()
        {
            using var sim = NewSim(ShieldOf(AreaSkills(), Always, 300));
            var hero = Hero(sim);
            sim.Equip(hero, Shield, OffHand);
            var rat = Rats(sim, At(0f, 1f))[0];

            Use(sim, rat, "bite", hero);

            var hit = Hits(sim).Single();
            Assert.That((hit.Points(), hit.IsBlocked), Is.EqualTo((1, true)));
        }

        [Test]
        public void Arrow_BlockedAsItLands()
        {
            using var sim = NewSim(Blocking(new ShootContent().Add(AreaSkills())));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 3.5f))[0];

            Use(sim, hero, ShootContent.Shoot, rat);

            var hit = HitsOver(sim, 10).Single();
            Assert.That((hit.Points(), hit.IsBlocked, hit.IsShot), Is.EqualTo((Blocked, true, true)));
        }

        [Test]
        public void EachOfSeveralHits_Blocked()
        {
            var content = AreaSkills();
            content.Skills.Add(new SkillDefinition { Key = "triple", Target = SkillTarget.Enemy, Range = 1f, CooldownTicks = 40, DamagePercent = 100, HitCount = 3, HitIntervalTicks = 2 });
            using var sim = NewSim(Blocking(content));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1f))[0];
            sim.Tick();
            sim.OrderSkill(hero, "triple", rat);

            var hits = HitsOver(sim, 10);

            Assert.That(hits.Select(hit => (hit.Points(), hit.IsBlocked)), Is.EqualTo(Enumerable.Repeat((Blocked, true), 3)));
        }

        [Test]
        public void EveryoneInACone_Blocks()
        {
            using var sim = NewSim(Blocking(AreaSkills()));
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 1.3f), At(35f, 1.3f), At(-35f, 1.3f));

            Use(sim, hero, AreaContent.Sweep, rats[0]);

            Assert.That(Hits(sim).Select(hit => (hit.Points(), hit.IsBlocked)), Is.EqualTo(Enumerable.Repeat((Blocked, true), 3)));
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Blocked));
        }

        /// <summary>12 physical and 8 magic: 6 + 8.</summary>
        [Test]
        public void HitOfTwoParts_OnlyThePhysicalLowered()
        {
            var content = AreaSkills();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MagicAttack = 8;
            content.Skills.Add(new SkillDefinition { Key = "mixed", Target = SkillTarget.Enemy, Range = 1f, CooldownTicks = 10, DamagePercent = 100, MagicDamagePercent = 100 });
            using var sim = NewSim(Blocking(content));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1f))[0];

            Use(sim, hero, "mixed", rat);

            var hit = Hits(sim).Single();
            Assert.That((hit.Points(), hit.IsBlocked), Is.EqualTo((14, true)));
        }

        [Test]
        public void BlockedHit_ItsEffectLands()
        {
            using var sim = NewSim(Blocking(new StunContent().Add(AreaSkills())));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1f))[0];

            Use(sim, hero, StunContent.Bash, rat);
            Assert.That(Hits(sim).Single().IsBlocked, Is.True);
            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<Stunned>(rat), Is.True);
        }

        [Test]
        public void Crit_MultipliesTheLoweredHit()
        {
            var content = Blocking(AreaSkills());
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.BaseStats.BasicCritChance, warrior.BaseStats.BasicCritPower) = (1000, 300);
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1f))[0];

            Use(sim, hero, "slash", rat);

            var hit = Hits(sim).Single();
            Assert.That((hit.Points(), hit.IsBlocked, hit.IsCritical), Is.EqualTo((3 * Blocked, true, true)));
        }

        /// <summary>The kind decides: spark is a magic skill with a physical part alone.</summary>
        [Test]
        public void MagicSkill_NotBlocked()
        {
            AssertNotBlocked(Half, chance => Blocking(AreaSkills(), chance), sim =>
            {
                Use(sim, Hero(sim), "spark", Rats(sim, At(0f, 1f))[0]);
                return Hits(sim);
            });
        }

        /// <summary>A hero hired with a shield on and one hired without: neither a rolled chance nor a sure one blocks.</summary>
        [TestCase(Half)]
        [TestCase(Always)]
        public void RatKingsSparkStrike_NotBlocked(int chanceOfTheShield)
        {
            var defenses = new List<int>();
            AssertNotBlocked(chanceOfTheShield, chance => HiredWithShield(new ShippedContent().CreateOnTestMaps(ratHealth: 30), chance), sim =>
            {
                var hero = Hero(sim);
                var king = sim.SpawnEnemy("rat_king", Arena, At(0f, 1.2f));
                Use(sim, king, "spark_strike", hero);
                defenses.Add(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.BlockDefense);
                return HitsOver(sim, 10);
            });
            Assert.That(defenses[0], Is.GreaterThan(0), "precondition: the first world's hero could block");
        }

        [Test]
        public void Poison_NotBlocked()
        {
            AssertNotBlocked(Half, chance => Blocking(new StunContent().Add(AreaSkills()), chance), sim =>
            {
                var hero = Hero(sim);
                var rat = Rats(sim, At(0f, 1f))[0];
                sim.Queue(new ApplyEffectRequest { Target = rat, Source = hero, EffectId = new ContentId(StunContent.Venom), ChancePermille = 1000, Level = 1, PowerPercent = 100, Attack = PointReads.Hundredths(StunContent.VenomAttack) });
                return HitsOver(sim, StunContent.VenomTicks + 2);
            });
        }

        [Test]
        public void Meteor_NotBlocked()
        {
            AssertNotBlocked(Half, chance => Blocking(new ShippedContent().CreateOnTestMaps(ratHealth: 100_000), chance), sim =>
            {
                var mage = sim.HireAfterStarter("mage", MageContent.Mage);
                sim.SetKnownLevel(mage, MageContent.Meteor, 1);
                sim.SendGroup(sim.CreateGroup(mage), Arena);
                sim.Teleport(mage, Center);
                Use(sim, mage, MageContent.Meteor, Rats(sim, At(0f, 3f))[0]);
                return HitsOver(sim, 70);
            });
        }

        [Test]
        public void StunnedOne_DoesNotBlock()
        {
            AssertNotBlocked(Half, chance => Blocking(new StunContent().Add(AreaSkills()), chance), sim =>
            {
                var hero = Hero(sim);
                var rat = Rats(sim, At(0f, 1f))[0];
                sim.LandEffect(rat, StunContent.Dazed);
                Use(sim, hero, "slash", rat);
                Assert.That(sim.EntityManager.IsComponentEnabled<Stunned>(rat), Is.True, "precondition");
                return Hits(sim);
            });
        }

        [Test]
        public void PushedOne_DoesNotBlock()
        {
            AssertNotBlocked(Half, chance => Blocking(AreaSkills(), chance), sim =>
            {
                var hero = Hero(sim);
                var rat = Rats(sim, At(0f, 1f))[0];
                sim.Queue(new PushRequest { Target = rat, Source = hero, Direction = new float2(1f, 0f), Distance = PushContent.WaveDistance });
                Use(sim, hero, AreaContent.Blast, rat);
                Assert.That(sim.EntityManager.IsComponentEnabled<Push>(rat), Is.True, "precondition");
                return Hits(sim);
            });
        }

        /// <summary>After either it blocks as before.</summary>
        [Test]
        public void StunOver_BlocksAgain()
        {
            using var sim = NewSim(Blocking(new StunContent().Add(AreaSkills())));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1f))[0];
            sim.LandEffect(rat, StunContent.Stunned);
            sim.Tick(StunContent.StunnedTicks + 1);

            Use(sim, hero, "slash", rat);

            Assert.That(Hits(sim).Single().IsBlocked, Is.True);
        }

        [Test]
        public void PassiveOfTheChance_WithoutAShield_NothingBlocked()
        {
            AssertNotBlocked(Half, chance => Guarding(AreaSkills(), chance), sim =>
            {
                var hero = Hero(sim);
                sim.SetKnownLevel(hero, "guard", 1);
                var rat = Rats(sim, At(0f, 1f))[0];
                Use(sim, rat, "bite", hero);
                ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
                int passive = content.Skills[content.FindSkill(new ContentId("guard"))].Levels[0].PassiveModifiers[0].Flat;
                Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.BlockChance, Is.EqualTo(passive), "precondition");
                return Hits(sim);
            });
        }

        /// <summary>The passive changes no fight by itself: whoever has it without a shield draws no random number more.</summary>
        [Test]
        public void FightWithThePassiveButNoShield_TheSameFight()
        {
            var with = Fight(hasPassive: true);
            var without = Fight(hasPassive: false);

            Assert.That(without.HeroHealth, Is.LessThan(PointReads.Hundredths(100)), "precondition: the rats bit");
            Assert.That(without.RatHealths, Has.Some.LessThan(PointReads.Hundredths(1000)), "precondition: the hero hit");
            Assert.That(with.Random, Is.EqualTo(without.Random));
            Assert.That(with.HeroHealth, Is.EqualTo(without.HeroHealth));
            Assert.That(with.RatHealths, Is.EqualTo(without.RatHealths));

            (uint Random, int HeroHealth, int[] RatHealths) Fight(bool hasPassive)
            {
                using var sim = new SimTestWorld(Guarding(AreaSkills(ratHealth: 1000), Half));
                var rules = sim.GetSingleton<CombatRules>();
                rules.DamageSpreadPercent = 50;
                sim.SetSingleton(rules);
                var hero = Hero(sim);
                if (hasPassive)
                {
                    sim.SetKnownLevel(hero, "guard", 1);
                }

                var rats = Rats(sim, At(0f, 1f), At(120f, 1f), At(240f, 1f));
                uint before = RandomOf(sim);
                sim.Tick(100);
                Assert.That(RandomOf(sim), Is.Not.EqualTo(before), "precondition: the hits roll");
                return (RandomOf(sim), sim.EntityManager.HealthInHundredths(hero), rats.Select(rat => sim.EntityManager.HealthInHundredths(rat)).ToArray());
            }
        }

        /// <summary>Every hit rolls for itself: of 4000 arrows at a chance of 25% about a thousand are blocked.</summary>
        [Test]
        public void Chance_BlocksItsShareOfHits()
        {
            const int shots = 4000;
            using var sim = NewSim(Blocking(new ShootContent().Add(AreaSkills()), 250));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 2f))[0];
            var place = sim.EntityManager.GetComponentData<LocalTransform>(rat).Position;
            var shot = new Projectile
            {
                Target = rat,
                TargetId = sim.EntityManager.GetComponentData<PersistentId>(rat).Value,
                TargetPlace = place.xy,
                Source = hero,
                SourceTeam = sim.EntityManager.GetComponentData<Team>(hero).Value,
                SourceId = sim.EntityManager.GetComponentData<PersistentId>(hero).Value,
                SkillId = new ContentId(ShootContent.Shoot),
                Level = 1,
                SourceStats = sim.EntityManager.GetComponentData<FinalStats>(hero).Value,
                AttackShare = StatRules.WholeAttack,
                LaunchTick = sim.CurrentTick,
            };
            var launcher = new HandMadeShots(sim.EntityManager);
            for (int i = 0; i < shots; i++)
            {
                launcher.Launch(shot, place + new float3(0f, 1f, 0f), sim.EntityManager.GetSharedComponent<LocationId>(hero));
            }

            var hits = HitsOver(sim, 5);

            Assert.That(hits, Has.Length.EqualTo(shots), "precondition");
            Assert.That(hits.Count(hit => hit.IsBlocked), Is.InRange(900, 1100));
            Assert.That(hits.Select(hit => hit.Points() == Blocked), Is.EqualTo(hits.Select(hit => hit.IsBlocked)), "the blocked ones are the weaker ones");
        }

        /// <summary>
        /// The fight with this chance to block is the fight without one: the same hits for the same damage, none blocked, and
        /// the same random left.
        /// </summary>
        /// <param name="content">The content whose blocker has the chance (0 for none).</param>
        /// <param name="fight">Runs the fight in a world of that content and returns the hits the blocker took.</param>
        private void AssertNotBlocked(int chance, Func<int, ContentDefinitions> content, Func<SimTestWorld, HitEvent[]> fight)
        {
            using var blocking = NewSim(content(chance));
            using var plain = NewSim(content(0));

            var hits = fight(blocking);
            var plainHits = fight(plain);

            Assert.That(plainHits, Is.Not.Empty, "precondition");
            Assert.That(hits.Select(hit => hit.Amount), Is.EqualTo(plainHits.Select(hit => hit.Amount)));
            Assert.That(hits.Any(hit => hit.IsBlocked), Is.False);
            Assert.That(RandomOf(blocking), Is.EqualTo(RandomOf(plain)), "nothing drawn");
        }

        /// <summary>The content with rats that block: without a chance they have no block at all.</summary>
        private ContentDefinitions Blocking(ContentDefinitions content, int chance = Always)
        {
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.BlockChance, rat.Stats.BlockDefense) = (chance, chance > 0 ? rat.Stats.Defense : 0);
            return content;
        }

        /// <summary>The content with a warrior hired with a shield of this chance on; without a chance with no shield at all.</summary>
        private ContentDefinitions HiredWithShield(ContentDefinitions content, int chance)
        {
            if (chance == 0)
            {
                return content;
            }

            content.Classes.Find(definition => definition.Key == "warrior").StartingGear.Add(Shield);
            return ShieldOf(content, chance, 100);
        }

        /// <summary>The content with this block on its wooden shield.</summary>
        private ContentDefinitions ShieldOf(ContentDefinitions content, int chance, int defense)
        {
            content.Items.Find(item => item.Key == Shield).Modifiers = new List<StatModifier>
            {
                new StatModifier { Stat = StatType.BlockChance, Flat = chance },
                new StatModifier { Stat = StatType.BlockDefense, Flat = defense },
            };
            return content;
        }

        /// <summary>The content with the passive "guard", which raises the chance to block.</summary>
        private ContentDefinitions Guarding(ContentDefinitions content, int chance)
        {
            content.Skills.Add(new SkillDefinition { Key = "guard", IsPassive = true, PassiveModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.BlockChance, Flat = chance } } });
            return content;
        }

        /// <summary>The hits of this tick and of so many after it.</summary>
        private HitEvent[] HitsOver(SimTestWorld sim, int ticks)
        {
            var hits = new List<HitEvent>(Hits(sim));
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                hits.AddRange(Hits(sim));
            }

            return hits.ToArray();
        }

        private uint RandomOf(SimTestWorld sim)
        {
            return sim.GetSingleton<SimRandom>().Value.state;
        }
    }
}
