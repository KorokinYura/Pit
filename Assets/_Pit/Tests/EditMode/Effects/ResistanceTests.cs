using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Effects
{
    /// <summary>
    /// The resistance (Plan 06 M8): the percent it takes off the time of every control and debuff that lands on its unit, damage
    /// over time by whole hits. Nobody decides but where a test says so.
    /// </summary>
    public sealed class ResistanceTests : ControlFixture
    {
        private const string Venom = StunContent.Venom;

        [TestCase(40, 0, 40)]
        [TestCase(40, 50, 20)]
        [TestCase(15, 50, 7, Description = "rounded down")]
        [TestCase(1, 1, 0)]
        [TestCase(40, 100, 0)]
        [TestCase(int.MaxValue - 1, 50, (int.MaxValue - 1) / 2, Description = "past what an int multiplies")]
        [TestCase(ActiveEffect.Endless, 50, ActiveEffect.Endless)]
        public void ShortenedTicks_RoundedDown_EndlessStays(int ticks, int resistance, int expected)
        {
            Assert.That(new TestConfig().CreateEffectRules().ShortenedTicks(ticks, resistance), Is.EqualTo(expected));
        }

        [TestCase(0, 60)]
        [TestCase(24, 60, Description = "1.52 hits")]
        [TestCase(25, 60, Description = "a half up")]
        [TestCase(26, 30)]
        [TestCase(60, 30)]
        [TestCase(99, 30, Description = "one hit at least")]
        [TestCase(100, 0)]
        public void ShortenedHitTicks_WholeHits(int resistance, int expected)
        {
            Assert.That(new TestConfig().CreateEffectRules().ShortenedHitTicks(60, 30, resistance), Is.EqualTo(expected));
        }

        [TestCase(0, 2.5f)]
        [TestCase(50, 1.25f)]
        [TestCase(100, 0f)]
        public void ShortenedDistance_ByItsShare(int resistance, float expected)
        {
            Assert.That(new TestConfig().CreateEffectRules().ShortenedDistance(2.5f, resistance), Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void Half_HalvesStun()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Resist(sim, hero, 50);

            Land(sim, hero, Daze);

            Assert.That(EffectOn(sim, hero, Daze).RemainingTicks, Is.EqualTo(20));
            sim.Tick(19);
            Assert.That(IsStunned(sim, hero), Is.True);
            sim.Tick();
            Assert.That(IsStunned(sim, hero), Is.False);
        }

        [Test]
        public void Half_HalvesPoison_FewerHitsSameDamage()
        {
            using var sim = NewSim(StunningContent());
            sim.Tick();
            var rats = Rats(sim, At(0f, 2f), At(180f, 2f));
            Resist(sim, rats[1], 50);
            foreach (var rat in rats)
            {
                Request(sim, rat, Venom);
            }

            var hits = HitsWithin(sim, StunContent.VenomTicks + 5, rats);

            Assert.That(hits[0], Is.EqualTo(new[] { StunContent.VenomDamage, StunContent.VenomDamage }), "control: without a resistance");
            Assert.That(hits[1], Is.EqualTo(new[] { StunContent.VenomDamage }));
        }

        /// <summary>The hits come by the clock, so the time is a multiple of their interval, whenever it lands.</summary>
        [Test]
        public void Quarter_PoisonByWholeHits([Values(0, 7, 29)] int ticksBefore)
        {
            using var sim = NewSim(StunningContent());
            sim.Tick();
            var rats = Rats(sim, At(0f, 2f), At(120f, 2f), At(240f, 2f));
            var resistances = new[] { 25, 60, 99 };
            for (int i = 0; i < rats.Length; i++)
            {
                sim.AddModifier(rats[i], StatType.Resistance, resistances[i]);
            }

            sim.Tick(1 + ticksBefore);
            foreach (var rat in rats)
            {
                Request(sim, rat, Venom);
            }

            var hits = HitsWithin(sim, StunContent.VenomTicks + 5, rats);

            Assert.That(hits.Select(landed => landed.Count), Is.EqualTo(new[] { 2, 1, 1 }));
            Assert.That(rats.All(rat => EffectsOn(sim, rat).Length == 0), Is.True, "all ran out");
        }

        [Test]
        public void ClassBaseResistance_Counts()
        {
            var content = StunningContent();
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.BaseStats.Resistance, warrior.GrowthPerLevel.Resistance) = (30, 10);
            using var sim = NewSim(content);
            var hero = Hero(sim);
            sim.SetLevel(hero, 3);
            sim.Tick(2);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Resistance, Is.EqualTo(50), "30 + 10 * 2 levels");

            Land(sim, hero, Daze);

            Assert.That(EffectOn(sim, hero, Daze).RemainingTicks, Is.EqualTo(20));
        }

        /// <summary>Not even a roll: whoever resists all of it shifts nobody else's rolls. A swing in progress goes on.</summary>
        [Test]
        public void Full_NothingLands_NoRoll()
        {
            var content = new TauntContent().Add(StunningContent());
            Skill(content, "bite").ImpactTicks = 4;
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.Resistance = 100;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, rat, "bite", hero);
            uint random = RandomState(sim);

            foreach (var effect in new[] { Stun, Venom, TauntContent.Taunted })
            {
                Request(sim, rat, effect, hero, chancePermille: 500);
            }

            sim.Tick();

            Assert.That(EffectsOn(sim, rat), Is.Empty);
            Assert.That((IsStunned(sim, rat), IsSwinging(sim, rat)), Is.EqualTo((false, true)));
            Assert.That(RandomState(sim), Is.EqualTo(random));
        }

        [Test]
        public void AboveHundred_CountsAsHundred()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Resist(sim, hero, 150);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Resistance, Is.EqualTo(100));

            Land(sim, hero, Daze);

            Assert.That(EffectsOn(sim, hero), Is.Empty);
        }

        [Test]
        public void BelowZero_CountsAsZero()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Resist(sim, hero, -50);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Resistance, Is.Zero);

            Land(sim, hero, Daze);

            Assert.That(EffectOn(sim, hero, Daze).RemainingTicks, Is.EqualTo(DazeTicks), "no longer than its own time");
        }

        [Test]
        public void Buffs_NotShortened()
        {
            using var sim = NewSim(StunningContent());
            var hero = Hero(sim);
            Resist(sim, hero, 100);

            Land(sim, hero, "battle_cry_fx");

            Assert.That(EffectOn(sim, hero, "battle_cry_fx").RemainingTicks, Is.EqualTo(100));
        }

        /// <summary>
        /// The taunter's fall before the taunt is of an earlier life, also when it came less long ago than the resistance took off
        /// the taunt's time.
        /// </summary>
        [Test]
        public void ShortenedTaunt_TaunterFellBefore_Holds()
        {
            using var sim = NewTauntSim();
            var tank = Hero(sim);
            Fall(sim, tank);
            Rejoin(sim, tank);
            var rat = Rats(sim, sim.LocalPosition(tank) + new float2(3.5f, 0f)).Single();

            Use(sim, tank, TauntContent.Taunt, rat);

            Assert.That(EffectOn(sim, rat, TauntContent.Taunted).RemainingTicks, Is.EqualTo(TauntContent.DurationTicks / 2), "precondition");
            for (int tick = 1; tick <= TauntContent.DurationTicks / 2; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(rat).Value, Is.EqualTo(tank), $"tick {tick}");
            }

            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(rat).Value, Is.EqualTo(Entity.Null), "it ran out");
        }

        /// <summary>Raised at once, it is alive again when the enemy asks, but it fell since the taunt landed.</summary>
        [Test]
        public void ShortenedTaunt_TaunterFalls_Ends()
        {
            using var sim = NewTauntSim();
            var tank = Hero(sim);
            var rat = Rats(sim, At(0f, 3.5f)).Single();
            Use(sim, tank, TauntContent.Taunt, rat);
            Assert.That(EffectOn(sim, rat, TauntContent.Taunted).RemainingTicks, Is.EqualTo(TauntContent.DurationTicks / 2), "precondition");
            sim.Tick(5);

            Fall(sim, tank);
            Rejoin(sim, tank);

            Assert.That(EffectsOn(sim, rat), Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(rat).Value, Is.EqualTo(Entity.Null));
        }

        /// <summary>A world in which only the enemies decide: rats of half resistance that hardly move and see 2 tiles.</summary>
        private SimTestWorld NewTauntSim()
        {
            var content = new TauntContent().Add(StunningContent());
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.Resistance, rat.Stats.MoveSpeed, rat.AggroRange) = (50, 1, 2f);
            var sim = new SimTestWorld(content, ticks: 1);
            try
            {
                sim.DisableSystem<CharacterDecisionSystem>();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        private void Fall(SimTestWorld sim, Entity character)
        {
            sim.RequestDamage(character, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.True, "precondition: fell");
        }

        private void Rejoin(SimTestWorld sim, Entity character)
        {
            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(character).Group);
            Assert.That(sim.EntityManager.HasComponent<Team>(character), Is.True, "precondition: alive in the location again");
        }

        /// <summary>What each unit loses at a time over so many ticks.</summary>
        private List<int>[] HitsWithin(SimTestWorld sim, int ticks, Entity[] units)
        {
            var hits = units.Select(_ => new List<int>()).ToArray();
            for (int tick = 0; tick < ticks; tick++)
            {
                var before = units.Select(unit => Lost(sim, unit)).ToArray();
                sim.Tick();
                for (int i = 0; i < units.Length; i++)
                {
                    int lost = Lost(sim, units[i]) - before[i];
                    if (lost > 0)
                    {
                        hits[i].Add(lost);
                    }
                }
            }

            return hits;
        }
    }
}
