using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// A pair of swords parries: which hits, that nothing of a parried one is left but its event, and that whatever can't be
    /// parried draws nothing from the random. What follows a parry: CounterTests.
    /// </summary>
    public sealed class ParryTests : ParryFixture
    {
        /// <summary>A basic attack, a physical skill, one that stuns and one that pushes.</summary>
        [TestCase(Bite)]
        [TestCase(Whirlwind)]
        [TestCase(StunContent.Bash)]
        [TestCase(PushContent.Shove)]
        public void BlowOrPhysicalSkill_WholeHitCancelled(string skill)
        {
            using var sim = NewSim(ParryContent());
            var hero = Swordsman(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            uint random = RandomOf(sim);

            Use(sim, rat, skill, hero);

            var hit = Hits(sim).Single();
            Assert.That((hit.Amount, hit.IsParried, hit.IsBlocked, hit.IsCritical), Is.EqualTo((0, true, false, false)));
            Assert.That((hit.Target, hit.Source, hit.SkillId), Is.EqualTo((hero, rat, new ContentId(skill))));
            Assert.That(RandomOf(sim), Is.EqualTo(random), "a chance of 1000 is not rolled");
            var entities = sim.EntityManager;
            Assert.That(IsUnhurt(sim, hero), Is.True);
            Assert.That(entities.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(Entity.Null));
            Assert.That(entities.GetComponentData<LastBlow>(hero).Tick, Is.EqualTo(sim.CurrentTick), "attacked all the same");
            sim.Tick();
            Assert.That((entities.IsComponentEnabled<Stunned>(hero), entities.IsComponentEnabled<Push>(hero), entities.GetBuffer<ActiveEffect>(hero).Length), Is.EqualTo((false, false, 0)));
        }

        [Test]
        public void BothBlowsOfAPair_EachParried()
        {
            using var sim = NewSim(ParryContent());
            var hero = Swordsman(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            var sword = new HeldWeapon { Attack = 10, AttackSpeed = 100 };
            sim.EntityManager.AddComponentData(rat, new HeldWeapons { MainHand = sword, OffHand = sword });

            Use(sim, rat, Slash, hero);

            Assert.That(HitsOver(sim, 12).Select(hit => (hit.Amount, hit.IsParried)), Is.EqualTo(new[] { (0, true), (0, true) }));
            Assert.That(IsUnhurt(sim, hero), Is.True);
        }

        [Test]
        public void Cone_ParriedByOne_HitsTheOthers()
        {
            using var sim = NewSim(ParryContent());
            var fencer = sim.Hire("fencer", "warrior");
            var others = new[] { sim.Hire("left", "warrior"), sim.Hire("right", "warrior") };
            sim.SendGroup(sim.CreateGroup(fencer, others[0], others[1]), Arena);
            Hold(sim, fencer, Sword, Sword);
            sim.SetKnownLevel(fencer, TestContent.Parry, 1);
            sim.Teleport(fencer, At(0f, 1.3f));
            sim.Teleport(others[0], At(35f, 1.3f));
            sim.Teleport(others[1], At(-35f, 1.3f));
            var rat = Rats(sim, Center).Single();

            Use(sim, rat, AreaContent.Sweep, fencer);

            Assert.That(Hits(sim).Where(hit => hit.IsParried).Select(hit => hit.Target), Is.EqualTo(new[] { fencer }));
            Assert.That(Hits(sim).Where(hit => !hit.IsParried && hit.Amount > 0).Select(hit => hit.Target), Is.EquivalentTo(others));
            Assert.That(IsUnhurt(sim, fencer), Is.True);
        }

        [Test]
        public void Arrow_NotParried()
        {
            AssertNotParried((sim, hero) => Use(sim, Rats(sim, At(0f, 3f)).Single(), ShootContent.Shoot, hero));
        }

        /// <summary>The kind decides: spark is a magic skill with a physical part alone.</summary>
        [Test]
        public void Spell_NotParried()
        {
            AssertNotParried((sim, hero) => Use(sim, Rats(sim, At(0f, 0.9f)).Single(), "spark", hero));
        }

        [Test]
        public void Bleeding_NotParried()
        {
            AssertNotParried((sim, hero) =>
            {
                var rat = Rats(sim, At(0f, 0.9f)).Single();
                sim.Queue(new ApplyEffectRequest { Target = hero, Source = rat, EffectId = new ContentId(StunContent.Venom), ChancePermille = 1000, Level = 1, PowerPercent = 100, Attack = PointReads.Hundredths(StunContent.VenomAttack) });
            });
        }

        [Test]
        public void StunnedOne_DoesNotParry()
        {
            AssertNotParried((sim, hero) =>
            {
                var rat = Rats(sim, At(0f, 0.9f)).Single();
                sim.LandEffect(hero, StunContent.Dazed);
                Use(sim, rat, Bite, hero);
                Assert.That(sim.EntityManager.IsComponentEnabled<Stunned>(hero), Is.True, "precondition");
            });
        }

        [Test]
        public void PushedOne_DoesNotParry()
        {
            AssertNotParried((sim, hero) =>
            {
                var rat = Rats(sim, At(0f, 0.9f)).Single();
                sim.Queue(new PushRequest { Target = hero, Source = rat, Direction = new float2(-1f, 0f), Distance = PushContent.WaveDistance });
                Use(sim, rat, AreaContent.Blast, hero);
                Assert.That(sim.EntityManager.IsComponentEnabled<Push>(hero), Is.True, "precondition");
            });
        }

        [TestCase(Sword, null)]
        [TestCase(null, Sword)]
        [TestCase(Sword, Shield)]
        [TestCase(null, null)]
        public void OneSword_DoesNotParry(string? mainHand, string? offHand)
        {
            AssertNotParried((sim, hero) =>
            {
                Hold(sim, hero, mainHand, offHand);
                Use(sim, Rats(sim, At(0f, 0.9f)).Single(), Bite, hero);
            });
        }

        [Test]
        public void TwoSwordsWithoutThePassive_DoNotParry()
        {
            using var sim = NewSim(ParryContent(Half));
            var hero = Swordsman(sim, knowsParry: false);
            uint random = RandomOf(sim);

            Use(sim, Rats(sim, At(0f, 0.9f)).Single(), Bite, hero);

            var hit = Hits(sim).Single();
            Assert.That((hit.IsParried, hit.Amount > 0), Is.EqualTo((false, true)));
            Assert.That(RandomOf(sim), Is.EqualTo(random));
        }

        /// <summary>A walking one parries, and so does one in its own swing, which goes on.</summary>
        [Test]
        public void InItsSwing_Parries_SwingGoesOn()
        {
            using var sim = NewSim(ParryContent());
            var hero = Swordsman(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, hero, Slash, rat);

            sim.OrderSkill(rat, Bite, hero);
            sim.Tick();

            Assert.That((Hits(sim).Single().IsParried, IsSwinging(sim, hero)), Is.EqualTo((true, true)));
            Assert.That(HitsOver(sim, 12).Count(hit => hit.Target == rat), Is.EqualTo(2));
        }

        [Test]
        public void Walking_Parries()
        {
            using var sim = NewSim(ParryContent());
            var hero = Swordsman(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            sim.Tick();
            sim.OrderMove(hero, At(180f, 3f));

            sim.OrderSkill(rat, Bite, hero);
            sim.Tick();

            Assert.That(Hits(sim).Single().IsParried, Is.True);
        }

        /// <summary>Forty rats a tick; 600 of 4000 are expected.</summary>
        [Test]
        public void Chance_ParriesItsShareOfHits()
        {
            const int ticks = 100;
            var content = ParryContent(150);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 1_000_000;
            content.Skills.Add(new SkillDefinition { Key = "lash", Target = SkillTarget.Enemy, Range = 9f, DamagePercent = 100 });
            using var sim = NewSim(content);
            var hero = Swordsman(sim);
            var rats = Rats(sim, Enumerable.Range(0, 40).Select(i => At(i % 20 * 18f, i < 20 ? 2.5f : 3.5f)).ToArray());
            sim.Tick();
            int hits = 0;
            int parries = 0;
            for (int i = 0; i < ticks; i++)
            {
                foreach (var rat in rats)
                {
                    sim.OrderSkill(rat, "lash", hero);
                }

                sim.Tick();
                hits += Hits(sim).Length;
                parries += Hits(sim).Count(hit => hit.IsParried);
            }

            Assert.That(hits, Is.EqualTo(4000), "precondition");
            Assert.That(parries, Is.InRange(540, 660));
        }

        /// <summary>Learning it counts the stats anew, though it has no modifiers of them.</summary>
        [Test]
        public void LearnedWithTwoSwordsWorn_ParriesFromTheNextTick()
        {
            var content = ParryContent();
            content.Classes.Find(definition => definition.Key == "warrior").Learnable.Add(new LearnableSkillDefinition { Skill = TestContent.Parry, Level = 1 });
            using var sim = NewSim(content);
            var hero = Swordsman(sim, knowsParry: false);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            sim.Tick();

            sim.Learn(hero, TestContent.Parry);
            sim.OrderSkill(rat, Bite, hero);
            sim.Tick();

            Assert.That(Hits(sim).Single().IsParried, Is.True);
        }

        /// <summary>The chances of every known passive whose requirements are met, at most 1000; with the pair gone they are 0.</summary>
        [Test]
        public void Chances_SumOfThePassives_WhileThePairIsHeld()
        {
            var content = ParryContent(600, 300);
            content.Skills.Add(new SkillDefinition { Key = "second_parry", IsPassive = true, Weapons = WeaponType.OneHandedSword, NeedsPair = true, ParryChancePermille = 500, CounterChancePermille = 100 });
            using var sim = NewSim(content);
            var hero = Swordsman(sim);
            Assert.That(ChancesOf(sim, hero), Is.EqualTo((600, 300)));

            sim.SetKnownLevel(hero, "second_parry", 1);
            sim.Tick();
            Assert.That(ChancesOf(sim, hero), Is.EqualTo((1000, 400)));

            Hold(sim, hero, Sword, Shield);
            sim.Tick();
            Assert.That(ChancesOf(sim, hero), Is.EqualTo((0, 0)));
        }

        private bool IsUnhurt(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.HealthOf(hero) == sim.EntityManager.MaxHealthOf(hero);
        }

        private (int Chance, int Counter) ChancesOf(SimTestWorld sim, Entity hero)
        {
            var parry = sim.EntityManager.GetComponentData<Parry>(hero);
            return (parry.ChancePermille, parry.CounterPermille);
        }

        /// <summary>
        /// The fight of a warrior who knows Parry is the fight of one who doesn't: the same hits for the same damage, none
        /// parried, and the same random left.
        /// </summary>
        /// <param name="attack">What happens to the warrior; its hits are those of that tick and of the next ones.</param>
        private void AssertNotParried(Action<SimTestWorld, Entity> attack)
        {
            var (hits, random) = Fight(knowsParry: true);
            var (plainHits, plainRandom) = Fight(knowsParry: false);

            Assert.That(plainHits, Is.Not.Empty, "precondition");
            Assert.That(plainHits.Select(hit => hit.Amount), Is.All.GreaterThan(0), "precondition");
            Assert.That(hits.Any(hit => hit.IsParried), Is.False);
            Assert.That(hits.Select(hit => hit.Amount), Is.EqualTo(plainHits.Select(hit => hit.Amount)));
            Assert.That(random, Is.EqualTo(plainRandom), "nothing drawn");

            (HitEvent[] Hits, uint Random) Fight(bool knowsParry)
            {
                using var sim = NewSim(ParryContent(Half, Half));
                var hero = Swordsman(sim, knowsParry);
                attack(sim, hero);
                return (HitsOver(sim, StunContent.VenomTicks + 2), RandomOf(sim));
            }
        }
    }
}
