using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy whose target went outside its territory regains a fifth of its health a second until it is home or has a target again; one
    /// whose target died, fell or left the location regains nothing, whoever hits it afterwards.
    /// </summary>
    public sealed class LedOutTests : TerritoryFixture
    {
        private const int TicksPerSecond = 10;
        /// <summary>What the sturdy rat regains in a tick, in hundredths of a point: a fifth of its health in ten ticks.</summary>
        private const int TickShare = SturdyHp * 100 / 5 / TicksPerSecond;
        private const int WoundedHp = 1000;

        /// <summary>Hit first, so that a passive one goes after the hero too.</summary>
        [Test]
        public void TargetLeavesTheTerritory_HealsEveryTickOfTheWay_StopsAtHome([Values] Temperament temperament)
        {
            var content = WithShortLeash(WithField(20));
            RatOf(content).Temperament = temperament;
            using var sim = NewSim(content);
            var hero = Solo(sim, Inside);
            Hit(sim, sim.TickUntilEnemyIn(Field), hero);
            var rat = LureOutWounded(sim, hero);
            Assert.That(Gain(sim, rat), Is.Zero, "precondition: not while it has a target");

            sim.Teleport(hero, JustOutside);

            Assert.That(TickHome(sim, rat, TickShare), Is.GreaterThan(5), "precondition: some way to walk");
            for (int tick = 0; tick < 20; tick++)
            {
                Assert.That(Gain(sim, rat), Is.Zero, $"tick {tick} at home");
            }
        }

        [Test]
        public void RememberedTargetLeavesTheTerritory_Heals()
        {
            using var sim = NewSim(WithShortLeash(WithWall()));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);
            Wound(sim, rat);

            sim.Teleport(hero, FarAcross);

            TickHome(sim, rat, TickShare);
        }

        [Test]
        public void TargetLeavesTheTerritory_AnotherStillInside_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var heroes = Send(sim, Inside, new float2(1.5f, 1.5f));
            var rat = LureOutWounded(sim, heroes[0]);
            sim.Teleport(heroes[1], Home + new float2(-1.8f, 0f));
            // The sensor sees the physics world of the tick before.
            sim.Tick();

            sim.Teleport(heroes[0], JustOutside);

            for (int tick = 0; tick < 5; tick++)
            {
                Assert.That(Gain(sim, rat), Is.Zero, $"tick {tick}");
                Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]), $"tick {tick}");
            }
        }

        [Test]
        public void NewTarget_EndsItAtOnce()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare), "precondition: led out");

            sim.Teleport(hero, sim.LocalPosition(rat) + new float2(2f, 0f));

            int withTarget = 0;
            for (int tick = 0; tick < 10; tick++)
            {
                int gain = Gain(sim, rat);
                bool hasTarget = TargetOf(sim, rat) != Entity.Null;
                withTarget += hasTarget ? 1 : 0;
                Assert.That(gain, Is.EqualTo(hasTarget ? 0 : TickShare), $"tick {tick}, a target: {hasTarget}");
            }

            Assert.That(withTarget, Is.GreaterThanOrEqualTo(8), "it found the hero again at once");
        }

        /// <summary>A step over the border and back gives back what that one tick is worth.</summary>
        [Test]
        public void TargetOutsideForOneTick_GivesBackOneTicksShare()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);

            sim.Teleport(hero, JustOutside);
            int gained = Gain(sim, rat);
            sim.Teleport(hero, JustInside);
            for (int tick = 0; tick < 5; tick++)
            {
                gained += Gain(sim, rat);
                Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), $"tick {tick}");
            }

            Assert.That(gained, Is.EqualTo(TickShare));
        }

        [Test]
        public void TargetDiedInside_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);

            Kill(sim, hero);

            TickHome(sim, rat, 0);
        }

        /// <summary>Raised at the entry, outside the territory, before the rat saw it dead: a group that wears an enemy down over several Rejoins loses nothing.</summary>
        [Test]
        public void TargetFellAndRejoinedOutside_DoesNotHeal([Values] bool isAttacker)
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            if (isAttacker)
            {
                Hit(sim, rat, hero);
            }

            int health = Hundredths(sim, rat);
            FallAndRejoin(sim, hero);
            Assert.That(math.distance(sim.LocalPosition(hero), Home), Is.GreaterThan(LeashRange), "precondition: it is back outside the territory");
            Assert.That(Hundredths(sim, rat), Is.EqualTo(health), "the tick of the Rejoin");

            TickHome(sim, rat, 0);
        }

        [Test]
        public void TargetLeftTheLocation_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);

            int health = Hundredths(sim, rat);
            sim.Recall(GroupOf(sim, hero));
            Assert.That(Hundredths(sim, rat), Is.EqualTo(health), "the tick of the Recall");

            TickHome(sim, rat, 0);
        }

        /// <summary>It was led out, whatever becomes of the one that did it.</summary>
        [Test]
        public void WhoLedItOutDiesOrLeaves_GoesOnHealing([Values] bool dies)
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare), "precondition: led out");

            if (dies)
            {
                Kill(sim, hero);
            }
            else
            {
                sim.Recall(GroupOf(sim, hero));
            }

            Assert.That(TickHome(sim, rat, TickShare), Is.GreaterThan(3), "precondition: some way left");
        }

        /// <summary>The location freezes while it is on its way (FreezeLocationsSystem): it is led out still when a group comes.</summary>
        [Test]
        public void LocationFreezesOnTheWay_GoesOnHealingAfterTheThaw()
        {
            const int delay = 3;
            using var sim = new SimTestWorld(WithShortLeash(WithField(20)), ticks: 1, freezeDelayTicks: delay);
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare), "precondition: led out");
            var group = GroupOf(sim, hero);
            sim.Recall(group);
            sim.Tick(delay);
            Assert.That(sim.EntityManager.HasComponent<Disabled>(rat), Is.True, "precondition: frozen");
            var place = sim.LocalPosition(rat);
            int health = Hundredths(sim, rat);

            sim.Tick(50);
            Assert.That((sim.LocalPosition(rat), Hundredths(sim, rat)), Is.EqualTo((place, health)), "it stands still and regains nothing");

            sim.SendGroup(group, Field);

            Assert.That(sim.EntityManager.IsComponentEnabled<LedOut>(rat), Is.True);
            Assert.That(Hundredths(sim, rat), Is.EqualTo(health + TickShare), "from the tick of the thaw on");
            Assert.That(TickHome(sim, rat, TickShare), Is.GreaterThan(3), "precondition: some way left");
            // It decides at the start of a tick, and got home at the end of the last one.
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<LedOut>(rat), Is.False, "home");
        }

        /// <summary>Only once the taunt is over: until then it follows its taunter.</summary>
        [Test]
        public void TauntLedItOut_HealsWhenItIsOver()
        {
            using var sim = NewSim(new TauntContent().Add(WithShortLeash(WithField(20))));
            var hero = Solo(sim, new float2(0.5f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            Taunt(sim, rat, hero);
            Wound(sim, rat);

            for (int tick = 0; tick < TauntContent.DurationTicks; tick++)
            {
                Assert.That(Gain(sim, rat), Is.Zero, $"{tick} ticks into the taunt");
            }

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(rat).Length, Is.Zero, "precondition: the taunt is over");
            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.GreaterThan(LeashRange), "precondition: it is outside");
            TickHome(sim, rat, TickShare);
        }

        /// <summary>It turns home while the taunt still holds, since it can't get at its taunter: that one led it out all the same.</summary>
        [Test]
        public void TaunterOutsideOutOfReach_Heals()
        {
            var content = WithWall();
            FieldOf(content).BlockedCells.Add(new int2(7, 0));
            using var sim = NewSim(new TauntContent().Add(WithShortLeash(content)));
            var hero = Solo(sim, new float2(10.5f, 19.3f));
            var rat = sim.TickUntilEnemyIn(Field);
            Taunt(sim, rat, hero);
            sim.Tick(15);
            Assert.That((TargetOf(sim, rat), math.distance(sim.LocalPosition(rat), Home) > 3f), Is.EqualTo((hero, true)), "precondition: it follows");
            Wound(sim, rat);

            sim.Teleport(hero, FarAcross);

            Assert.That(TickHome(sim, rat, TickShare), Is.GreaterThan(5), "precondition: some way to walk");
        }

        [Test]
        public void HitFromOutsideOnTheWay_GoesOnHealing()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);

            for (int tick = 0; tick < 8; tick++)
            {
                sim.RequestDamage(rat, 1, source: hero);
                Assert.That(Gain(sim, rat), Is.EqualTo(TickShare - 100), $"tick {tick}, less the point of the hit");
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"tick {tick}");
            }
        }

        /// <summary>Whoever hits it afterwards was never its target.</summary>
        [Test]
        public void TargetDied_HitFromOutsideOnTheWay_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var heroes = Send(sim, Inside, FarAcross);
            var rat = LureOutWounded(sim, heroes[0]);
            Kill(sim, heroes[0]);

            Hit(sim, rat, heroes[1]);

            AssertRemembersAttacker(sim, rat, heroes[1]);
            Assert.That(TickHome(sim, rat, 0), Is.GreaterThan(5), "precondition: some way to walk");
        }

        /// <summary>Back outside the territory while the rat still remembers its attack.</summary>
        [Test]
        public void TargetRecalledAndSentAgain_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            Hit(sim, rat, hero);
            int health = Hundredths(sim, rat);
            var group = GroupOf(sim, hero);

            sim.Recall(group);
            sim.SendGroup(group, Field);

            Assert.That(math.distance(sim.LocalPosition(hero), Home), Is.GreaterThan(LeashRange), "precondition: it is back outside the territory");
            AssertRemembersAttacker(sim, rat, hero);
            Assert.That(Hundredths(sim, rat), Is.EqualTo(health), "the ticks of the Recall and the Send");
            Assert.That(TickHome(sim, rat, 0), Is.GreaterThan(5), "precondition: some way to walk");
        }

        /// <summary>The poison it left on the rat makes it the last attacker anew once it is alive again.</summary>
        [Test]
        public void TargetFellAndRejoinedOutside_ItsPoisonStillHits_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Queue(new ApplyEffectRequest { Target = rat, Source = hero, EffectId = new ContentId("poison"), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            sim.Tick();
            FallAndRejoin(sim, hero);

            int health = Hundredths(sim, rat);
            int ticksAfterTheHit = 0;
            while (math.distance(sim.LocalPosition(rat), Home) > ReturnHomeDistance)
            {
                sim.Tick();
                Assert.That(Hundredths(sim, rat), Is.LessThanOrEqualTo(health), $"{ticksAfterTheHit} ticks after the poison's hit");
                ticksAfterTheHit += Hundredths(sim, rat) < health || ticksAfterTheHit > 0 ? 1 : 0;
                health = Hundredths(sim, rat);
            }

            AssertRemembersAttacker(sim, rat, hero);
            Assert.That(ticksAfterTheHit, Is.GreaterThan(1), "precondition: the poison hit it on the way");
        }

        /// <summary>The attacker is outside the territory of the one that is called, which was on its way home for a reason of its own.</summary>
        [Test]
        public void CalledAgainstOneOutsideOnTheWay_DoesNotHeal()
        {
            var content = WithShortLeash(WithField(20));
            FieldOf(content).SpawnZones.Clear();
            (RatOf(content).Clan, RatOf(content).AssistRange) = ("pack", 6f);
            using var sim = NewSim(content);
            var hero = Solo(sim, FarAcross);
            var (caller, helper) = (sim.SpawnEnemy(Rat, Field, Home - new float2(2f, 0f)), sim.SpawnEnemy(Rat, Field, Home));
            sim.Teleport(helper, Home + new float2(0f, 3f));
            Wound(sim, helper);

            Hit(sim, caller, hero);

            AssertRemembersAttacker(sim, helper, hero);
            Assert.That(TickHome(sim, helper, 0), Is.GreaterThan(5), "precondition: some way to walk");
        }

        /// <summary>Nothing led it out: it never had a target.</summary>
        [Test]
        public void PushedFromOutsideAtHome_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);
            Wound(sim, rat);

            float farthest = Push(sim, rat, hero, () => Assert.That(Hundredths(sim, rat), Is.EqualTo(WoundedHp * 100), "carried off"));

            Assert.That(farthest, Is.GreaterThan(1f), "precondition: off its spot");
            AssertRemembersAttacker(sim, rat, hero);
            TickHome(sim, rat, 0);
        }

        [Test]
        public void PushedOnTheWay_GoesOnHealing()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare), "precondition: led out");

            int health = Hundredths(sim, rat);
            Push(sim, rat, hero, () => Assert.That(Hundredths(sim, rat), Is.EqualTo(health += TickShare), "carried off"));

            TickHome(sim, rat, TickShare);
        }

        [Test]
        public void TauntedOnTheWayFromOutside_StopsHealing()
        {
            using var sim = NewSim(new TauntContent().Add(WithShortLeash(WithField(20))));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare), "precondition: led out");

            Taunt(sim, rat, hero);

            for (int tick = 0; tick < 10; tick++)
            {
                Assert.That(Gain(sim, rat), Is.Zero, $"tick {tick}");
                Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), $"tick {tick}");
            }
        }

        /// <summary>Full health doesn't end it, or the rest of the way would be free to shoot.</summary>
        [Test]
        public void FullOnTheWay_ShotFromOutside_HealsAgain()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            const int full = SturdyHp * 100;
            sim.EntityManager.SetComponentData(rat, new Health { Current = full - TickShare });
            sim.Teleport(hero, JustOutside);
            sim.Tick(3);
            Assert.That(Hundredths(sim, rat), Is.EqualTo(full), "precondition: full");

            sim.RequestDamage(rat, 5 * TickShare / 200, source: hero);

            Assert.That(Gain(sim, rat), Is.EqualTo(-3 * TickShare / 2), "the tick of the shot: two and a half shares less one");
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare));
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare / 2), "full again");
            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.GreaterThan(ReturnHomeDistance), "precondition: still on its way");
        }

        /// <summary>It may be shot before it is home though nothing had hurt it when its target left.</summary>
        [Test]
        public void UnhurtWhenTheTargetLeaves_ShotFromOutside_Heals()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = sim.TickUntilEnemyIn(Field);
            LureOut(sim, rat, hero);
            Assert.That(Hundredths(sim, rat), Is.EqualTo(SturdyHp * 100), "precondition: unhurt");
            sim.Teleport(hero, JustOutside);
            sim.Tick();

            sim.RequestDamage(rat, 5 * TickShare / 100, source: hero);

            Assert.That(Gain(sim, rat), Is.EqualTo(-4 * TickShare), "the tick of the shot");
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare));
        }

        /// <summary>One at full health is still led out, but its health is neither written nor shown.</summary>
        [Test]
        public void FullOnTheWay_WritesAndShowsNothing()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = sim.TickUntilEnemyIn(Field);
            LureOut(sim, rat, hero);
            sim.Teleport(hero, JustOutside);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<LedOut>(rat), Is.True, "precondition: led out");
            var before = (Version<Health>(sim, rat), Version<LedOut>(sim, rat));

            for (int tick = 0; tick < 8; tick++)
            {
                sim.Tick();
                Assert.That(sim.Events<HealEvent>(), Is.Empty, $"tick {tick}");
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<LedOut>(rat), Is.True, "precondition: still on its way");
            Assert.That((Version<Health>(sim, rat), Version<LedOut>(sim, rat)), Is.EqualTo(before));
        }

        [Test]
        public void HitFromOutsideAtHome_DoesNotHeal()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);
            Wound(sim, rat);
            Hit(sim, rat, hero);

            for (int tick = 0; tick < 20; tick++)
            {
                Assert.That(Gain(sim, rat), Is.Zero, $"tick {tick}");
            }
        }

        /// <summary>One that never gets home, since something carries it back out every tick.</summary>
        [Test]
        public void NeverHome_HealsToFullAndNoFurther()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);

            for (int tick = 0; tick < 6 * TicksPerSecond; tick++)
            {
                sim.Teleport(rat, Home + new float2(4f, 0f));
                sim.Tick();
                Assert.That(Hundredths(sim, rat), Is.LessThanOrEqualTo(SturdyHp * 100), $"tick {tick}");
            }

            Assert.That(Hundredths(sim, rat), Is.EqualTo(SturdyHp * 100));
        }

        /// <summary>A health of one point still comes back, at a hundredth a tick when the share is smaller.</summary>
        [TestCase(20, 2)]
        [TestCase(1, 1)]
        public void SmallHealth_NotRoundedToNothing(int percent, int expectedGain)
        {
            var content = WithShortLeash(WithField(20));
            RatOf(content).Stats.MaxHp = 1;
            using var sim = NewSim(content);
            var rules = sim.GetSingleton<DecisionRules>();
            rules.LedOutHealPercent = percent;
            sim.SetSingleton(rules);
            var hero = Solo(sim, Inside);
            var rat = sim.TickUntilEnemyIn(Field);
            LureOut(sim, rat, hero);
            sim.EntityManager.SetComponentData(rat, new Health { Current = 50 });

            sim.Teleport(hero, JustOutside);

            TickHome(sim, rat, expectedGain);
        }

        [TestCase(20, 10_000, 200)]
        [TestCase(20, 10_001, 201)]
        [TestCase(20, 1, 1)]
        [TestCase(0, 10_000, 0)]
        [TestCase(100, int.MaxValue, 214748365)]
        public void CalculateLedOutHeal_ShareOfASecond_RoundedUp(int percent, int maxHp, int expected)
        {
            var rules = new DecisionRules { LedOutHealPercent = percent };

            Assert.That(rules.CalculateLedOutHeal(maxHp, TicksPerSecond), Is.EqualTo(expected));
        }

        /// <summary>Shown as a regeneration, once a second and when it is full, with all it regained.</summary>
        [Test]
        public void Healing_ShownOnceASecond()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            // 1.4 seconds from full.
            int wounded = SturdyHp * 100 - 14 * TickShare;
            sim.EntityManager.SetComponentData(rat, new Health { Current = wounded });
            sim.Teleport(hero, JustOutside);

            var shown = new List<HealEvent>();
            for (int tick = 0; tick < 2 * TicksPerSecond; tick++)
            {
                sim.Teleport(rat, Home + new float2(4f, 0f));
                sim.Tick();
                shown.AddRange(sim.Events<HealEvent>());
            }

            Assert.That(shown.Count, Is.InRange(2, 3));
            Assert.That(shown.All(heal => heal.IsRegeneration && heal.Target == rat && heal.Amount % 100 == 0), Is.True);
            Assert.That(shown.Sum(heal => heal.Amount), Is.EqualTo(14 * TickShare));
        }

        /// <summary>A blow that takes all it has kills it: what it would regain in that tick comes after the deaths.</summary>
        [Test]
        public void KilledOnTheWay_StaysDead()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare), "precondition: led out");
            sim.EntityManager.SetHealth(rat, WoundedHp);

            sim.RequestDamage(rat, WoundedHp, source: hero);
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(sim.Events<UnitDiedEvent>().Single().Victim, Is.EqualTo(rat));
            Assert.That(sim.Events<HealEvent>(), Is.Empty);
        }

        [Test]
        public void SameSeed_SameResult()
        {
            Assert.That(HashOfALedOutRun(), Is.EqualTo(HashOfALedOutRun()));
        }

        private ulong HashOfALedOutRun()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = LureOutWounded(sim, hero);
            sim.Teleport(hero, JustOutside);
            Assert.That(Gain(sim, rat), Is.EqualTo(TickShare), "precondition: led out");
            sim.Tick(3);
            return new SimStateHasher().Hash(sim);
        }

        private Entity LureOutWounded(SimTestWorld sim, Entity hero)
        {
            var rat = sim.TickUntilEnemyIn(Field);
            LureOut(sim, rat, hero);
            Wound(sim, rat);
            return rat;
        }

        private void Wound(SimTestWorld sim, Entity rat)
        {
            sim.EntityManager.SetHealth(rat, WoundedHp);
        }

        private void Kill(SimTestWorld sim, Entity hero)
        {
            sim.RequestDamage(hero, 10 * SturdyHp);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
        }

        private void Taunt(SimTestWorld sim, Entity rat, Entity hero)
        {
            sim.Queue(new ApplyEffectRequest { Target = rat, Source = hero, EffectId = new ContentId(TauntContent.Taunted), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            sim.Tick();
        }

        /// <summary>The hero knocks the rat two tiles to the right; the ticks until it moves by itself again.</summary>
        /// <returns>The farthest it got from its home.</returns>
        private float Push(SimTestWorld sim, Entity rat, Entity hero, Action afterEachTick)
        {
            sim.Queue(new PushRequest { Target = rat, Source = hero, Direction = new float2(1f, 0f), Distance = 2f });
            float farthest = 0f;
            do
            {
                sim.Tick();
                afterEachTick();
                farthest = math.max(farthest, math.distance(sim.LocalPosition(rat), Home));
            }
            while (sim.EntityManager.IsComponentEnabled<Push>(rat));

            return farthest;
        }

        /// <summary>The precondition of whoever must not start the healing by having hit it.</summary>
        private void AssertRemembersAttacker(SimTestWorld sim, Entity rat, Entity hero)
        {
            var last = sim.EntityManager.GetComponentData<LastAttacker>(rat);
            Assert.That(last.Unit, Is.EqualTo(hero), "precondition: its last attacker");
            Assert.That(sim.GetSingleton<DecisionRules>().IsAttackRecent(last, sim.CurrentTick), Is.True, "precondition: remembered");
            Assert.That(math.distance(sim.LocalPosition(hero), Home), Is.GreaterThan(LeashRange), "precondition: outside the territory");
        }

        private uint Version<T>(SimTestWorld sim, Entity unit) where T : unmanaged, IComponentData
        {
            var handle = sim.EntityManager.GetComponentTypeHandle<T>(true);
            return sim.EntityManager.GetChunk(unit).GetChangeVersion(ref handle);
        }

        private Entity GroupOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
        }

        private int Hundredths(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthInHundredths(unit);
        }

        /// <summary>What the next tick gives the rat, in hundredths of a point.</summary>
        private int Gain(SimTestWorld sim, Entity rat)
        {
            int before = Hundredths(sim, rat);
            sim.Tick();
            return Hundredths(sim, rat) - before;
        }

        /// <summary>
        /// The rat walks home without a target and gains that much, in hundredths of a point, in every tick that finds it away from home.
        /// </summary>
        /// <returns>How many ticks it took.</returns>
        private int TickHome(SimTestWorld sim, Entity rat, int expectedGain)
        {
            int ticks = 0;
            for (; ticks < LongEnough && math.distance(sim.LocalPosition(rat), Home) > ReturnHomeDistance; ticks++)
            {
                Assert.That(Gain(sim, rat), Is.EqualTo(expectedGain), $"tick {ticks} of the way home");
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"tick {ticks} of the way home");
            }

            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.LessThanOrEqualTo(ReturnHomeDistance), "it is home");
            return ticks;
        }
    }
}
