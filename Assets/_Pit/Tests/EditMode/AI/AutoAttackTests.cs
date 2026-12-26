using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// What a character under manual control does without an order (AutoAttack). A warrior stands at the arena entry (1.5, 1.5),
    /// its basic attack is slash (range 0.5); bodies are 0.3 in radius, the auto-attack radius is 5; the rats have 100 000 health
    /// and stand still.
    /// </summary>
    public sealed class AutoAttackTests
    {
        private const string Arena = "arena";
        private const string Slash = "slash";
        private const string Whirlwind = "whirlwind";
        private const string Bolt = "bolt";
        private const float SlashRange = 0.5f;
        /// <summary>Longer than any walk here and a swing after it.</summary>
        private const int Ticks = 100;

        /// <summary>0.2 from the hero's edge.</summary>
        private readonly float2 _beside = new float2(2.3f, 1.5f);
        /// <summary>3.4 from the hero's edge.</summary>
        private readonly float2 _near = new float2(5.5f, 1.5f);
        /// <summary>4.4 from the hero's edge, another way than <see cref="_near"/>.</summary>
        private readonly float2 _above = new float2(1.5f, 6.5f);
        /// <summary>
        /// One step from the entry; <see cref="_near"/> and <see cref="_above"/> are in the auto-attack radius from here too.
        /// </summary>
        private readonly float2 _aside = new float2(2.5f, 1.5f);
        /// <summary>The middle of the pen (WithPen).</summary>
        private readonly float2 _penned = new float2(5.5f, 4.5f);

        [Test]
        public void EnemyInRadius_WalksUpAndAttacks()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _near);

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, Is.Not.Empty.And.All.EqualTo(Id(Slash)));
            Assert.That(EdgeDistance(sim, hero, rat), Is.LessThanOrEqualTo(SlashRange));
        }

        /// <summary>The radius is the config's, not the character's autobattle search distance.</summary>
        [TestCase(4.9f, 3f, true)]
        [TestCase(5.1f, 12f, false)]
        public void Radius_IsTheConfigs(float distance, float searchRadius, bool isWalking)
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.SetSearchRadius(hero, searchRadius);
            sim.SpawnEnemy("rat", Arena, new float2(1.5f + 0.6f + distance, 1.5f));

            sim.Tick();

            Assert.That(IsWalking(sim, hero), Is.EqualTo(isWalking));
        }

        [Test]
        public void Bow_BeyondRadius_ShootsFromHere()
        {
            using var sim = NewSim(new BowContent().Add(Content()));
            var hero = Solo(sim);
            sim.Equip(hero, BowContent.ShortBow, 0);
            var start = sim.LocalPosition(hero);
            // 5.5 from the hero's edge; the bow reaches 6.
            sim.SpawnEnemy("rat", Arena, new float2(7.6f, 1.5f));

            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung, Does.Contain(Id(BowContent.Shot)));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        [Test]
        public void Off_Attacked_StandsAndHitsNobody()
        {
            using var sim = NewSim();
            var hero = Solo(sim, isOn: false);
            var start = sim.LocalPosition(hero);
            var rat = sim.SpawnEnemy("rat", Arena, _beside);
            sim.SpawnEnemy("rat", Arena, _near);
            sim.RequestDamage(hero, 1, source: rat);

            Assert.That(sim.SkillsSwung(hero, Ticks), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        [Test]
        public void SwitchedOnTheWay_StopsAndGoesOn()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick(3);
            Assert.That(IsWalking(sim, hero), Is.True, "precondition");

            sim.SetAutoAttack(hero, false);
            Assert.That(IsWalking(sim, hero), Is.False);

            sim.SetAutoAttack(hero, true);
            Assert.That(IsWalking(sim, hero), Is.True);
        }

        /// <summary>Its target stays while a nearer enemy comes; that one is next.</summary>
        [Test]
        public void TargetDies_TakesTheNext_ThenStandsThere()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var first = sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick();
            var second = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 3.5f));

            sim.Tick(Ticks);
            Assert.That(EdgeDistance(sim, hero, first), Is.LessThanOrEqualTo(SlashRange), "the first, though the second was nearer");

            Kill(sim, first);
            sim.Tick(Ticks);
            Assert.That(EdgeDistance(sim, hero, second), Is.LessThanOrEqualTo(SlashRange));

            Kill(sim, second);
            var stand = sim.LocalPosition(hero);
            sim.Tick(Ticks);
            Assert.That(math.distance(sim.LocalPosition(hero), stand), Is.LessThan(0.05f), "it doesn't walk back");
        }

        /// <summary>Whoever got in its way and is in reach becomes its target instead, the nearest first.</summary>
        [Test]
        public void TargetNotCovered_StrikesTheNearestCovered()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var target = sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick(3);
            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(target), "precondition");

            var place = sim.LocalPosition(hero);
            sim.SpawnEnemy("rat", Arena, place + new float2(0f, 1.05f));
            var nearest = sim.SpawnEnemy("rat", Arena, place + new float2(0f, -0.9f));
            sim.Tick();
            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(nearest));

            sim.Tick(2);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Target, Is.EqualTo(nearest));
        }

        [Test]
        public void TargetAndANearerOneCovered_KeepsTheTarget()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var target = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.Tick();
            sim.SpawnEnemy("rat", Arena, new float2(1.5f, 2.3f));

            sim.Tick(Ticks);

            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(target));
        }

        /// <summary>The use ends without taking the target away, though another rat is nearer by then.</summary>
        [Test]
        public void HandUse_KeepsTheTarget()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, "drink_rage");
            var target = sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick(2);
            var nearer = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 4f));
            Assert.That(EdgeDistance(sim, hero, nearer), Is.LessThan(EdgeDistance(sim, hero, target)), "precondition");

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id("drink_rage") });
            var swung = sim.SkillsSwung(hero, 3);
            sim.Tick(Ticks);

            Assert.That(swung, Does.Contain(Id("drink_rage")), "precondition");
            Assert.That(EdgeDistance(sim, hero, target), Is.LessThanOrEqualTo(SlashRange));
        }

        /// <summary>The order ends the old target: of two it covers where it arrives the nearest is taken.</summary>
        [Test]
        public void MoveOrder_TakesTheNearestAnew()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var first = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.Tick(2);
            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(first), "precondition");
            var other = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 2.3f));

            MoveTo(sim, hero, sim.LocalPosition(hero));
            Assert.That(EdgeDistance(sim, hero, other), Is.LessThan(EdgeDistance(sim, hero, first)), "precondition");
            Assert.That(EdgeDistance(sim, hero, first), Is.LessThan(SlashRange), "precondition: covered too");
            sim.Tick(2);

            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(other));
        }

        /// <summary>Also while a hand use is walked for or waits for a swing: the target doesn't come back with the box.</summary>
        [Test]
        public void SwitchedOffDuringAHandUse_TargetForgotten([Values] bool isWalked)
        {
            using var sim = NewSim(WithBolt());
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, Bolt);
            var target = sim.SpawnEnemy("rat", Arena, _near);
            var far = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 8.5f));
            sim.Tick(2);
            if (!isWalked)
            {
                sim.EntityManager.SetComponentData(hero, new Swing { SkillId = Id("battle_cry"), StartTick = sim.CurrentTick, ImpactTick = sim.CurrentTick + 50 });
                sim.EntityManager.SetComponentEnabled<Swing>(hero, true);
            }

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id(Bolt), Aim = new SkillAim { Kind = AimKind.Unit, Unit = far } });
            sim.Tick(2);
            var order = sim.EntityManager.GetComponentData<ManualOrder>(hero);
            Assert.That((order.HasUse, order.IsWalkingToUse, order.AutoTarget), Is.EqualTo((true, isWalked, target)), "precondition");

            sim.SetAutoAttack(hero, false);
            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(Entity.Null));

            sim.SetAutoAttack(hero, true);
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).HasUse, Is.True, "precondition");
            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(Entity.Null));
        }

        /// <summary>On wins, so nothing was switched off and the target stays.</summary>
        [Test]
        public void SwitchedOffAndOnInOneTick_KeepsTheTarget()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var target = sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick();
            var nearer = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 4f));
            Assert.That(EdgeDistance(sim, hero, nearer), Is.LessThan(EdgeDistance(sim, hero, target)), "precondition");

            sim.Queue(new SetAutoAttackRequest { Character = hero, IsOn = false });
            sim.Queue(new SetAutoAttackRequest { Character = hero, IsOn = true });
            sim.Tick();

            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(target));
        }

        [Test]
        public void TargetLeavesRadius_LeftAlone()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick(3);
            Assert.That(IsWalking(sim, hero), Is.True, "precondition");

            sim.Teleport(rat, new float2(8.5f, 8.5f));
            sim.Tick(2);

            Assert.That(IsWalking(sim, hero), Is.False);
        }

        [Test]
        public void WalledIn_NotATarget()
        {
            using var sim = NewSim(WithPen());
            var hero = Solo(sim);
            sim.SpawnEnemy("rat", Arena, _penned);
            sim.Tick();
            Assert.That(IsWalking(sim, hero), Is.False);

            var reachable = sim.SpawnEnemy("rat", Arena, _above);
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, reachable), Is.LessThanOrEqualTo(SlashRange));
        }

        /// <summary>
        /// The search for a way fails (a budget of one cell): the target is dropped for a while and the next one taken.
        /// </summary>
        [Test]
        public void NoWayFound_DroppedForAWhile()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _near);
            var farther = sim.SpawnEnemy("rat", Arena, _above);
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition");
            sim.SetSearchBudget(budget);

            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, farther), Is.LessThanOrEqualTo(SlashRange));
            Assert.That(EdgeDistance(sim, hero, rat), Is.GreaterThan(SlashRange));
        }

        [Test]
        public void UnwatchedGroup_AttacksToo()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.Observe(sim.CreateGroup(sim.Hire("other", "warrior")));
            sim.SpawnEnemy("rat", Arena, _near);

            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Slash)));
        }

        /// <summary>The retreat: no hits on the way, and where it arrives it stays, though the rat is within the radius.</summary>
        [Test]
        public void MoveOrder_NoHitsOnTheWay_HoldsThePlaceAfterIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 2.3f));
            sim.Tick(3);
            var goal = new float2(7.5f, 1.5f);

            sim.OrderManualMove(hero, goal);
            for (int tick = 0; tick < Ticks && sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind == ManualOrderKind.Move; tick++)
            {
                Assert.That(sim.SkillsSwung(hero, 1), Is.Empty);
            }

            Assert.That(math.distance(sim.LocalPosition(hero), goal), Is.LessThan(0.3f), "precondition: it arrived");
            Assert.That(EdgeDistance(sim, hero, rat), Is.LessThan(5f), "precondition: in the radius");
            AssertHolds(sim, hero);
        }

        /// <summary>With the one it reaches dead it walks to no other, and pushed away it doesn't walk back.</summary>
        [Test]
        public void HeldPlace_HitsOnlyWhomItReaches()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            MoveTo(sim, hero, _aside);
            var start = sim.LocalPosition(hero);
            sim.SpawnEnemy("rat", Arena, _near);
            var beside = sim.SpawnEnemy("rat", Arena, start + new float2(0f, 0.9f));

            Assert.That(sim.SkillsSwung(hero, Ticks), Is.Not.Empty.And.All.EqualTo(Id(Slash)));
            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(beside));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));

            Kill(sim, beside);
            sim.Tick(20);
            AssertHolds(sim, hero);

            sim.Queue(new PushRequest { Target = hero, Direction = new float2(0f, 1f), Distance = 1f });
            sim.Tick(20);
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.GreaterThan(0.5f), "precondition: pushed");
            AssertHolds(sim, hero);
        }

        /// <summary>It shoots one beyond the radius from the spot, and walks round no wall for a nearer one.</summary>
        [Test]
        public void HeldPlace_Bow_ShootsFromTheSpot()
        {
            var content = new BowContent().Add(Content());
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(new[] { new int2(1, 3), new int2(2, 3) });
            using var sim = NewSim(content);
            var hero = Solo(sim);
            sim.Equip(hero, BowContent.ShortBow, 0);
            MoveTo(sim, hero, _aside);
            var start = sim.LocalPosition(hero);
            sim.SpawnEnemy("rat", Arena, start + new float2(0f, 3.5f));
            AssertHolds(sim, hero);

            // 5.5 from the hero's edge; the bow reaches 6.
            var open = sim.SpawnEnemy("rat", Arena, start + new float2(6.1f, 0f));
            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(BowContent.Shot)));
            Assert.That(AutoTargetOf(sim, hero), Is.EqualTo(open));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        /// <summary>The order ends at once, with no way to its place: the character holds where it is.</summary>
        [Test]
        public void MoveOrder_NoWay_HoldsThePlace()
        {
            using var sim = NewSim(WithPen());
            var hero = Solo(sim);
            MoveTo(sim, hero, _penned);
            sim.SpawnEnemy("rat", Arena, _above);

            AssertHolds(sim, hero);
        }

        [Test]
        public void HeldPlace_AttackOrder_EndsIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            MoveTo(sim, hero, _aside);
            var ordered = sim.SpawnEnemy("rat", Arena, _near);
            var next = sim.SpawnEnemy("rat", Arena, _above);

            sim.OrderManualAttack(hero, ordered);
            Kill(sim, ordered);
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, next), Is.LessThanOrEqualTo(SlashRange));
        }

        [Test]
        public void HeldPlace_SkillByHand_EndsIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, "drink_rage");
            MoveTo(sim, hero, _aside);
            var rat = sim.SpawnEnemy("rat", Arena, _near);
            AssertHolds(sim, hero);

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id("drink_rage") });
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, rat), Is.LessThanOrEqualTo(SlashRange));
        }

        /// <summary>The hold counts from where the move order ends: a heal on a retreat doesn't send the character back.</summary>
        [Test]
        public void MoveOrder_SkillByHandOnTheWay_HoldsThePlaceAfterIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, "drink_rage");
            sim.SpawnEnemy("rat", Arena, _above);
            sim.OrderManualMove(hero, new float2(4.5f, 3.5f));

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id("drink_rage") });
            Assert.That(sim.SkillsSwung(hero, 1), Is.EqualTo(new[] { Id("drink_rage") }), "precondition: used on the way");
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.Move), "precondition: the order goes on");
            sim.Tick(Ticks);

            AssertHolds(sim, hero);
        }

        [Test]
        public void HeldPlace_Consumable_KeepsIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, itemKey: "rage_potion");
            sim.Give(hero, "rage_potion", 1);
            MoveTo(sim, hero, _aside);
            sim.SpawnEnemy("rat", Arena, _near);

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, ItemId = Id("rage_potion") });
            sim.Tick(10);

            Assert.That(sim.CountOf(hero, "rage_potion"), Is.Zero, "precondition: drunk");
            AssertHolds(sim, hero);
        }

        /// <summary>Refused at the click (nobody named) or when it is to be used (no way to the one named).</summary>
        [Test]
        public void HeldPlace_RefusedUse_KeepsIt([Values] bool isAtTheClick)
        {
            using var sim = NewSim(WithBolt(WithPen()));
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, Bolt);
            MoveTo(sim, hero, _aside);
            var penned = sim.SpawnEnemy("rat", Arena, _penned);
            sim.SpawnEnemy("rat", Arena, _above);

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id(Bolt), Aim = isAtTheClick ? default : new SkillAim { Kind = AimKind.Unit, Unit = penned } });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Has.Length.EqualTo(1), "precondition");
            AssertHolds(sim, hero);
        }

        /// <summary>The walk alone doesn't end it: when its target dies on the way the character holds where it got to.</summary>
        [Test]
        public void HeldPlace_WalkForAHandUse_EndsWhenItGoesOff([Values] bool isUsed)
        {
            using var sim = NewSim(WithBolt());
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, Bolt);
            MoveTo(sim, hero, _aside);
            var named = sim.SpawnEnemy("rat", Arena, _near);
            var next = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 5.5f));

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id(Bolt), Aim = new SkillAim { Kind = AimKind.Unit, Unit = named } });
            sim.Tick(5);
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).IsWalkingToUse, Is.True, "precondition");
            if (isUsed)
            {
                Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Bolt)), "precondition");
            }

            Kill(sim, named);
            if (isUsed)
            {
                sim.Tick(Ticks);
                Assert.That(EdgeDistance(sim, hero, next), Is.LessThanOrEqualTo(SlashRange));
            }
            else
            {
                sim.Tick(5);
                AssertHolds(sim, hero);
            }
        }

        /// <summary>Off it hits nobody, and switched on again it still holds.</summary>
        [Test]
        public void HeldPlace_SwitchedOff_HitsNobody()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            MoveTo(sim, hero, _aside);
            var beside = sim.SpawnEnemy("rat", Arena, sim.LocalPosition(hero) + new float2(0f, 0.9f));
            sim.SpawnEnemy("rat", Arena, _near);

            sim.SetAutoAttack(hero, false);
            AssertHolds(sim, hero);

            sim.SetAutoAttack(hero, true);
            Assert.That(sim.SkillsSwung(hero, 20), Does.Contain(Id(Slash)));
            Kill(sim, beside);
            sim.Tick(20);
            AssertHolds(sim, hero);
        }

        [Test]
        public void HeldPlace_UnwatchedGroup_Holds()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            MoveTo(sim, hero, _aside);
            sim.Observe(sim.CreateGroup(sim.Hire("other", "warrior")));
            sim.SpawnEnemy("rat", Arena, _near);

            AssertHolds(sim, hero);
        }

        [Test]
        public void HeldPlace_ControlModeSwitched_EndsIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            MoveTo(sim, hero, _aside);

            sim.SetControlMode(hero, ControlMode.Auto);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick();

            Assert.That(IsWalking(sim, hero), Is.True);
        }

        [Test]
        public void HeldPlace_SentAgainOrRejoined_EndsIt([Values] bool isRejoining)
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            MoveTo(sim, hero, _aside);
            if (isRejoining)
            {
                sim.RequestDamage(hero, 1_000_000);
                sim.Tick(2);
                sim.Rejoin(group);
            }
            else
            {
                sim.Recall(group);
                sim.SendGroup(group, Arena);
            }

            sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick(2);

            Assert.That(IsWalking(sim, hero), Is.True);
        }

        /// <summary>The member has a rat of its own beside it, yet goes for the one the leader hits from its place.</summary>
        [Test]
        public void HeldPlace_LeaderTargetIsTheGroupsFocus()
        {
            using var sim = NewSim();
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            sim.SetGroupTargetMode(group, GroupTargetMode.Focus);
            sim.SetControlMode(leader, ControlMode.Manual);
            MoveTo(sim, leader, _aside);
            sim.Teleport(member, new float2(6.5f, 1.5f));
            var target = sim.SpawnEnemy("rat", Arena, sim.LocalPosition(leader) + new float2(0f, 0.9f));
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, member, target), Is.LessThanOrEqualTo(SlashRange));
        }

        /// <summary>The ordered one, not the one beside it; when it dies the auto-attack takes the nearest.</summary>
        [Test]
        public void AttackOrder_First_GoesOnAfterIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var beside = sim.SpawnEnemy("rat", Arena, _beside);
            var ordered = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 4.5f));
            sim.Tick(3);

            sim.OrderManualAttack(hero, ordered);
            sim.Tick(Ticks);
            Assert.That(EdgeDistance(sim, hero, ordered), Is.LessThanOrEqualTo(SlashRange));

            Kill(sim, ordered);
            sim.Tick(Ticks);
            Assert.That(EdgeDistance(sim, hero, beside), Is.LessThanOrEqualTo(SlashRange));
        }

        [Test]
        public void HandUse_GoesOnAfterIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, "drink_rage");
            sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick(3);

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id("drink_rage") });
            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(swung.First(), Is.EqualTo(Id("drink_rage")));
            Assert.That(swung, Does.Contain(Id(Slash)));
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>
        /// Holding back the basic attack is autobattle's: here it is all the character does by itself, looped skills or not.
        /// </summary>
        [Test]
        public void BasicAttackHeldBack_UsesOnlyIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.PutOnBar(hero, 1, Whirlwind, isLooped: true);
            sim.SetBasicAttackUse(hero, true);
            sim.SpawnEnemy("rat", Arena, _near);

            Assert.That(sim.SkillsSwung(hero, Ticks), Is.Not.Empty.And.All.EqualTo(Id(Slash)));
        }

        [Test]
        public void Autobattle_IgnoresIt()
        {
            using var sim = NewSim();
            var hero = Solo(sim, isOn: false);
            sim.SetControlMode(hero, ControlMode.Auto);
            sim.SpawnEnemy("rat", Arena, _near);

            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Slash)));
        }

        /// <summary>The member has a rat of its own beside it, yet goes for the one the manual leader attacks by itself.</summary>
        [Test]
        public void Leader_TargetIsTheGroupsFocus()
        {
            using var sim = NewSim();
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, Arena);
            sim.SetGroupTargetMode(group, GroupTargetMode.Focus);
            sim.SetControlMode(leader, ControlMode.Manual);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(6.5f, 1.5f));
            var target = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));

            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, leader, target), Is.LessThanOrEqualTo(SlashRange));
            Assert.That(EdgeDistance(sim, member, target), Is.LessThanOrEqualTo(SlashRange));
        }

        /// <summary>
        /// The leader goes to use a skill on another rat; what it attacks by itself stays the group's focus on that way.
        /// </summary>
        [Test]
        public void Leader_WalksForAHandUse_FocusStays()
        {
            using var sim = NewSim(WithBolt());
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            sim.SetGroupTargetMode(group, GroupTargetMode.Focus);
            sim.SetControlMode(leader, ControlMode.Manual);
            sim.PutOnBar(leader, 1, Bolt);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(6.5f, 1.5f));
            var target = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 5.5f));
            var far = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 8.5f));
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));
            sim.Tick();
            Assert.That(AutoTargetOf(sim, leader), Is.EqualTo(target), "precondition");

            sim.Queue(new UseSkillBarSlotRequest { Character = leader, Slot = 1, SkillId = Id(Bolt), Aim = new SkillAim { Kind = AimKind.Unit, Unit = far } });
            sim.Tick(2);

            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(leader).IsWalkingToUse, Is.True, "precondition");
            Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(member).TargetPosition, Is.EqualTo(sim.ToWorld(Arena, sim.LocalPosition(target))));
        }

        [Test]
        public void Request_Sets()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");

            sim.SetAutoAttack(hero, false);
            Assert.That((IsOn(sim, hero), IsOn(sim, other)), Is.EqualTo((false, true)));
            Assert.That(sim.CountEntitiesWith<SetAutoAttackRequest>(), Is.Zero);

            sim.SetAutoAttack(hero, true);
            Assert.That(IsOn(sim, hero), Is.True);
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        [Test]
        public void Request_NotACharacter_Refused()
        {
            using var sim = new SimTestWorld();
            sim.Hire("hero", "warrior");

            sim.SetAutoAttack(sim.Stash, true);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Only a character has an auto-attack setting." }));
            Assert.That(sim.CountEntitiesWith<SetAutoAttackRequest>(), Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Request_TwoInOneTick_OnWins(bool first)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            sim.SetAutoAttack(hero, false);

            sim.Queue(new SetAutoAttackRequest { Character = hero, IsOn = first });
            sim.Queue(new SetAutoAttackRequest { Character = hero, IsOn = !first });
            sim.Tick();

            Assert.That(IsOn(sim, hero), Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NewCharacter_TakesItsClassValue(bool isOn)
        {
            var content = Content();
            content.Classes.Find(definition => definition.Key == "warrior").AutoAttacks = isOn;
            using var sim = NewSim(content);

            Assert.That(IsOn(sim, sim.Hire("hero", "warrior")), Is.EqualTo(isOn));
        }

        private ContentDefinitions Content()
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            return content;
        }

        /// <summary>With a melee blow by hand at one named enemy.</summary>
        private ContentDefinitions WithBolt(ContentDefinitions? content = null)
        {
            content ??= Content();
            content.Skills.Add(new SkillDefinition { Key = Bolt, Target = SkillTarget.Enemy, Range = 1f, CooldownTicks = 10, DamagePercent = 100 });
            content.Classes.Find(definition => definition.Key == "warrior").Skills.Add(Bolt);
            return content;
        }

        /// <summary>With one free cell of the arena walled in.</summary>
        private ContentDefinitions WithPen()
        {
            var content = Content();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(
                Enumerable.Range(0, 9).Where(i => i != 4).Select(i => new int2(4 + (i % 3), 3 + (i / 3))));
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? Content(), enemyDecisions: false);
        }

        /// <summary>A warrior alone in the arena, under manual control, its group watched.</summary>
        private Entity Solo(SimTestWorld sim, bool isOn = true)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetAutoAttack(hero, isOn);
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            sim.SetControlMode(hero, ControlMode.Manual);
            return hero;
        }

        /// <summary>Orders the move and waits until the order is over.</summary>
        private void MoveTo(SimTestWorld sim, Entity hero, float2 place)
        {
            sim.OrderManualMove(hero, place);
            for (int tick = 0; tick < Ticks && sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind != ManualOrderKind.None; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None), "precondition: the order is over");
        }

        /// <summary>For a while it hits nobody and stays where it is.</summary>
        private void AssertHolds(SimTestWorld sim, Entity hero)
        {
            var place = sim.LocalPosition(hero);
            Assert.That(sim.SkillsSwung(hero, 30), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f));
        }

        private Entity AutoTargetOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(character).AutoTarget;
        }

        private void Kill(SimTestWorld sim, Entity rat)
        {
            sim.RequestDamage(rat, 1_000_000);
            sim.Tick();
        }

        private bool IsWalking(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
        }

        private bool IsOn(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<AutoAttack>(character).IsOn;
        }

        private float EdgeDistance(SimTestWorld sim, Entity unit, Entity other)
        {
            float radii = sim.EntityManager.GetComponentData<BodyRadius>(unit).Value + sim.EntityManager.GetComponentData<BodyRadius>(other).Value;
            return math.distance(sim.LocalPosition(unit), sim.LocalPosition(other)) - radii;
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
