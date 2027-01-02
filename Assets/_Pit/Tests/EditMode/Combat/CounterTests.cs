using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// After a parry the basic attack is ready again CounterDelayTicks later, and one that stands free then strikes the attacker.
    /// Every parry and every counter here is certain but where a test says so.
    /// </summary>
    public sealed class CounterTests : ParryFixture
    {
        private const int Delay = 4;
        private const int FirstBlow = 5;
        private const int SecondBlow = 8;
        private const int PairCooldown = 12;
        /// <summary>Ticks in which every counter that comes has landed.</summary>
        private const int LongEnough = Delay + SecondBlow + 2;
        private const string Crush = "crush";

        /// <summary>What becomes of the holder or of the attacker between the parry and the blow back.</summary>
        public enum Turn
        {
            AttackerDies,
            AttackerOutOfReach,
            AttackerLeft,
            HolderStunned,
            HolderPushed,
            HolderSwings,
            HolderUsesASkillNow,
        }

        [Test]
        public void CounterDelay_Passed_StrikesWithBothSwords()
        {
            var content = ParryContent(counter: Always);
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.BlockChance, rat.Stats.BlockDefense) = (1000, rat.Stats.Defense);
            using var sim = NewSim(content);
            var (hero, attacker) = Parried(sim);
            uint parried = sim.CurrentTick;

            sim.Tick(Delay - 1);
            Assert.That((IsWaiting(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((true, false)), "the parry is still seen");
            sim.Tick();

            Assert.That(IsWaiting(sim, hero), Is.False);
            var swing = sim.EntityManager.GetComponentData<Swing>(hero);
            Assert.That((IsSwinging(sim, hero), swing.SkillId, swing.Target, swing.StartTick, swing.IsDual), Is.EqualTo((true, new ContentId(Slash), attacker, parried + Delay, true)));
            Assert.That(ReadyTick(sim, hero), Is.EqualTo(parried + Delay + PairCooldown), "the cooldown starts anew");
            var blows = new List<(uint, Entity, bool)>();
            for (int i = 0; i < PairCooldown; i++)
            {
                sim.Tick();
                blows.AddRange(Hits(sim).Select(hit => (sim.CurrentTick, hit.Target, hit.IsBlocked)));
            }

            uint struck = parried + Delay;
            Assert.That(blows, Is.EqualTo(new[] { (struck + FirstBlow, attacker, true), (struck + SecondBlow, attacker, true) }), "blocked as any blow");
        }

        /// <summary>The basic attacks share one cooldown (bite is a rat's); a skill keeps its own.</summary>
        [Test]
        public void CoolingDown_EveryBasicAttackReady_SkillsNot()
        {
            using var sim = NewSim(ParryContent(counter: Always));
            var (hero, attacker) = Parried(sim);
            uint later = sim.CurrentTick + 100;
            foreach (string skill in new[] { Slash, Bite, Whirlwind })
            {
                SetReadyTick(sim, hero, skill, later);
            }

            sim.Teleport(attacker, At(0f, 3f));
            sim.Tick(Delay - 1);
            Assert.That(ReadyTick(sim, hero), Is.EqualTo(later), "not before the delay");
            sim.Tick();

            Assert.That(math.max(ReadyTick(sim, hero), ReadyTick(sim, hero, Bite)), Is.LessThanOrEqualTo(sim.CurrentTick));
            Assert.That(ReadyTick(sim, hero, Whirlwind), Is.EqualTo(later));
        }

        [Test]
        public void CounterChanceOfZero_NothingWaits_NothingDrawn()
        {
            using var sim = NewSim(ParryContent());
            var hero = Swordsman(sim);
            uint random = RandomOf(sim);

            Use(sim, Rats(sim, At(0f, 0.9f)).Single(), Bite, hero);

            Assert.That((Hits(sim).Single().IsParried, IsWaiting(sim, hero)), Is.EqualTo((true, false)));
            Assert.That(RandomOf(sim), Is.EqualTo(random));
        }

        [Test]
        public void CounterChance_ItsShareOfParries()
        {
            using var sim = NewSim(ParryContent(counter: Half));
            var hero = Swordsman(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            int counters = 0;
            for (int i = 0; i < 200; i++)
            {
                SetReadyTick(sim, rat, Bite, 0);
                sim.OrderSkill(rat, Bite, hero);
                sim.Tick();
                counters += IsWaiting(sim, hero) ? 1 : 0;
                sim.EntityManager.SetComponentEnabled<Counter>(hero, false);
            }

            Assert.That(counters, Is.InRange(75, 125));
        }

        /// <summary>The basic attack is ready whatever keeps the blow back; the blow doesn't come later either, and nothing else is cut off.</summary>
        [Test]
        public void NotFreeOrNobodyThere_NoBlow_AttackReady([Values] Turn turn)
        {
            using var sim = NewSim(CrushContent());
            var (hero, attacker) = Parried(sim);
            uint due = sim.CurrentTick + Delay;
            SetReadyTick(sim, hero, Slash, due + 100);
            bool usesSkill = Take(sim, turn, hero, attacker, due);
            while (sim.CurrentTick < due)
            {
                sim.Tick();
            }

            Assert.That(IsWaiting(sim, hero), Is.False);
            Assert.That(ReadyTick(sim, hero), Is.LessThanOrEqualTo(due), "ready all the same");
            // SkillExecutionSystem refuses a target out of reach or elsewhere too, so its last result tells whether a blow was asked for.
            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).SkillId, Is.Not.EqualTo(new ContentId(Slash)), "not even tried");
            var expected = usesSkill ? new[] { new ContentId(Crush) } : new ContentId[0];
            Assert.That(HitsOver(sim, 50).Where(hit => hit.Source == hero).Select(hit => hit.SkillId), Is.EqualTo(expected));
        }

        /// <summary>Returns whether the hero uses a skill of its own meanwhile.</summary>
        private bool Take(SimTestWorld sim, Turn turn, Entity hero, Entity attacker, uint due)
        {
            switch (turn)
            {
                case Turn.AttackerDies:
                    sim.RequestDamage(attacker, 1_000_000);
                    return false;
                case Turn.AttackerOutOfReach:
                    sim.Teleport(attacker, At(0f, 1.3f));
                    return false;
                case Turn.AttackerLeft:
                    // Its coordinates stay, so only the location sets it apart.
                    var elsewhere = sim.EntityManager.GetComponentData<Location>(sim.GetLocation("cellar"));
                    sim.EntityManager.SetSharedComponent(attacker, new LocationId { Index = elsewhere.Index });
                    return false;
                case Turn.HolderStunned:
                    sim.LandEffect(hero, StunContent.Stunned);
                    return false;
                case Turn.HolderPushed:
                    sim.Tick(Delay - 1);
                    sim.EntityManager.SetComponentData(hero, new Push { EndTick = due + 1 });
                    sim.EntityManager.SetComponentEnabled<Push>(hero, true);
                    return false;
                case Turn.HolderSwings:
                    sim.Tick();
                    sim.OrderSkill(hero, Crush, attacker);
                    return true;
                default:
                    sim.Tick(Delay - 1);
                    sim.OrderSkill(hero, Crush, attacker);
                    return true;
            }
        }

        /// <summary>
        /// A use by hand waits out a push that ends in the tick the counter is due: the hero is free by then and has no intent yet, but
        /// what the player asked for comes first.
        /// </summary>
        [Test]
        public void UseByHandWaitsOutAPush_NoBlow_UsedInTheNextTick()
        {
            const int slot = 1;
            using var sim = new SimTestWorld(CrushContent(), enemyDecisions: false);
            var (hero, attacker) = Parried(sim, isManual: true);
            uint due = sim.CurrentTick + Delay;
            SetReadyTick(sim, hero, Slash, due + 100);
            sim.SetKnownLevel(hero, Crush, 1);
            sim.PutOnBar(hero, slot, Crush);
            sim.EntityManager.SetComponentData(hero, new Push { EndTick = due });
            sim.EntityManager.SetComponentEnabled<Push>(hero, true);

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = slot, SkillId = new ContentId(Crush), Aim = new SkillAim { Kind = AimKind.Unit, Unit = attacker } });
            sim.Tick(Delay);

            Assert.That((sim.EntityManager.IsComponentEnabled<Push>(hero), sim.EntityManager.GetComponentData<ManualOrder>(hero).HasUse), Is.EqualTo((false, true)), "precondition: free, and the use waits");
            Assert.That((IsWaiting(sim, hero), IsSwinging(sim, hero)), Is.EqualTo((false, false)));
            Assert.That(ReadyTick(sim, hero), Is.LessThanOrEqualTo(due), "ready all the same");
            sim.Tick();
            Assert.That((IsSwinging(sim, hero), sim.EntityManager.GetComponentData<Swing>(hero).SkillId), Is.EqualTo((true, new ContentId(Crush))));
            Assert.That(HitsOver(sim, 50).Where(hit => hit.Source == hero).Select(hit => hit.SkillId), Is.EqualTo(new[] { new ContentId(Crush) }));
        }

        /// <summary>In the hub it is no unit: the wait ends, and nothing is given.</summary>
        [Test]
        public void RecalledToTheHub_Ends()
        {
            using var sim = NewSim(ParryContent(counter: Always));
            var (hero, _) = Parried(sim);
            uint later = sim.CurrentTick + 100;
            SetReadyTick(sim, hero, Slash, later);

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.Tick(Delay);

            Assert.That((IsWaiting(sim, hero), ReadyTick(sim, hero)), Is.EqualTo((false, later)));
        }

        /// <summary>Back at the attacker before the blow was due: it left its location, so it neither strikes nor has its attack ready.</summary>
        [Test]
        public void RecalledAndSentAgainInTheDelay_Ends()
        {
            using var sim = NewSim(ParryContent(counter: Always));
            var (hero, attacker) = Parried(sim);
            uint due = sim.CurrentTick + Delay;
            SetReadyTick(sim, hero, Slash, due + 100);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;

            sim.Recall(group);
            sim.SendGroup(group, Arena);
            sim.Teleport(hero, Center);
            Assert.That((sim.CurrentTick < due, math.distance(sim.LocalPosition(hero), sim.LocalPosition(attacker)) < 1f), Is.EqualTo((true, true)), "precondition: in time and in reach");

            Assert.That(IsWaiting(sim, hero), Is.False);
            Assert.That(HitsOver(sim, LongEnough).Where(hit => hit.Source == hero), Is.Empty);
            Assert.That(ReadyTick(sim, hero), Is.EqualTo(due + 100), "nothing is given");
        }

        /// <summary>Dead, or up again after a fall in the delay: what the parry gave was for the life before.</summary>
        [Test]
        public void HolderFell_Ends([Values] bool isRaised)
        {
            using var sim = NewSim(ParryContent(counter: Always));
            const int longDelay = 40;
            var rules = sim.GetSingleton<CombatRules>();
            rules.CounterDelayTicks = longDelay;
            sim.SetSingleton(rules);
            var (hero, attacker) = Parried(sim);
            uint due = sim.CurrentTick + longDelay;
            SetReadyTick(sim, hero, Slash, due + 100);
            sim.RequestDamage(hero, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
            if (isRaised)
            {
                sim.Queue(new ReviveRequest { Character = hero, Percent = 30 });
                sim.Tick(sim.GetSingleton<SimConfig>().RiseTicks + 1);
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False, "precondition: up again");
                Assert.That(math.distance(sim.LocalPosition(hero), sim.LocalPosition(attacker)), Is.LessThan(1f), "precondition: in reach");
            }

            Assert.That((sim.CurrentTick < due, IsWaiting(sim, hero)), Is.EqualTo((true, true)), "precondition");
            while (sim.CurrentTick < due)
            {
                sim.Tick();
            }

            Assert.That((IsWaiting(sim, hero), ReadyTick(sim, hero)), Is.EqualTo((false, due + 100)));
            Assert.That(HitsOver(sim, LongEnough), Is.Empty);
        }

        [Test]
        public void SwordTakenOff_Ends()
        {
            using var sim = NewSim(ParryContent(counter: Always));
            var (hero, _) = Parried(sim);
            uint later = sim.CurrentTick + 100;
            SetReadyTick(sim, hero, Slash, later);

            Hold(sim, hero, Sword, null);
            sim.Tick(Delay);

            Assert.That((IsWaiting(sim, hero), ReadyTick(sim, hero)), Is.EqualTo((false, later)));
            Assert.That(HitsOver(sim, LongEnough), Is.Empty);
        }

        [Test]
        public void WalkingOnAnOrder_NoBlow_WalksOn()
        {
            using var sim = NewManualSim();
            var (hero, _) = Parried(sim, isManual: true);
            sim.Tick(Delay - 1);

            sim.OrderManualMove(hero, At(180f, 3f));

            Assert.That(IsWaiting(sim, hero), Is.False, "precondition: due in the tick of the order");
            Assert.That((IsSwinging(sim, hero), sim.EntityManager.IsComponentEnabled<MoveIntent>(hero)), Is.EqualTo((false, true)));
            Assert.That(HitsOver(sim, 30), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), At(180f, 3f)), Is.LessThan(0.2f));
        }

        /// <summary>The other one stands in reach too, so nothing but the order keeps the blow from the attacker.</summary>
        [Test]
        public void OrderedToAttack_StrikesOnlyTheOrderedOne([Values] bool isAtTheAttacker)
        {
            using var sim = NewManualSim();
            var (hero, attacker) = Parried(sim, isManual: true);
            var other = Rats(sim, At(90f, 0.9f)).Single();
            SetReadyTick(sim, hero, Slash, sim.CurrentTick + 100);
            sim.Tick(Delay - 1);

            sim.OrderManualAttack(hero, isAtTheAttacker ? attacker : other);

            Assert.That(IsWaiting(sim, hero), Is.False, "precondition: due in the tick of the order");
            Assert.That(IsSwinging(sim, hero), Is.EqualTo(isAtTheAttacker));
            var hits = HitsOver(sim, LongEnough);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits.Select(hit => hit.Target), Is.All.EqualTo(isAtTheAttacker ? attacker : other));
        }

        /// <summary>By hand with the auto-attack off the counter is its only attack.</summary>
        [Test]
        public void UnderManualControl_AutoAttackOff_StrikesOnce()
        {
            using var sim = NewManualSim();
            var (hero, attacker) = Parried(sim, isManual: true);

            Assert.That(HitsOver(sim, 60).Where(hit => hit.Source == hero).Select(hit => hit.Target), Is.EqualTo(new[] { attacker, attacker }));
        }

        [Test]
        public void OnAutobattle_Strikes()
        {
            using var sim = new SimTestWorld(ParryContent(counter: Always), enemyDecisions: false);
            var hero = Swordsman(sim);
            var rat = Rats(sim, At(0f, 0.9f)).Single();
            sim.TickUntilSwung(hero, Slash, rat);
            for (int i = 0; i < 20 && IsSwinging(sim, hero); i++)
            {
                sim.Tick();
            }

            sim.OrderSkill(rat, Bite, hero);
            sim.Tick();
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition");
            SetReadyTick(sim, hero, Slash, sim.CurrentTick + 100);
            sim.Tick(Delay);

            Assert.That((IsSwinging(sim, hero), sim.EntityManager.GetComponentData<Swing>(hero).Target), Is.EqualTo((true, rat)));
        }

        [Test]
        public void TwoParriesInATick_OneCounter_AtTheLowerId()
        {
            using var sim = NewSim(ParryContent(counter: Always));
            var hero = Swordsman(sim);
            var rats = Rats(sim, At(0f, 0.9f), At(90f, 0.9f));
            Assert.That(sim.EntityManager.GetComponentData<PersistentId>(rats[0]).Value, Is.LessThan(sim.EntityManager.GetComponentData<PersistentId>(rats[1]).Value), "precondition");
            sim.Tick();
            sim.OrderSkill(rats[1], Bite, hero);
            sim.OrderSkill(rats[0], Bite, hero);
            sim.Tick();
            Assert.That(Hits(sim).Count(hit => hit.IsParried), Is.EqualTo(2), "precondition");

            var hits = HitsOver(sim, 30).Where(hit => hit.Source == hero);

            Assert.That(hits.Select(hit => hit.Target), Is.EqualTo(new[] { rats[0], rats[0] }));
        }

        [Test]
        public void AnotherParryWhileOneWaits_LeavesIt_NothingDrawn()
        {
            using var sim = NewSim(ParryContent(counter: Half));
            var hero = Swordsman(sim);
            var rats = Rats(sim, At(0f, 0.9f), At(90f, 0.9f));
            sim.Tick();
            var waiting = new Counter { Target = rats[0], StartTick = sim.CurrentTick };
            sim.EntityManager.SetComponentData(hero, waiting);
            sim.EntityManager.SetComponentEnabled<Counter>(hero, true);
            uint random = RandomOf(sim);

            sim.OrderSkill(rats[1], Bite, hero);
            sim.Tick();

            Assert.That((Hits(sim).Single().IsParried, IsWaiting(sim, hero)), Is.EqualTo((true, true)));
            Assert.That(sim.EntityManager.GetComponentData<Counter>(hero), Is.EqualTo(waiting));
            Assert.That(RandomOf(sim), Is.EqualTo(random));
        }

        [Test]
        public void SameSeed_SameFight()
        {
            var first = Fight(out int waitingTicks);
            var second = Fight(out _);

            Assert.That(waitingTicks, Is.GreaterThan(0), "precondition: a counter waited");
            Assert.That(second, Is.EqualTo(first));

            ulong[] Fight(out int waited)
            {
                using var sim = new SimTestWorld(ParryContent(Half, Half));
                var hero = Swordsman(sim);
                Rats(sim, At(0f, 1f), At(120f, 1f), At(240f, 1f));
                var hashes = new List<ulong>();
                waited = 0;
                for (int i = 0; i < 150; i++)
                {
                    sim.Tick();
                    hashes.Add(new SimStateHasher().Hash(sim));
                    waited += IsWaiting(sim, hero) ? 1 : 0;
                }

                return hashes.ToArray();
            }
        }

        /// <summary>Every parry is countered, and there is a slow skill beside the basic attack.</summary>
        private ContentDefinitions CrushContent()
        {
            var content = ParryContent(counter: Always);
            content.Skills.Add(new SkillDefinition { Key = Crush, Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 100, DamagePercent = 100, ImpactTicks = 6 });
            return content;
        }

        private SimTestWorld NewManualSim()
        {
            return new SimTestWorld(ParryContent(counter: Always), enemyDecisions: false);
        }

        /// <summary>A hero who has parried the rat's bite in this tick, so its counter waits.</summary>
        /// <param name="isManual">Under manual control with the auto-attack off.</param>
        private (Entity Hero, Entity Attacker) Parried(SimTestWorld sim, bool isManual = false)
        {
            var hero = Swordsman(sim);
            if (isManual)
            {
                sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
                sim.SetControlMode(hero, ControlMode.Manual);
                sim.SetAutoAttack(hero, false);
            }

            var rat = Rats(sim, At(0f, 0.9f)).Single();
            Use(sim, rat, Bite, hero);
            Assert.That(IsWaiting(sim, hero), Is.True, "precondition: parried");
            var counter = sim.EntityManager.GetComponentData<Counter>(hero);
            Assert.That((counter.Target, counter.StartTick), Is.EqualTo((rat, sim.CurrentTick)));
            return (hero, rat);
        }

        private bool IsWaiting(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.IsComponentEnabled<Counter>(hero);
        }

        private void SetReadyTick(SimTestWorld sim, Entity unit, string skill, uint tick)
        {
            new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(unit)).SetReadyTick(new ContentId(skill), tick);
        }
    }
}
