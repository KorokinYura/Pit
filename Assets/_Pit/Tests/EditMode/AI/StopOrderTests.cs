using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// The stop order. A warrior under manual control, its auto-attack off unless a test turns it on, stands at the arena entry
    /// (1.5, 1.5) in a watched group with an ally far off. The rats have 100 000 health and stand still. Several hits, a charge
    /// and a spell that are stopped: MultiHitTests, ChargeTests, MageTests.
    /// </summary>
    public sealed class StopOrderTests
    {
        private const string Arena = "arena";
        private const string Slash = "slash";
        private const string Bolt = "bolt";
        private const int Slot = 0;
        /// <summary>Longer than any walk here and a swing after it.</summary>
        private const int Ticks = 100;

        private readonly float2 _entry = new float2(1.5f, 1.5f);
        private readonly float2 _far = new float2(7.5f, 1.5f);
        /// <summary>Covered by slash from the entry.</summary>
        private readonly float2 _beside = new float2(1.5f, 2.4f);
        /// <summary>In the auto-attack radius from the entry, not covered.</summary>
        private readonly float2 _above = new float2(1.5f, 5f);

        [Test]
        public void CarryingOutAnOrder_StandsAndHolds([Values(ManualOrderKind.Move, ManualOrderKind.Attack, ManualOrderKind.Follow)] ManualOrderKind kind)
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim);
            switch (kind)
            {
                case ManualOrderKind.Move:
                    sim.OrderManualMove(hero, _far);
                    break;
                case ManualOrderKind.Attack:
                    sim.OrderManualAttack(hero, sim.SpawnEnemy("rat", Arena, _above));
                    break;
                case ManualOrderKind.Follow:
                    sim.OrderManualFollow(hero, ally);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }

            sim.Tick(3);
            Assert.That((OrderOf(sim, hero).Kind, IsWalking(sim, hero)), Is.EqualTo((kind, true)), "precondition");

            sim.OrderManualStop(hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHolds(sim, hero);
            AssertStands(sim, hero);
        }

        /// <summary>A basic attack's swing and a skill's alike; the cooldown stays spent.</summary>
        [Test]
        public void Swinging_BrokenOff([Values(Slash, Bolt)] string skill)
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _beside);
            sim.PutOnBar(hero, Slot, Bolt);
            if (skill == Bolt)
            {
                Use(sim, hero, Bolt, rat);
            }
            else
            {
                sim.OrderManualAttack(hero, rat);
            }

            Assert.That((IsSwinging(sim, hero), sim.EntityManager.GetComponentData<Swing>(hero).SkillId), Is.EqualTo((true, Id(skill))), "precondition");
            uint ready = ReadyTick(sim, hero, skill);
            Assert.That(ready, Is.GreaterThan(sim.CurrentTick), "precondition");

            sim.OrderManualStop(hero);

            Assert.That(IsSwinging(sim, hero), Is.False);
            AssertHolds(sim, hero);
            int health = HealthOf(sim, rat);
            AssertStands(sim, hero);
            Assert.That((HealthOf(sim, rat), ReadyTick(sim, hero, skill)), Is.EqualTo((health, ready)));
        }

        [Test]
        public void WaitingUse_Dropped()
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _beside);
            sim.PutOnBar(hero, Slot, Bolt);
            sim.OrderManualAttack(hero, rat);
            Use(sim, hero, Bolt, rat);
            Assert.That((IsSwinging(sim, hero), OrderOf(sim, hero).HasUse), Is.EqualTo((true, true)), "precondition: it waits for the swing");

            sim.OrderManualStop(hero);

            AssertHolds(sim, hero);
            AssertStands(sim, hero);
        }

        [Test]
        public void UseWalkedFor_Dropped()
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _above);
            sim.PutOnBar(hero, Slot, Bolt);
            Use(sim, hero, Bolt, rat);
            sim.Tick(3);
            Assert.That((OrderOf(sim, hero).IsWalkingToUse, IsWalking(sim, hero)), Is.EqualTo((true, true)), "precondition");

            sim.OrderManualStop(hero);

            AssertHolds(sim, hero);
            AssertStands(sim, hero);
        }

        /// <summary>From its place it attacks whom it covers, and walks to nobody.</summary>
        [Test]
        public void AutoAttackOn_AttacksOnlyFromItsPlace([Values] bool isCovered)
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            sim.OrderManualMove(hero, _far);
            sim.Tick(3);
            sim.OrderManualStop(hero);
            var place = sim.LocalPosition(hero);
            sim.SpawnEnemy("rat", Arena, place + (isCovered ? _beside : _above) - _entry);
            sim.SetAutoAttack(hero, true);

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, isCovered ? Is.Not.Empty.And.All.EqualTo(Id(Slash)) : Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f));
        }

        [Test]
        public void Pushed_FliesOn()
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            sim.Queue(new PushRequest { Target = hero, Direction = new float2(1f, 0f), Distance = 2f });
            sim.Tick();

            sim.OrderManualStop(hero);
            sim.Tick(Ticks);

            Assert.That(math.distance(sim.LocalPosition(hero), _entry + new float2(2f, 0f)), Is.LessThan(0.1f));
        }

        /// <summary>Stunned on its way, with nothing to break off: once free it doesn't walk on.</summary>
        [Test]
        public void Stunned_OrderDropped()
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            sim.OrderManualMove(hero, _far);
            sim.Tick(3);
            sim.LandEffect(hero, StunContent.Stunned);

            sim.OrderManualStop(hero);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHolds(sim, hero);
            AssertStands(sim, hero);
        }

        /// <summary>Another order of the same tick stays, whichever was sent first: the stop only ends what was before.</summary>
        [Test]
        public void WithAnotherOrderInItsTick_TheOtherStays([Values] bool isUse, [Values] bool isStopLast)
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _beside);
            sim.PutOnBar(hero, Slot, Bolt);
            sim.OrderManualAttack(hero, rat);
            Assert.That(IsSwinging(sim, hero), Is.True, "precondition");
            var requests = new List<Action>
            {
                () => sim.Queue(new ManualStopRequest { Character = hero }),
                () =>
                {
                    if (isUse)
                    {
                        QueueUse(sim, hero, Bolt, rat);
                    }
                    else
                    {
                        sim.Queue(new ManualMoveRequest { Character = hero, Position = sim.ToWorld(Arena, _far) });
                    }
                },
            };
            if (isStopLast)
            {
                requests.Reverse();
            }

            requests.ForEach(request => request());
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.Empty);
            if (isUse)
            {
                Assert.That((OrderOf(sim, hero).Kind, sim.EntityManager.GetComponentData<Swing>(hero).SkillId), Is.EqualTo((ManualOrderKind.None, Id(Bolt))), "the swing broken, the skill at once");
            }
            else
            {
                Assert.That((OrderOf(sim, hero).Kind, IsSwinging(sim, hero), IsWalking(sim, hero)), Is.EqualTo((ManualOrderKind.Move, false, true)));
            }
        }

        [Test]
        public void OnAutobattle_Refused()
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            sim.SetControlMode(hero, ControlMode.Auto);

            AssertRefused(sim, hero, "Character is not under manual control.");
        }

        [Test]
        public void Unwatched_Refused_TheOrderGoesOn()
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            sim.OrderManualMove(hero, _far);
            sim.Observe(Entity.Null);

            AssertRefused(sim, hero, "Character's group is not observed.");
            Assert.That((OrderOf(sim, hero).Kind, IsWalking(sim, hero)), Is.EqualTo((ManualOrderKind.Move, true)));
        }

        [Test]
        public void Fallen_Refused()
        {
            using var sim = NewSim();
            var (hero, _) = Pair(sim);
            sim.RequestDamage(hero, 1_000_000);
            sim.Tick();

            AssertRefused(sim, hero, "Character is not in a location.");
        }

        private SimTestWorld NewSim()
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            content.Skills.Find(skill => skill.Key == Slash).ImpactTicks = 6;
            content.Skills.Add(new SkillDefinition { Key = Bolt, Target = SkillTarget.Enemy, Range = 1f, CooldownTicks = 60, ImpactTicks = 6, DamagePercent = 100 });
            content.Classes.Find(definition => definition.Key == "warrior").Skills.Add(Bolt);
            return new SimTestWorld(new StunContent().Add(content), enemyDecisions: false);
        }

        private (Entity Hero, Entity Ally) Pair(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            var ally = sim.Hire("ally", "warrior");
            var group = sim.CreateGroup(hero, ally);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            foreach (var character in new[] { hero, ally })
            {
                sim.SetAutoAttack(character, false);
                sim.SetControlMode(character, ControlMode.Manual);
            }

            sim.Teleport(hero, _entry);
            sim.Teleport(ally, new float2(8.5f, 8.5f));
            return (hero, ally);
        }

        private void Use(SimTestWorld sim, Entity hero, string skill, Entity target)
        {
            QueueUse(sim, hero, skill, target);
            sim.Tick();
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition");
        }

        private void QueueUse(SimTestWorld sim, Entity hero, string skill, Entity target)
        {
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = Slot, SkillId = Id(skill), Aim = new SkillAim { Kind = AimKind.Unit, Unit = target } });
        }

        private void AssertRefused(SimTestWorld sim, Entity hero, string reason)
        {
            sim.OrderManualStop(hero);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
        }

        /// <summary>No order and no use is left, and it holds its place.</summary>
        private void AssertHolds(SimTestWorld sim, Entity hero)
        {
            var order = OrderOf(sim, hero);
            Assert.That((order.Kind, order.HasUse, order.IsHoldingPlace), Is.EqualTo((ManualOrderKind.None, false, true)));
        }

        private void AssertStands(SimTestWorld sim, Entity hero)
        {
            var place = sim.LocalPosition(hero);
            Assert.That(sim.SkillsSwung(hero, Ticks), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f));
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(character);
        }

        private bool IsSwinging(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit);
        }

        private bool IsWalking(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
        }

        private uint ReadyTick(SimTestWorld sim, Entity unit, string skill)
        {
            return new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(unit)).GetReadyTick(Id(skill));
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthInHundredths(unit);
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
