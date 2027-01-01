using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Effects
{
    /// <summary>
    /// Healing over time (Plan 07 M3), on RenewalContent: warriors with staves cast Renewal on a wounded one in the arena, and it
    /// gives that one 35% of the magic attack it landed with, six times, two seconds apart. The warriors have 100 000 health.
    /// </summary>
    public sealed class HealOverTimeTests : ControlFixture
    {
        private const string Renewal = RenewalContent.Renewal;
        private const string Effect = RenewalContent.RenewalEffect;
        /// <summary>35% of 20 magic attack, in hundredths of a point as every heal here.</summary>
        private const int LightHeal = 700;
        /// <summary>35% of 40.</summary>
        private const int HeavyHeal = 1400;
        /// <summary>Longer than a Renewal, so that one more hit would show.</summary>
        private const int WholeTicks = RenewalContent.RenewalTicks + 25;
        private const int Wounded = 100;

        [Test]
        public void Hits_ThirtyFivePercentOfMagicAttack_SixTimes()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);

            CastRenewal(sim, healer, hurt);
            var heals = HealsOverTime(sim, WholeTicks);

            Assert.That(heals.Select(heal => (heal.Target, heal.Amount)), Is.EqualTo(Enumerable.Repeat((hurt, LightHeal), 6)));
            Assert.That(heals.Zip(heals.Skip(1), (one, next) => next.Tick - one.Tick), Is.All.EqualTo((uint)RenewalContent.HitTicks));
            Assert.That(sim.EntityManager.HealthInHundredths(hurt), Is.EqualTo(PointReads.Hundredths(Wounded) + 6 * LightHeal));
            Assert.That(EffectsOn(sim, hurt), Is.Empty, "it is over");
        }

        /// <summary>The hits go by the clock: one that lands anew just before a hit doesn't hold it back.</summary>
        [Test]
        public void Refreshed_HitsGoOnByTheClock()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LandRenewal(sim, hurt, healer, magicAttack: 20);
            TickToTheTickBeforeAHit(sim);

            LandRenewal(sim, hurt, healer, magicAttack: 20);
            var heals = HealsOn(sim).ToList();
            heals.AddRange(HealsOverTime(sim, RenewalContent.HitTicks));

            Assert.That(heals.Select(heal => heal.Amount), Is.EqualTo(new[] { LightHeal, LightHeal }));
            Assert.That(heals[1].Tick - heals[0].Tick, Is.EqualTo((uint)RenewalContent.HitTicks));
        }

        public enum Parting
        {
            Dies,
            ChangesStaff,
            Leaves,
        }

        [Test]
        public void HealerGoneOrChanged_HealsOnAlike([Values] Parting parting)
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim, isOneGroup: false);
            CastRenewal(sim, healer, hurt);

            switch (parting)
            {
                case Parting.Dies:
                    sim.RequestDamage(healer, 1_000_000);
                    sim.Tick();
                    Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(healer), Is.True, "precondition");
                    break;
                case Parting.ChangesStaff:
                    Hold(sim, healer, RenewalContent.HeavyStaff);
                    sim.Tick();
                    Assert.That(sim.EntityManager.StatsInPoints(healer).MagicAttack, Is.EqualTo(40), "precondition");
                    break;
                default:
                    sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(healer).Group);
                    sim.Tick();
                    Assert.That(sim.EntityManager.HasComponent<FinalStats>(healer), Is.True, "precondition");
                    break;
            }

            Assert.That(HealsOverTime(sim, 60).Select(heal => (heal.Target, heal.Amount)), Is.EqualTo(Enumerable.Repeat((hurt, LightHeal), 3)));
        }

        [Test]
        public void FullHealth_NoHeal()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            sim.EntityManager.SetHealth(hurt, sim.EntityManager.MaxHealthOf(hurt));

            LandRenewal(sim, hurt, healer, magicAttack: 20);

            Assert.That(HealsOverTime(sim, 60), Is.Empty);
            Assert.That(EffectsOn(sim, hurt), Is.Not.Empty, "precondition: it runs");
        }

        [Test]
        public void Dead_NoHeal()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LandRenewal(sim, hurt, healer, magicAttack: 20);

            sim.RequestDamage(hurt, 1_000_000);

            Assert.That(HealsOverTime(sim, 60), Is.Empty);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hurt), Is.True);
        }

        /// <summary>35% of 20 at 140% is 9.8, of 40 it is 14: the better staff's, though of the first level.</summary>
        [Test]
        public void Stronger_OfLowerLevel_ReplacesAndStartsAnew()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LandRenewal(sim, hurt, healer, magicAttack: 20, level: 3, powerPercent: 140);
            sim.Tick(25);
            Hold(sim, healer, RenewalContent.HeavyStaff);

            CastRenewal(sim, healer, hurt);

            var held = EffectOn(sim, hurt, Effect);
            Assert.That((held.Source, held.Level, held.HitDamage, held.RemainingTicks), Is.EqualTo((healer, 1, HeavyHeal, RenewalContent.RenewalTicks)));
        }

        /// <summary>35% of 28 at 100% and of 20 at 140% are both 9.8.</summary>
        [Test]
        public void Equal_OfLowerLevel_StartsAnew()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LandRenewal(sim, hurt, healer, magicAttack: 20, level: 3, powerPercent: 140);
            sim.Tick(25);

            LandRenewal(sim, hurt, healer, magicAttack: 28);

            var held = EffectOn(sim, hurt, Effect);
            Assert.That((held.Level, held.HitDamage, held.RemainingTicks), Is.EqualTo((1, 980, RenewalContent.RenewalTicks)));
        }

        /// <summary>A cast that would land weaker than what is held, whatever its level, is refused at its start: neither mana nor cooldown is spent.</summary>
        [Test]
        public void Weaker_OfHigherLevel_RefusedAtTheStart_NothingSpent()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            sim.SetKnownLevel(healer, Renewal, 3);
            LandRenewal(sim, hurt, hurt, magicAttack: 40);
            int mana = sim.EntityManager.GetComponentData<Mana>(healer).Current;

            Use(sim, healer, Renewal, hurt);

            Assert.That(Result(sim, healer), Is.EqualTo(SkillUseResult.StrongerEffectActive));
            Assert.That((sim.EntityManager.GetComponentData<Mana>(healer).Current, IsCoolingDown(sim, healer, Renewal), IsSwinging(sim, healer)), Is.EqualTo((mana, false, false)));
            Assert.That(EffectOn(sim, hurt, Effect).Source, Is.EqualTo(hurt));
        }

        /// <summary>The start counts Mending staff too: 35% of 20 is 7, with it 8.4, above a held 7.7.</summary>
        [Test]
        public void StartCheck_CountsHealDealt([Values] bool isMending)
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LearnMending(sim, healer, isMending);
            LandRenewal(sim, hurt, hurt, magicAttack: 22);

            Use(sim, healer, Renewal, hurt);

            Assert.That(Result(sim, healer), Is.EqualTo(isMending ? SkillUseResult.Used : SkillUseResult.StrongerEffectActive));
        }

        [Test]
        public void MendingStaff_RaisesEveryHit([Values] bool isMending)
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LearnMending(sim, healer, isMending);

            CastRenewal(sim, healer, hurt);

            Assert.That(HealsOverTime(sim, 40).Select(heal => heal.Amount), Is.EqualTo(Enumerable.Repeat(isMending ? 840 : LightHeal, 2)));
        }

        /// <summary>The one-handed staff goes in the middle of the cast: what lands counts the stats of its impact.</summary>
        [Test]
        public void MendingStaff_TakenOffMidCast_LandsWithoutIt()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LearnMending(sim, healer, true);
            Use(sim, healer, Renewal, hurt);

            Hold(sim, healer, RenewalContent.LongStaff);
            TickUntilRenewed(sim, healer, hurt);

            Assert.That(EffectOn(sim, hurt, Effect).HitDamage, Is.EqualTo(LightHeal));
        }

        [Test]
        public void MendingStaff_TakenOffWhileItRuns_KeepsWhatItLandedWith()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LearnMending(sim, healer, true);
            CastRenewal(sim, healer, hurt);

            Hold(sim, healer, RenewalContent.LongStaff);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(healer).Value.HealDealt, Is.Zero, "precondition");

            Assert.That(HealsOverTime(sim, 40).Select(heal => heal.Amount), Is.EqualTo(Enumerable.Repeat(840, 2)));
        }

        /// <summary>Requests of one tick and one source that differ only in HealDealt: the stronger stays, whichever was made first.</summary>
        [Test]
        public void SameTick_StrongerByHealDealtStays([Values] bool reverse)
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);

            foreach (int healDealt in reverse ? new[] { 0, 20 } : new[] { 20, 0 })
            {
                RequestRenewal(sim, hurt, healer, magicAttack: 20, healDealt: healDealt);
            }

            sim.Tick();

            Assert.That(EffectOn(sim, hurt, Effect).HitDamage, Is.EqualTo(840));
        }

        /// <summary>A poison and a Renewal that hit in one tick: both count, the heal first.</summary>
        [Test]
        public void BesidePoison_BothHit()
        {
            using var sim = NewSim(Renews());
            var (healer, hurt) = HealerAndHurt(sim);
            LandRenewal(sim, hurt, healer, magicAttack: 20);
            Land(sim, hurt, "poison");
            int poison = EffectOn(sim, hurt, "poison").HitDamage;
            int health = sim.EntityManager.HealthInHundredths(hurt);

            TickToTheTickBeforeAHit(sim);
            int before = sim.EntityManager.HealthInHundredths(hurt);
            sim.Tick();

            Assert.That(health, Is.GreaterThanOrEqualTo(before), "precondition");
            Assert.That(Hits(sim).Single().Amount, Is.EqualTo(poison), "precondition: both in this tick");
            Assert.That(sim.EntityManager.HealthInHundredths(hurt) - before, Is.EqualTo(LightHeal - poison));
        }

        private ContentDefinitions Renews()
        {
            return new RenewalContent().Add(StunningContent());
        }

        /// <summary>One with the light staff that knows Renewal, and a wounded one beside it, both in the middle of the arena.</summary>
        private (Entity Healer, Entity Hurt) HealerAndHurt(SimTestWorld sim, bool isOneGroup = true)
        {
            var healer = sim.Hire("healer", "warrior");
            var hurt = sim.Hire("hurt", "warrior");
            foreach (var group in isOneGroup ? new[] { sim.CreateGroup(healer, hurt) } : new[] { sim.CreateGroup(healer), sim.CreateGroup(hurt) })
            {
                sim.SendGroup(group, Arena);
            }

            sim.Teleport(healer, Center);
            sim.Teleport(hurt, Center + new float2(0f, 1f));
            sim.SetKnownLevel(healer, Renewal, 1);
            Hold(sim, healer, RenewalContent.LightStaff);
            sim.EntityManager.SetHealth(hurt, Wounded);
            sim.Tick();
            return (healer, hurt);
        }

        private void LearnMending(SimTestWorld sim, Entity healer, bool isLearned)
        {
            if (isLearned)
            {
                sim.SetKnownLevel(healer, RenewalContent.Mending, 1);
                sim.Tick();
            }

            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(healer).Value.HealDealt, Is.EqualTo(isLearned ? 20 : 0), "precondition");
        }

        private void Hold(SimTestWorld sim, Entity character, string staff)
        {
            sim.Equip(character, staff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
        }

        /// <summary>A Renewal requested for the next tick, as a cast with these stats would.</summary>
        private void RequestRenewal(SimTestWorld sim, Entity target, Entity source, int magicAttack, int level = 1, int powerPercent = 100, int healDealt = 0)
        {
            sim.Queue(new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId(Effect), ChancePermille = 1000, Level = level, PowerPercent = powerPercent, MagicAttack = PointReads.Hundredths(magicAttack), HealDealt = healDealt });
        }

        /// <summary>The same, handled in the tick this runs.</summary>
        private void LandRenewal(SimTestWorld sim, Entity target, Entity source, int magicAttack, int level = 1, int powerPercent = 100)
        {
            RequestRenewal(sim, target, source, magicAttack, level, powerPercent);
            sim.Tick();
            Assert.That(EffectOn(sim, target, Effect).Source, Is.EqualTo(source), "precondition: it landed");
        }

        /// <summary>One cast, up to the tick it lands.</summary>
        private void CastRenewal(SimTestWorld sim, Entity healer, Entity target)
        {
            Use(sim, healer, Renewal, target);
            TickUntilRenewed(sim, healer, target);
        }

        private void TickUntilRenewed(SimTestWorld sim, Entity healer, Entity target)
        {
            for (int tick = 0; tick < 2 * RenewalContent.CastTicks && !IsRenewedBy(sim, target, healer); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsRenewedBy(sim, target, healer), Is.True, "precondition: it landed");
        }

        private bool IsRenewedBy(SimTestWorld sim, Entity target, Entity healer)
        {
            return EffectsOn(sim, target).Any(effect => effect.EffectId == new ContentId(Effect) && effect.Source == healer && effect.AppliedTick == sim.CurrentTick);
        }

        private void TickToTheTickBeforeAHit(SimTestWorld sim)
        {
            while (sim.CurrentTick % RenewalContent.HitTicks != RenewalContent.HitTicks - 1)
            {
                sim.Tick();
            }
        }

        /// <summary>Every heal of a Renewal in this many ticks.</summary>
        private List<(uint Tick, Entity Target, int Amount)> HealsOverTime(SimTestWorld sim, int ticks)
        {
            var heals = new List<(uint, Entity, int)>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                heals.AddRange(HealsOn(sim));
            }

            return heals;
        }

        /// <summary>The newest tick's.</summary>
        private IEnumerable<(uint Tick, Entity Target, int Amount)> HealsOn(SimTestWorld sim)
        {
            return Events<HealEvent>(sim).Where(heal => heal.EffectId == new ContentId(Effect)).Select(heal => (sim.CurrentTick, heal.Target, heal.Amount));
        }
    }
}
