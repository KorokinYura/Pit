using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    public sealed class HitEventTests
    {
        private const string Arena = "arena";

        [Test]
        public void AppliedHit_EmitsEventWithAmountAndLocation()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            sim.OrderSkill(hero, "slash", king);
            sim.Tick();

            var hits = HitsOn(sim, king);
            Assert.That(hits.Count, Is.EqualTo(1));
            var hit = hits[0];
            Assert.That(hit.Source, Is.EqualTo(hero));
            Assert.That(hit.Points(), Is.EqualTo(10), "slash: attack 12 against defense 120");
            Assert.That(hit.IsCritical, Is.False);
            Assert.That(hit.IsShot, Is.False, "a blow");
            Assert.That(hit.SkillId, Is.EqualTo(new ContentId("slash")));
            Assert.That(hit.TargetTeam, Is.EqualTo(TeamKind.Enemies));
            Assert.That(hit.LocationIndex, Is.EqualTo(LocationIndex(sim, Arena)));
            Assert.That(math.distance(hit.Position, sim.EntityManager.GetComponentData<LocalTransform>(king).Position.xy), Is.LessThan(1e-4f));
        }

        [Test]
        public void CritHit_EventIsCritical()
        {
            var content = new TestContent().Create();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.BaseStats.BasicCritChance = 1000;
            warrior.BaseStats.BasicCritPower = 200;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            sim.OrderSkill(hero, "slash", king);
            sim.Tick();

            var hits = HitsOn(sim, king);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].IsCritical, Is.True);
            Assert.That(hits[0].Points(), Is.EqualTo(20), "10, doubled");
        }

        [Test]
        public void DamageOverTime_EmitsEventNotCritical()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);
            int before = Hp(sim, king);
            TickUntilPoisonHits(sim, king, hero);

            var hits = HitsOn(sim, king);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].Points(), Is.EqualTo(before - Hp(sim, king)));
            Assert.That(hits[0].IsCritical, Is.False);
            Assert.That(hits[0].Source, Is.EqualTo(hero));
        }

        [Test]
        public void PoisonTick_HitIsOverTime()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);
            TickUntilPoisonHits(sim, king, hero);

            var hits = HitsOn(sim, king);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].IsOverTime, Is.True);
            Assert.That(hits[0].EffectId, Is.EqualTo(new ContentId("poison")), "names its effect");
        }

        [Test]
        public void Swing_HitIsNotOverTime()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            sim.OrderSkill(hero, "slash", king);
            sim.Tick();

            var hits = HitsOn(sim, king);
            Assert.That(hits.Count, Is.EqualTo(1), "precondition: the swing landed");
            Assert.That(hits[0].IsOverTime, Is.False);
            Assert.That(hits[0].EffectId.IsNone, Is.True, "names no effect");
        }

        /// <summary>Alike in target, source and amount: the blow's event comes first, whichever was requested first.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void EqualBlowAndPoison_FixedOrder(bool isPoisonFirst)
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            var poison = new ContentId("poison");
            sim.RequestDamage(king, 5, source: hero, effectId: isPoisonFirst ? poison : default);
            sim.RequestDamage(king, 5, source: hero, effectId: isPoisonFirst ? default : poison);
            sim.Tick();

            var hits = HitsOn(sim, king);
            Assert.That(hits.Count, Is.EqualTo(2));
            Assert.That(hits[0].IsOverTime, Is.False, "the blow first");
            Assert.That(hits[1].IsOverTime, Is.True, "then the poison");
        }

        /// <summary>Alike but for the block: the blocked one's event comes last, whichever was requested first.</summary>
        [Test]
        public void EqualHits_TheBlockedOneLast([Values] bool isBlockedFirst)
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            sim.RequestDamage(king, 5, source: hero, isBlocked: isBlockedFirst);
            sim.RequestDamage(king, 5, source: hero, isBlocked: !isBlockedFirst);
            sim.Tick();

            var hits = HitsOn(sim, king);
            Assert.That(hits.Count, Is.EqualTo(2));
            Assert.That((hits[0].IsBlocked, hits[1].IsBlocked), Is.EqualTo((false, true)));
        }

        /// <summary>
        /// A blow (0) and the ticks of two effects, alike in target, source and amount: one order, whichever was requested
        /// first. An id is a hash, so it may be negative; the blow comes first even so.
        /// </summary>
        [TestCase(0, 5, -5)]
        [TestCase(-5, 5, 0)]
        [TestCase(5, -5, 0)]
        [TestCase(-5, 0, 5)]
        public void EqualTicksOfTwoEffects_FixedOrder(int first, int second, int third)
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            foreach (int effect in new[] { first, second, third })
            {
                sim.RequestDamage(king, 5, source: hero, effectId: new ContentId(effect));
            }

            sim.Tick();

            Assert.That(HitsOn(sim, king).ConvertAll(hit => hit.EffectId.Value), Is.EqualTo(new[] { 0, 5, -5 }));
        }

        /// <summary>
        /// A blow and three arrows without a source, alike in target and amount: one order, whichever was requested first, so
        /// storage never picks the last one, whose way the recoil takes. The blow first, then the arrows by their ways.
        /// </summary>
        [TestCase(0, 1, 2, 3)]
        [TestCase(3, 2, 1, 0)]
        [TestCase(1, 0, 3, 2)]
        [TestCase(2, 3, 0, 1)]
        public void EqualBlowAndShots_FixedOrder(int first, int second, int third, int fourth)
        {
            using var sim = NewSim(new TestContent().Create());
            Solo(sim);
            var king = SpawnKing(sim);
            // The second arrow landed where it left, so it has no way.
            var ways = new float2?[] { null, new float2(-1f, 0f), float2.zero, new float2(0f, 1f) };

            foreach (int index in new[] { first, second, third, fourth })
            {
                sim.RequestDamage(king, 5, shotWay: ways[index]);
            }

            sim.Tick();

            Assert.That(HitsOn(sim, king).ConvertAll(hit => hit.IsShot ? hit.ShotWay : (float2?)null), Is.EqualTo(ways));
        }

        /// <summary>Two shots alike in all but their skill: one order, by the skill's id, whichever was requested first.</summary>
        [TestCase(5, -5)]
        [TestCase(-5, 5)]
        public void EqualShotsOfTwoSkills_FixedOrder(int first, int second)
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);

            foreach (int skill in new[] { first, second })
            {
                sim.RequestDamage(king, 5, source: hero, shotWay: new float2(1f, 0f), skillId: new ContentId(skill));
            }

            sim.Tick();

            Assert.That(HitsOn(sim, king).ConvertAll(hit => hit.SkillId), Is.EqualTo(new[] { new ContentId(-5), new ContentId(5) }));
        }

        [Test]
        public void HitOnDeadTarget_NoEvent()
        {
            using var sim = NewSim(new TestContent().Create());
            // The dead king stays (no death outcome), so the event is missing because ApplyDamageSystem skipped the hit.
            sim.DisableSystem<EnemyDeathSystem>();
            Solo(sim);
            var king = SpawnKing(sim);
            sim.EntityManager.SetHealth(king, 0);

            sim.RequestDamage(king, 5);
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(king), Is.True, "the target is still there");
            Assert.That(HitsOn(sim, king), Is.Empty);
        }

        [Test]
        public void HitAndHealEvents_GoneNextTick()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var king = SpawnKing(sim);
            sim.EntityManager.SetHealth(hero, 50);
            sim.RequestDamage(king, 5);
            sim.RequestHeal(hero, 10);

            sim.Tick();
            Assert.That(HitsOn(sim, king).Count, Is.EqualTo(1), "precondition: the hit event");
            Assert.That(HealsOn(sim, hero).Count, Is.EqualTo(1), "precondition: the heal event");

            sim.Tick();
            Assert.That(HitsOn(sim, king), Is.Empty);
            Assert.That(HealsOn(sim, hero), Is.Empty);
        }

        [Test]
        public void Heal_EmitsEventWithRestoredAmount()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            sim.EntityManager.SetHealth(hero, 70);

            sim.RequestHeal(hero, 50);
            sim.Tick();

            Assert.That(Hp(sim, hero), Is.EqualTo(100), "precondition: max HP 100");
            var heals = HealsOn(sim, hero);
            Assert.That(heals.Count, Is.EqualTo(1));
            Assert.That(heals[0].Points(), Is.EqualTo(30), "30 HP were missing");
            Assert.That(heals[0].LocationIndex, Is.EqualTo(LocationIndex(sim, Arena)));
            Assert.That(math.distance(heals[0].Position, sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy), Is.LessThan(1e-4f));
        }

        [Test]
        public void HealAtFullHealth_NoEvent()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            Assert.That(Hp(sim, hero), Is.EqualTo(100), "precondition: full health");

            sim.RequestHeal(hero, 50);
            sim.Tick();

            Assert.That(HealsOn(sim, hero), Is.Empty);
        }

        private SimTestWorld NewSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, decisions: false);
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        /// <summary>A rat king (120 HP, defense 2) next to the hero.</summary>
        private Entity SpawnKing(SimTestWorld sim)
        {
            return sim.SpawnEnemy("rat_king", Arena, new float2(2.5f, 1.5f));
        }

        /// <summary>Poisons the target from the source and ticks until the poison's first damage, within a second.</summary>
        private void TickUntilPoisonHits(SimTestWorld sim, Entity target, Entity source)
        {
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId("poison"), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), Source = source, RemainingTicks = 50 });

            int before = Hp(sim, target);
            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            for (int tick = 0; tick < ticksPerSecond && Hp(sim, target) == before; tick++)
            {
                sim.Tick();
            }

            Assert.That(Hp(sim, target), Is.LessThan(before), "precondition: the poison hit");
        }

        private List<HitEvent> HitsOn(SimTestWorld sim, Entity target)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            using var events = query.ToComponentDataArray<HitEvent>(Allocator.Temp);
            var hits = new List<HitEvent>();
            foreach (var hit in events)
            {
                if (hit.Target == target)
                {
                    hits.Add(hit);
                }
            }

            return hits;
        }

        private List<HealEvent> HealsOn(SimTestWorld sim, Entity target)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HealEvent>());
            using var events = query.ToComponentDataArray<HealEvent>(Allocator.Temp);
            var heals = new List<HealEvent>();
            foreach (var heal in events)
            {
                if (heal.Target == target)
                {
                    heals.Add(heal);
                }
            }

            return heals;
        }

        private int LocationIndex(SimTestWorld sim, string locationKey)
        {
            return sim.EntityManager.GetComponentData<Location>(sim.GetLocation(locationKey)).Index;
        }

        private int Hp(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }
    }
}
