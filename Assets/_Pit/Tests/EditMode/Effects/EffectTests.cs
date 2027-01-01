using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Effects
{
    public sealed class EffectTests
    {
        private const string BattleCry = "battle_cry_fx";
        private const string Poison = "poison";

        [TestCase(0u, 30, true)]
        [TestCase(10u, 30, false)]
        [TestCase(29u, 30, false)]
        [TestCase(60u, 30, true)]
        [TestCase(7u, 1, true)]
        public void IsHitTick_DivisibleByInterval(uint tick, int intervalTicks, bool expected)
        {
            Assert.That(new TestConfig().CreateEffectRules().IsHitTick(tick, intervalTicks), Is.EqualTo(expected));
        }

        [Test]
        public void LandChance_ReducedByResist()
        {
            var rules = new TestConfig().CreateEffectRules();
            Assert.That(rules.CalculateLandChancePermille(500, 0), Is.EqualTo(500));
            Assert.That(rules.CalculateLandChancePermille(500, 100), Is.EqualTo(250));
        }

        /// <summary>The percents of both attacks together, then the power, rounded down once at the end.</summary>
        [TestCase(1500, 40, 0, 0, 100, 600)]
        [TestCase(1500, 40, 0, 0, 120, 720)]
        [TestCase(1501, 40, 0, 0, 120, 720)]
        [TestCase(10000, 0, 800, 50, 100, 400)]
        [TestCase(1500, 30, 900, 50, 100, 900)]
        [TestCase(1600, 0, 1600, 0, 100, 0)]
        public void HitDamage_PercentsOfBothAttacks_ThenPower(int attack, int attackPercent, int magicAttack, int magicPercent, int powerPercent, int expected)
        {
            Assert.That(new TestConfig().CreateEffectRules().CalculateHitDamage(attack, attackPercent, magicAttack, magicPercent, powerPercent, 0), Is.EqualTo(expected));
        }

        [Test]
        public void HitDamage_TinyAttack_AtLeastAPoint()
        {
            var rules = new TestConfig().CreateEffectRules();

            Assert.That(rules.CalculateHitDamage(100, 40, 0, 0, 100, 0), Is.EqualTo(100));
            Assert.That(rules.CalculateHitDamage(0, 0, 0, 40, 100, 0), Is.EqualTo(100));
        }

        [Test]
        public void HitDamage_HugeAttack_NoOverflow()
        {
            var rules = new TestConfig().CreateEffectRules();

            Assert.That(rules.CalculateHitDamage(1_000_000_000, 40, 1_000_000_000, 40, 200, 0), Is.EqualTo(1_600_000_000));
            Assert.That(rules.CalculateHitDamage(int.MaxValue, 200, int.MaxValue, 200, 200, 0), Is.EqualTo(int.MaxValue), "no more than a health holds");
            Assert.That(rules.CalculateHitDamage(int.MaxValue, 200, int.MaxValue, 200, ActiveEffect.MaxStrength, 0), Is.EqualTo(int.MaxValue), "no overflow at the greatest strength");
        }

        /// <summary>HealDealt raises the part from magic attack alone, before the one rounding.</summary>
        [TestCase(0, 0, 2000, 35, 100, 20, 840)]
        [TestCase(0, 0, 1601, 35, 140, 20, 941)]
        [TestCase(1000, 50, 2000, 35, 100, 20, 1340)]
        [TestCase(0, 0, 1063, 35, 140, 15, 599, Description = "599.0005: rounded once")]
        [TestCase(0, 0, 2000, 35, 100, -100, 100)]
        public void HitDamage_HealDealt_RaisesTheMagicPart(int attack, int attackPercent, int magicAttack, int magicPercent, int powerPercent, int healDealt, int expected)
        {
            Assert.That(new TestConfig().CreateEffectRules().CalculateHitDamage(attack, attackPercent, magicAttack, magicPercent, powerPercent, healDealt), Is.EqualTo(expected));
        }

        [TestCase(0u, 10, true)]
        [TestCase(9u, 10, false)]
        [TestCase(10u, 10, true)]
        [TestCase(10u, 20, false)]
        [TestCase(40u, 20, true)]
        public void IsSecondTick_DivisibleByTicksPerSecond(uint tick, int ticksPerSecond, bool expected)
        {
            Assert.That(new TestConfig().CreateEffectRules().IsSecondTick(tick, ticksPerSecond), Is.EqualTo(expected));
        }

        [Test]
        public void Buff_AlwaysLands_EvenWithHugeResist()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim, debuffResist: 1000);
            var randomBefore = sim.GetSingleton<SimRandom>().Value.state;
            RequestEffect(sim, target, BattleCry, 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(1));
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(12));
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomBefore), "a buff must not consume randomness");
        }

        [Test]
        public void Debuff_ChanceReducedByResist()
        {
            Assert.That(Landed(0), Is.InRange(900, 1100));
            Assert.That(Landed(100), Is.InRange(400, 600));
        }

        [Test]
        public void Reapply_RefreshesNotStacks()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            var firstSource = sim.EntityManager.CreateEntity();
            var secondSource = sim.EntityManager.CreateEntity();
            RequestEffect(sim, target, BattleCry, 1000, firstSource);
            sim.Tick();
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            var shortened = effects[0];
            shortened.RemainingTicks = 3;
            effects[0] = shortened;

            RequestEffect(sim, target, BattleCry, 1000, secondSource);
            sim.Tick();

            effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            Assert.That(effects.Length, Is.EqualTo(1));
            Assert.That(effects[0].RemainingTicks, Is.EqualTo(100));
            Assert.That(effects[0].Source, Is.EqualTo(secondSource));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(target).Length, Is.EqualTo(1));
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(12));
        }

        [Test]
        public void SameEffectTwiceInOneTick_LandsOnce()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, 1000);
            RequestEffect(sim, target, BattleCry, 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(target).Length, Is.EqualTo(1));
        }

        [Test]
        public void UnknownEffect_SkippedAndRequestDestroyed()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, "missing_fx", 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<ApplyEffectRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void Rolls_DoNotDependOnRequestEntityOrder()
        {
            // The same requests created in opposite orders land on the same targets.
            Assert.That(LandedTargets(reverse: true), Is.EqualTo(LandedTargets(reverse: false)));
        }

        [Test]
        public void Expiry_RemovesModifierAndRecalculates()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, 1000);
            sim.Tick();

            sim.Tick(99);
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(12));

            sim.Tick();
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(target).Length, Is.EqualTo(0));
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(10));
        }

        /// <summary>A toggle's effect lasts 0 ticks in its asset: endless, never counted down (Plan 06 M4), and refreshed as any other.</summary>
        [Test]
        public void Endless_NeverRunsOut()
        {
            using var sim = new SimTestWorld(new ToggleContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, ToggleContent.BerserkerEffect, 1000);

            sim.Tick(300);
            var held = sim.EntityManager.GetBuffer<ActiveEffect>(target).AsNativeArray().ToArray();
            Assert.That(held.Select(effect => effect.RemainingTicks), Is.EqualTo(new[] { ActiveEffect.Endless }));
            Assert.That(ModifiersOf(sim, target, ToggleContent.BerserkerEffect).Length, Is.EqualTo(2));

            var source = sim.EntityManager.CreateEntity();
            RequestEffect(sim, target, ToggleContent.BerserkerEffect, 1000, source);
            sim.Tick();
            var refreshed = sim.EntityManager.GetBuffer<ActiveEffect>(target).AsNativeArray().ToArray().Single();
            Assert.That((refreshed.Source, refreshed.RemainingTicks), Is.EqualTo((source, ActiveEffect.Endless)), "an equal level lands: it lasts as long");
        }

        [Test]
        public void Poison_DamagesOncePerSecondThenExpires()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Poison), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), RemainingTicks = 50 });

            sim.Tick(9);
            Assert.That(sim.EntityManager.HealthOf(target), Is.EqualTo(100));
            sim.Tick();
            Assert.That(sim.EntityManager.HealthOf(target), Is.EqualTo(97));

            sim.Tick(50);

            Assert.That(sim.EntityManager.HealthOf(target), Is.EqualTo(85));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(DamageRequests(sim).Length, Is.EqualTo(0));
        }

        /// <summary>
        /// Damage over time hits once per its interval (Yura, 2026-12-23), by the clock and not counted from the tick it was
        /// applied on, so an application makes the same number of hits whenever it lands.
        /// </summary>
        [TestCase(0)]
        [TestCase(7)]
        [TestCase(29)]
        public void DamageOverTime_HitsOncePerInterval(int ticksBefore)
        {
            using var sim = new SimTestWorld(SlowPoison());
            var target = CreateTarget(sim);
            sim.Tick(ticksBefore);
            RequestEffect(sim, target, Poison, 1000);

            var hits = HitsWithin(sim, target, 70);

            Assert.That(hits.Select(hit => hit.Damage), Is.EqualTo(new[] { PointReads.Hundredths(8), PointReads.Hundredths(8) }));
            Assert.That(hits[1].Tick - hits[0].Tick, Is.EqualTo(30));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0), "it ran out");
        }

        /// <summary>A refresh more often than the interval never holds the hits back.</summary>
        [Test]
        public void DamageOverTime_RefreshedOften_KeepsHitting()
        {
            using var sim = new SimTestWorld(SlowPoison());
            var target = CreateTarget(sim);
            int hits = 0;
            for (int i = 0; i < 9; i++)
            {
                RequestEffect(sim, target, Poison, 1000);
                hits += HitsWithin(sim, target, 10).Count;
            }

            Assert.That(hits, Is.EqualTo(3), "90 ticks in a row hold three hits");
        }

        /// <summary>
        /// A buff's modifiers are its effect asset's scaled by the power of the level it was cast at: battle_cry at level 3
        /// (LevelledContent, power 150) turns battle_cry_fx's +20% attack into +30%.
        /// </summary>
        [Test]
        public void Buff_Level3_ModifiersScaledByPower()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create(), decisions: false);
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.SetKnownLevel(hero, "battle_cry", 3);

            sim.OrderSkill(hero, "battle_cry", hero);
            sim.Tick();

            var modifiers = ModifiersOf(sim, hero, BattleCry);
            Assert.That(modifiers.Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.Attack, 0, 30) }));
            var effect = sim.EntityManager.GetBuffer<ActiveEffect>(hero)[0];
            Assert.That((effect.Level, effect.PowerPercent), Is.EqualTo((3, 150)));
        }

        /// <summary>A flat or percent modifier scaled by power rounds toward zero.</summary>
        [Test]
        public void ScaleModifier_RoundsTowardZero()
        {
            var rules = new TestConfig().CreateEffectRules();
            var scaled = rules.ScaleModifier(new StatModifier { Stat = StatType.Defense, Flat = -5, Percent = 7 }, 150);

            Assert.That((scaled.Stat, scaled.Flat, scaled.Percent), Is.EqualTo((StatType.Defense, -7, 10)));
            Assert.That(rules.ScaleByPower(3, 125), Is.EqualTo(3));
        }

        /// <summary>The rat king's poison as it ships: two hits, each half of its attack, whatever the target's defense.</summary>
        [Test]
        public void RatKingPoison_TwoHitsOfHalfItsAttack()
        {
            var content = new ShippedContent().Create();
            int attack = content.Enemies.Find(enemy => enemy.Key == "rat_king").Stats.Attack;
            using var sim = new SimTestWorld(content);
            var target = CreateTarget(sim);
            RequestEffect(sim, target, Poison, 1000, attack: attack);

            var hits = HitsWithin(sim, target, 70);

            Assert.That(hits.Select(hit => hit.Damage), Is.EqualTo(new[] { PointReads.Hundredths(attack) / 2, PointReads.Hundredths(attack) / 2 }));
        }

        /// <summary>
        /// Applications of one level and strength in the same tick land by their attacks whatever order their requests were
        /// made in, so the damage left is the same one.
        /// </summary>
        [Test]
        public void SameTick_OtherAttacks_SameDamageLeft([Values] bool isMagic, [Values] bool reverse)
        {
            var content = new TestContent().Create();
            content.Effects.Find(effect => effect.Key == Poison).HitMagicAttackPercent = 30;
            using var sim = new SimTestWorld(content);
            var target = CreateTarget(sim);
            foreach (int more in reverse ? new[] { 10, 0 } : new[] { 0, 10 })
            {
                RequestEffect(sim, target, Poison, 1000, attack: isMagic ? 10 : 10 + more, magicAttack: isMagic ? 10 + more : 10);
            }

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).AsNativeArray().ToArray().Single().HitDamage, Is.EqualTo(PointReads.Hundredths(9)), "30% of 10 and of 20");
        }

        /// <summary>A debuff's damage over time scales with its power too: poison's 3 at 200% hits for 6.</summary>
        [Test]
        public void Debuff_PowerScalesDamageOverTime()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, Poison, 1000, level: 2, powerPercent: 200);
            sim.Tick();
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(1), "precondition: landed");

            // Any ten ticks in a row hold exactly one second's tick.
            sim.Tick(10);

            Assert.That(sim.EntityManager.HealthOf(target), Is.EqualTo(94));
        }

        /// <summary>The stronger damage over time stays, poison's as bleeding's (BleedingTests): 30% of 10 is 3, of 20 it is 6.</summary>
        [Test]
        public void Poison_StrongerOfLowerLevel_Replaces()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, Poison, 1000, level: 2, attack: 10);
            sim.Tick();

            RequestEffect(sim, target, Poison, 1000, level: 1, attack: 20);
            sim.Tick();

            var held = sim.EntityManager.GetBuffer<ActiveEffect>(target).AsNativeArray().ToArray().Single();
            Assert.That((held.Level, PointReads.WholePoints(held.HitDamage), held.RemainingTicks), Is.EqualTo((1, 6, 50)));
        }

        /// <summary>
        /// Only damage over time is compared by its damage (BleedingTests): a debuff without it goes by its level, however
        /// hard its source hits.
        /// </summary>
        [Test]
        public void DebuffWithoutDamage_GoesByLevel()
        {
            const string slow = "slow_fx";
            var content = new TestContent().Create();
            content.Effects.Add(new EffectDefinition { Key = slow, IsDebuff = true, DurationTicks = 50 });
            using var sim = new SimTestWorld(content);
            var target = CreateTarget(sim);
            RequestEffect(sim, target, slow, 1000, level: 2);
            sim.Tick();

            RequestEffect(sim, target, slow, 1000, level: 1, attack: 1000);
            sim.Tick();
            var held = sim.EntityManager.GetBuffer<ActiveEffect>(target).AsNativeArray().ToArray().Single();
            Assert.That((held.Level, held.RemainingTicks), Is.EqualTo((2, 49)), "a lower level is refused");

            RequestEffect(sim, target, slow, 1000, level: 3, attack: 1);
            sim.Tick();
            held = sim.EntityManager.GetBuffer<ActiveEffect>(target).AsNativeArray().ToArray().Single();
            Assert.That((held.Level, held.RemainingTicks), Is.EqualTo((3, 50)), "a higher one replaces");
        }

        /// <summary>
        /// A refresh at another power replaces the effect's modifiers with the new power's, never adds them to the old ones;
        /// the effect takes the new level and power. A lower level is refused instead (ExclusiveEffectsTests).
        /// </summary>
        [Test]
        public void Refresh_OtherPower_ReplacesModifiers()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, 1000);
            sim.Tick();

            RequestEffect(sim, target, BattleCry, 1000, level: 3, powerPercent: 150);
            sim.Tick();

            Assert.That(ModifiersOf(sim, target, BattleCry).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 30 }));
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(13), "10 + 30%");
            var effect = sim.EntityManager.GetBuffer<ActiveEffect>(target)[0];
            Assert.That((effect.Level, effect.PowerPercent, effect.RemainingTicks), Is.EqualTo((3, 150, 100)));
        }

        /// <summary>
        /// Two applications of one effect at different powers in the same tick land in content order (the lower level
        /// first), whatever order their requests were made in: the unit ends with one set of modifiers, the last one's.
        /// </summary>
        [Test]
        public void SameTick_OtherPowers_OneSetOfModifiers([Values] bool reverse)
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            var source = sim.EntityManager.CreateEntity();
            if (reverse)
            {
                RequestEffect(sim, target, BattleCry, 1000, source, level: 3, powerPercent: 150);
                RequestEffect(sim, target, BattleCry, 1000, source);
            }
            else
            {
                RequestEffect(sim, target, BattleCry, 1000, source);
                RequestEffect(sim, target, BattleCry, 1000, source, level: 3, powerPercent: 150);
            }

            sim.Tick();

            Assert.That(ModifiersOf(sim, target, BattleCry).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 30 }));
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            Assert.That(effects.Length, Is.EqualTo(1));
            Assert.That((effects[0].Level, effects[0].PowerPercent), Is.EqualTo((3, 150)));
        }

        [Test]
        public void DeadTarget_GetsNoEffect()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            sim.EntityManager.SetComponentEnabled<Dead>(target, true);
            RequestEffect(sim, target, BattleCry, 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<ApplyEffectRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void DeadUnit_EffectsDoNotTick()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Poison), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), RemainingTicks = 50 });
            sim.EntityManager.SetComponentEnabled<Dead>(target, true);

            sim.Tick(20);

            Assert.That(DamageRequests(sim).Length, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].RemainingTicks, Is.EqualTo(50));
        }

        [Test]
        public void DotHit_SourceAliveInTargetsLocation_CreditedToSource()
        {
            using var sim = UnitSim();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "field", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(source));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source));
        }

        [Test]
        public void DotHit_SourceDead_HasNoSource()
        {
            using var sim = UnitSim();
            sim.DisableSystem<EnemyDeathSystem>();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "field", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);
            sim.EntityManager.SetComponentEnabled<Dead>(source, true);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source), "the effect keeps its source");
        }

        [Test]
        public void DotHit_SourceInAnotherLocation_HasNoSource()
        {
            using var sim = UnitSim();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source), "the effect keeps its source");
        }

        [Test]
        public void DotHit_SourceDestroyed_HasNoSource()
        {
            using var sim = UnitSim();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "field", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);
            sim.EntityManager.DestroyEntity(source);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source), "the effect keeps its source");
        }

        /// <summary>A bootstrapped test world without AI decisions, so only the tests' effects act.</summary>
        private SimTestWorld UnitSim()
        {
            var sim = new SimTestWorld();
            try
            {
                sim.Tick();
                sim.DisableDecisions();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Poisons <paramref name="target"/> from <paramref name="source"/> and marks the source as its last damager, so
        /// a hit without a source shows as Entity.Null.
        /// </summary>
        private void AddPoison(SimTestWorld sim, Entity target, Entity source)
        {
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Poison), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), Source = source, RemainingTicks = 50 });
            sim.EntityManager.SetComponentData(target, new LastDamagedBy { Source = source });
        }

        /// <summary>Ticks until the next poison hit on <paramref name="target"/> (at most one second).</summary>
        private void TickUntilPoisonHit(SimTestWorld sim, Entity target)
        {
            int before = sim.EntityManager.HealthOf(target);
            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            for (int tick = 0; tick < ticksPerSecond && sim.EntityManager.HealthOf(target) == before; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.HealthOf(target), Is.LessThan(before), "precondition: the poison hit");
        }

        /// <summary>How many of 2000 fresh targets a 500 permille poison lands on.</summary>
        private int Landed(int debuffResist)
        {
            const int targetCount = 2000;
            using var sim = new SimTestWorld();
            var targets = new Entity[targetCount];
            for (int i = 0; i < targetCount; i++)
            {
                targets[i] = CreateTarget(sim, debuffResist: debuffResist);
                RequestEffect(sim, targets[i], Poison, 500);
            }

            sim.Tick();

            int landed = 0;
            foreach (var target in targets)
            {
                landed += sim.EntityManager.GetBuffer<ActiveEffect>(target).Length;
            }

            return landed;
        }

        /// <summary>Which of 20 targets (by creation order) a 500 permille poison lands on.</summary>
        private bool[] LandedTargets(bool reverse)
        {
            const int targetCount = 20;
            using var sim = new SimTestWorld();
            var targets = new Entity[targetCount];
            for (int i = 0; i < targetCount; i++)
            {
                targets[i] = CreateTarget(sim);
                sim.EntityManager.AddComponentData(targets[i], new PersistentId { Value = (ulong)(i + 1) });
            }

            for (int i = 0; i < targetCount; i++)
            {
                RequestEffect(sim, targets[reverse ? targetCount - 1 - i : i], Poison, 500);
            }

            sim.Tick();

            var landed = new bool[targetCount];
            for (int i = 0; i < targetCount; i++)
            {
                landed[i] = sim.EntityManager.GetBuffer<ActiveEffect>(targets[i]).Length > 0;
            }

            return landed;
        }

        /// <summary>An effect target like a unit: stats with Attack 10, health 100, effect and modifier buffers, damage source, alive.</summary>
        private Entity CreateTarget(SimTestWorld sim, int debuffResist = 0)
        {
            var target = sim.CreateStatEntity(maxHp: 100, currentHp: 100);
            var stats = sim.EntityManager.GetComponentData<BaseStats>(target).Value;
            stats.Attack = 10;
            stats.DebuffResist = debuffResist;
            sim.EntityManager.SetComponentData(target, new BaseStats { Value = stats });
            sim.EntityManager.SetComponentData(target, new FinalStats { Value = sim.GetSingleton<StatRules>().CalculateFinalStats(stats) });
            sim.EntityManager.AddBuffer<ActiveEffect>(target);
            sim.EntityManager.AddComponentData(target, new LastDamagedBy { Source = Entity.Null });
            sim.EntityManager.AddComponent<Dead>(target);
            sim.EntityManager.SetComponentEnabled<Dead>(target, false);
            sim.EntityManager.AddComponent<Stunned>(target);
            sim.EntityManager.SetComponentEnabled<Stunned>(target, false);
            return target;
        }

        private void RequestEffect(SimTestWorld sim, Entity target, string effectKey, int chancePermille, Entity source = default, int level = 1, int powerPercent = 100, int attack = 10, int magicAttack = 0)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId(effectKey), ChancePermille = chancePermille, Level = level, PowerPercent = powerPercent, Attack = PointReads.Hundredths(attack), MagicAttack = PointReads.Hundredths(magicAttack) });
        }

        /// <summary>The test content with a poison that takes 80% of attack every 30 ticks for 60.</summary>
        private ContentDefinitions SlowPoison()
        {
            var content = new TestContent().Create();
            var poison = content.Effects.Find(effect => effect.Key == Poison);
            (poison.HitAttackPercent, poison.HitIntervalTicks, poison.DurationTicks) = (80, 30, 60);
            return content;
        }

        /// <summary>Runs this many ticks; each drop of the target's health, in hundredths of a point, with how many of them had run.</summary>
        private List<(int Tick, int Damage)> HitsWithin(SimTestWorld sim, Entity target, int ticks)
        {
            var hits = new List<(int Tick, int Damage)>();
            int health = sim.EntityManager.HealthInHundredths(target);
            for (int tick = 1; tick <= ticks; tick++)
            {
                sim.Tick();
                int left = sim.EntityManager.HealthInHundredths(target);
                if (left != health)
                {
                    hits.Add((tick, health - left));
                }

                health = left;
            }

            return hits;
        }

        private StatModifier[] ModifiersOf(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<StatModifier>(unit).AsNativeArray().ToArray().Where(modifier => modifier.SourceEffectId == id).ToArray();
        }

        private DamageRequest[] DamageRequests(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DamageRequest>());
            using var requests = query.ToComponentDataArray<DamageRequest>(Allocator.Temp);
            return requests.ToArray();
        }
    }
}
