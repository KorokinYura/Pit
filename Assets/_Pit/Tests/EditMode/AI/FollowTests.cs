using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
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
    /// The order to follow an ally (ManualOrderKind.Follow). A warrior stands at the arena entry (1.5, 1.5), its ally, under manual
    /// control with its auto-attack off, where the test puts it. Bodies are 0.3 in radius; the hero walks to the ally from beyond
    /// 2 and stops within 1 (edge distances), or sooner when it can hit somebody or get no nearer; slash reaches 0.5; the rats
    /// have 100 000 health and stand still.
    /// </summary>
    public sealed class FollowTests
    {
        private const string Arena = "arena";
        private const string Slash = "slash";
        private const string Bolt = "bolt";
        private const string Rage = "drink_rage";
        private const float FollowDistance = 2f;
        private const float StopDistance = 1f;
        /// <summary>Longer than any walk here and a swing after it.</summary>
        private const int Ticks = 100;
        private const string NotAnAlly = "Only another living member of the group in the same location can be followed.";

        private readonly float2 _entry = new float2(1.5f, 1.5f);
        /// <summary>1 from the hero's edge at the entry.</summary>
        private readonly float2 _near = new float2(3.1f, 1.5f);
        private readonly float2 _far = new float2(7.5f, 1.5f);
        /// <summary>Covered by slash from the entry, off the way to the ally.</summary>
        private readonly float2 _beside = new float2(1.5f, 2.4f);
        /// <summary>In the auto-attack radius from the entry, not covered.</summary>
        private readonly float2 _above = new float2(1.5f, 5f);
        /// <summary>The middle of the pen (WithPen).</summary>
        private readonly float2 _penned = new float2(5.5f, 4.5f);

        [Test]
        public void FarAlly_WalksUpAndStops()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);

            sim.OrderManualFollow(hero, ally);
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, ally), Is.InRange(StopDistance - 0.2f, StopDistance + 0.01f));
            Assert.That(IsWalking(sim, hero), Is.False);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Follow), "it goes on");
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        [TestCase(FollowDistance - 0.1f, false)]
        [TestCase(FollowDistance + 0.1f, true)]
        public void Standing_WalksOnlyFromBeyondTheDistance(float distance, bool isWalking)
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            sim.Tick(3);

            sim.Teleport(ally, sim.LocalPosition(hero) + new float2(distance + 0.6f, 0f));
            sim.Tick();

            Assert.That(IsWalking(sim, hero), Is.EqualTo(isWalking));
        }

        [Test]
        public void AllyPushedAway_WalksAfterIt()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);

            sim.Queue(new PushRequest { Target = ally, Direction = new float2(1f, 0f), Distance = 4f });
            sim.Tick(10);
            Assert.That(sim.LocalPosition(ally).x, Is.GreaterThan(6f), "precondition: pushed");
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThanOrEqualTo(StopDistance + 0.01f));
        }

        [Test]
        public void Beside_HitsWhomItCovers_WalksToNobody()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            sim.SpawnEnemy("rat", Arena, _above);
            AssertStands(sim, hero);

            var beside = sim.SpawnEnemy("rat", Arena, _beside);

            Assert.That(sim.SkillsSwung(hero, Ticks), Is.Not.Empty.And.All.EqualTo(Id(Slash)));
            Assert.That(OrderOf(sim, hero).AutoTarget, Is.EqualTo(beside));
            Assert.That(math.distance(sim.LocalPosition(hero), _entry), Is.LessThan(0.05f));
        }

        [Test]
        public void AutoAttackOff_FollowsAndHitsNobody()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            sim.SetAutoAttack(hero, false);
            sim.OrderManualFollow(hero, ally);
            sim.Tick(Ticks);
            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThanOrEqualTo(StopDistance + 0.01f));
            sim.SpawnEnemy("rat", Arena, sim.LocalPosition(hero) + new float2(0f, 0.9f));

            AssertStands(sim, hero);
        }

        [Test]
        public void Bow_ShootsFromBesideTheAlly()
        {
            using var sim = NewSim(new BowContent().Add(Content()));
            var (hero, ally) = Pair(sim, _near);
            sim.Equip(hero, BowContent.ShortBow, 0);
            sim.OrderManualFollow(hero, ally);
            // 5.5 from the hero's edge; the bow reaches 6.
            sim.SpawnEnemy("rat", Arena, new float2(1.5f, 7.6f));

            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(BowContent.Shot)));
            Assert.That(math.distance(sim.LocalPosition(hero), _entry), Is.LessThan(0.05f));
        }

        /// <summary>The shot in progress is let go where the hero stands; on the way it draws no other.</summary>
        [Test]
        public void AllyLeavesDuringASwing_FinishesIt_StartsNoneOnTheWay()
        {
            using var sim = NewSim(new BowContent().Add(Content()));
            var (hero, ally) = Pair(sim, _near);
            sim.Equip(hero, BowContent.ShortBow, 0);
            sim.OrderManualFollow(hero, ally);
            var rat = sim.SpawnEnemy("rat", Arena, _above);
            for (int tick = 0; tick < Ticks && !sim.EntityManager.IsComponentEnabled<Swing>(hero); tick++)
            {
                sim.Tick();
            }

            uint impact = sim.EntityManager.GetComponentData<Swing>(hero).ImpactTick;
            sim.EntityManager.GetBuffer<SkillCooldown>(hero).Clear();
            sim.Teleport(ally, new float2(8.5f, 1.5f));
            sim.Tick();
            Assert.That((IsWalking(sim, hero), sim.EntityManager.IsComponentEnabled<Swing>(hero)), Is.EqualTo((true, true)), "it wants to go, and still swings");
            Assert.That(math.distance(sim.LocalPosition(hero), _entry), Is.LessThan(0.05f));

            while (IsWalking(sim, hero))
            {
                var swung = sim.SkillsSwung(hero, 1);
                // Near the ally it stops to shoot again.
                Assert.That(swung.Count == 0 || !IsWalking(sim, hero), Is.True);
                Assert.That(sim.CurrentTick, Is.LessThan(impact + Ticks), "it arrives");
            }

            Assert.That(sim.EntityManager.GetComponentData<Health>(rat).Current, Is.LessThan(100_000), "the shot went off");
            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThanOrEqualTo(FollowDistance));
        }

        /// <summary>Whom it hit beside the ally is behind it: neither its own target nor the group's.</summary>
        [Test]
        public void WalksOn_TargetForgotten()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            var beside = sim.SpawnEnemy("rat", Arena, _beside);
            sim.Tick(2);
            Assert.That(OrderOf(sim, hero).AutoTarget, Is.EqualTo(beside), "precondition");

            sim.Teleport(ally, _far);
            sim.Tick();

            Assert.That(OrderOf(sim, hero).AutoTarget, Is.EqualTo(Entity.Null));
        }

        /// <summary>The member has a rat of its own beside it, yet goes for the one the leader hits beside its ally.</summary>
        [Test]
        public void Leader_TargetIsTheGroupsFocus()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.SetGroupTargetMode(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, GroupTargetMode.Focus);
            sim.OrderManualFollow(hero, ally);
            var member = sim.FindCharacter("member");
            sim.SetControlMode(member, ControlMode.Auto);
            sim.Teleport(member, new float2(6.5f, 5.5f));
            var target = sim.SpawnEnemy("rat", Arena, _beside);
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 5.5f));

            sim.Tick(Ticks);

            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Follow));
            Assert.That(EdgeDistance(sim, member, target), Is.LessThanOrEqualTo(0.5f));
        }

        /// <summary>Nobody told it where to stand, so without the ally it goes for the enemies nearby again.</summary>
        [Test]
        public void AllyDies_Ends_AndTheHold()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            var rat = sim.SpawnEnemy("rat", Arena, _above);
            AssertStands(sim, hero);

            Kill(sim, ally);
            sim.Tick();
            var order = OrderOf(sim, hero);
            Assert.That((order.Kind, order.Target, order.IsHoldingPlace), Is.EqualTo((ManualOrderKind.None, Entity.Null, false)));
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, rat), Is.LessThanOrEqualTo(0.5f));
        }

        /// <summary>A move order gives it a place of its own: the ally's death changes nothing there.</summary>
        [Test]
        public void MoveOrder_ThenAllyDies_HoldsThePlace()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            sim.OrderManualMove(hero, new float2(1.5f, 2.5f));
            sim.Tick(Ticks);
            sim.SpawnEnemy("rat", Arena, _above + new float2(0f, 1f));

            Kill(sim, ally);

            AssertStands(sim, hero);
            Assert.That(OrderOf(sim, hero).IsHoldingPlace, Is.True);
        }

        [Test]
        public void AllyDiesOnTheWay_StopsThere()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            sim.OrderManualFollow(hero, ally);
            sim.Tick(3);
            Assert.That(IsWalking(sim, hero), Is.True, "precondition");

            Kill(sim, ally);
            sim.Tick();

            Assert.That(IsWalking(sim, hero), Is.False);
            AssertStands(sim, hero);
        }

        /// <summary>A Rejoin in the tick after its death brings the ally back before anyone sees it dead.</summary>
        [Test]
        public void AllyDiesAndRejoins_Ends()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Follow), "precondition");
            sim.RequestDamage(ally, 1_000_000);
            for (int tick = 0; tick < 5 && !sim.EntityManager.IsComponentEnabled<Fallen>(ally); tick++)
            {
                sim.Tick();
            }

            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            Assert.That((sim.EntityManager.IsComponentEnabled<Fallen>(ally), sim.EntityManager.HasComponent<LocationId>(ally)), Is.EqualTo((false, true)), "precondition: back");
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        /// <summary>The order ends though the hero walks for a use meanwhile, and the use goes on.</summary>
        [Test]
        public void AllyDiesAndRejoins_DuringAWalkedHandUse_Ends_UseGoesOff()
        {
            using var sim = NewSim(WithBolt());
            var (hero, ally) = Pair(sim, _near);
            sim.PutOnBar(hero, 1, Bolt);
            sim.OrderManualFollow(hero, ally);
            var named = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 7.5f));
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id(Bolt), Aim = new SkillAim { Kind = AimKind.Unit, Unit = named } });
            sim.Tick(5);
            Assert.That((OrderOf(sim, hero).IsWalkingToUse, OrderOf(sim, hero).Kind), Is.EqualTo((true, ManualOrderKind.Follow)), "precondition");

            Kill(sim, ally);
            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.Tick();
            Assert.That(sim.EntityManager.HasComponent<LocationId>(ally), Is.True, "precondition: back");

            Assert.That((OrderOf(sim, hero).IsWalkingToUse, OrderOf(sim, hero).Kind), Is.EqualTo((true, ManualOrderKind.None)));
            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Bolt)));
        }

        /// <summary>
        /// Two enemies between it and the ally at the end of a passage keep it more than 1 away, however it shoves: it hits back,
        /// and with its auto-attack off comes to rest.
        /// </summary>
        [Test]
        public void EnemiesBetween_HitsBackOrRests([Values] bool isOn)
        {
            using var sim = NewSim(WithPassage());
            var (hero, ally) = Pair(sim, new float2(9.5f, 5.5f));
            sim.Teleport(hero, new float2(4.5f, 5.5f));
            sim.SetAutoAttack(hero, isOn);
            sim.SpawnEnemy("rat", Arena, new float2(8.8f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(8.1f, 5.5f));

            sim.OrderManualFollow(hero, ally);
            var swung = sim.SkillsSwung(hero, Ticks);

            Assert.That(EdgeDistance(sim, hero, ally), Is.InRange(StopDistance + 0.05f, FollowDistance));
            Assert.That(swung, isOn ? Is.Not.Empty.And.All.EqualTo(Id(Slash)) : Is.Empty);
            Assert.That((IsWalking(sim, hero), OrderOf(sim, hero).Kind), Is.EqualTo((false, ManualOrderKind.Follow)));
        }

        /// <summary>Near the ally it doesn't walk past an enemy it covers; farther away it does (AllyLeavesDuringASwing).</summary>
        [Test]
        public void NearTheAlly_EnemyCovered_StopsToHitIt()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            sim.OrderManualFollow(hero, ally);
            TickUntilNear(sim, hero, ally);
            Assert.That(IsWalking(sim, hero), Is.True, "precondition");

            sim.SpawnEnemy("rat", Arena, sim.LocalPosition(hero) + new float2(0f, 0.9f));

            Assert.That(sim.SkillsSwung(hero, 3), Is.Not.Empty);
            Assert.That(EdgeDistance(sim, hero, ally), Is.GreaterThan(StopDistance + 0.2f));
        }

        [Test]
        public void NearTheAlly_EnemyCovered_AutoAttackOff_WalksOn()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            sim.SetAutoAttack(hero, false);
            sim.OrderManualFollow(hero, ally);
            TickUntilNear(sim, hero, ally);

            sim.SpawnEnemy("rat", Arena, sim.LocalPosition(hero) + new float2(0f, 0.9f));

            Assert.That(sim.SkillsSwung(hero, Ticks), Is.Empty);
            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThan(StopDistance + 0.1f));
        }

        /// <summary>A stun holds it from its way for a moment: not stuck, so it walks on.</summary>
        [Test]
        public void NearTheAlly_Stunned_WalksOn()
        {
            using var sim = NewSim(new StunContent().Add(Content()));
            var (hero, ally) = Pair(sim, _far);
            sim.OrderManualFollow(hero, ally);
            TickUntilNear(sim, hero, ally);

            sim.LandEffect(hero, StunContent.Stunned);
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThan(StopDistance + 0.1f));
        }

        /// <summary>Near the ally with no path the rest of the way: near enough.</summary>
        [Test]
        public void NearTheAlly_SearchFailed_Stands()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            sim.OrderManualFollow(hero, ally);
            TickUntilNear(sim, hero, ally);
            Assert.That(IsWalking(sim, hero), Is.True, "precondition");

            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            path.PathFailed = true;
            sim.EntityManager.SetComponentData(hero, path);
            sim.Tick();

            Assert.That(IsWalking(sim, hero), Is.False);
        }

        /// <summary>In a passage one cell wide those behind can't get as near as the first.</summary>
        [Test]
        public void ThreeFollowOne_InAPassage_ComeToRest()
        {
            using var sim = NewSim(WithPassage());
            var crew = Crew(sim, new float2(8.5f, 5.5f), new float2(3.5f, 5.5f), new float2(2.5f, 5.5f), new float2(1.5f, 5.5f));

            foreach (var follower in crew.Skip(1))
            {
                sim.OrderManualFollow(follower, crew[0]);
            }

            AssertComeToRest(sim, crew);
            Assert.That(EdgeDistance(sim, crew[1], crew[0]), Is.LessThanOrEqualTo(FollowDistance));
        }

        [Test]
        public void ThreeInACircleOrAChain_ComeToRest([Values] bool isCircle)
        {
            using var sim = NewSim();
            var crew = Crew(sim, new float2(1.5f, 1.5f), new float2(8.5f, 1.5f), new float2(5f, 8f));

            sim.OrderManualFollow(crew[0], crew[1]);
            sim.OrderManualFollow(crew[1], crew[2]);
            if (isCircle)
            {
                sim.OrderManualFollow(crew[2], crew[0]);
            }

            AssertComeToRest(sim, crew);
            Assert.That(EdgeDistance(sim, crew[0], crew[1]), Is.LessThanOrEqualTo(FollowDistance));
            Assert.That(EdgeDistance(sim, crew[1], crew[2]), Is.LessThanOrEqualTo(FollowDistance));
        }

        /// <summary>The leader follows a member on autobattle, which keeps to the leader.</summary>
        [Test]
        public void LeaderFollowsAMemberThatKeepsToIt_ComeToRest()
        {
            using var sim = NewSim();
            var crew = Crew(sim, _entry, new float2(8.5f, 8.5f));
            sim.SetControlMode(crew[1], ControlMode.Auto);

            sim.OrderManualFollow(crew[0], crew[1]);

            AssertComeToRest(sim, crew);
            Assert.That(EdgeDistance(sim, crew[0], crew[1]), Is.LessThanOrEqualTo(FollowDistance));
        }

        [Test]
        public void AllyLeavesTheGroupOrTheLocation_Ends([Values] bool isGroup)
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            sim.Tick();
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Follow), "precondition");

            if (isGroup)
            {
                sim.EntityManager.SetComponentData(ally, new GroupMember());
            }
            else
            {
                sim.EntityManager.SetSharedComponent(ally, new LocationId { Index = 0 });
            }

            sim.Tick();

            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void MoveOrder_EndsIt()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Follow), "precondition");
            var goal = new float2(1.5f, 7.5f);

            sim.OrderManualMove(hero, goal);
            sim.Tick(Ticks);

            Assert.That(math.distance(sim.LocalPosition(hero), goal), Is.LessThan(0.3f));
        }

        [Test]
        public void AttackOrder_EndsIt_AndTheHold()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            Assert.That(OrderOf(sim, hero).IsHoldingPlace, Is.True, "precondition");
            var ordered = sim.SpawnEnemy("rat", Arena, _above);

            sim.OrderManualAttack(hero, ordered);
            Assert.That(OrderOf(sim, hero).IsHoldingPlace, Is.False);
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, ordered), Is.LessThanOrEqualTo(0.5f));
        }

        [Test]
        public void Autobattle_EndsIt()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Follow), "precondition");

            sim.SetControlMode(hero, ControlMode.Auto);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.Teleport(ally, _far);

            AssertStands(sim, hero);
        }

        /// <summary>
        /// Over the wall it can't get to the ally: it stands, hitting whom it reaches, and goes on once there is a way.
        /// </summary>
        [Test]
        public void NoWay_Stands_GoesOnWithOne()
        {
            using var sim = NewSim(WithPen());
            var (hero, ally) = Pair(sim, _penned);
            sim.OrderManualFollow(hero, ally);
            AssertStands(sim, hero);
            sim.SpawnEnemy("rat", Arena, _beside);
            Assert.That(sim.SkillsSwung(hero, 20), Does.Contain(Id(Slash)));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Follow));

            sim.Teleport(ally, _far);
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThanOrEqualTo(StopDistance + 0.01f));
        }

        /// <summary>
        /// A skill that goes off on the way ends neither the order nor the hold: beside the ally it walks to nobody.
        /// </summary>
        [Test]
        public void HandUseOnTheWay_FollowsOn_HoldStays()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            sim.PutOnBar(hero, 1, Rage);
            sim.OrderManualFollow(hero, ally);

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id(Rage) });
            Assert.That(sim.SkillsSwung(hero, 3), Does.Contain(Id(Rage)), "precondition");
            sim.Tick(Ticks);
            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThanOrEqualTo(StopDistance + 0.01f));

            sim.SpawnEnemy("rat", Arena, sim.LocalPosition(hero) + new float2(0f, 3f));
            AssertStands(sim, hero);
        }

        [Test]
        public void WalkedHandUse_FollowsOnAfterIt()
        {
            using var sim = NewSim(WithBolt());
            var (hero, ally) = Pair(sim, _near);
            sim.PutOnBar(hero, 1, Bolt);
            sim.OrderManualFollow(hero, ally);
            var named = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 7.5f));

            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 1, SkillId = Id(Bolt), Aim = new SkillAim { Kind = AimKind.Unit, Unit = named } });
            sim.Tick(5);
            Assert.That((OrderOf(sim, hero).IsWalkingToUse, OrderOf(sim, hero).Kind), Is.EqualTo((true, ManualOrderKind.Follow)));
            Assert.That(sim.SkillsSwung(hero, Ticks), Does.Contain(Id(Bolt)));

            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThanOrEqualTo(StopDistance + 0.01f));
            Assert.That(OrderOf(sim, hero).IsHoldingPlace, Is.True);
        }

        [Test]
        public void UnwatchedGroup_GoesOn()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            sim.OrderManualFollow(hero, ally);

            sim.Observe(Entity.Null);
            sim.Teleport(ally, _far);
            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, ally), Is.LessThanOrEqualTo(StopDistance + 0.01f));
        }

        [Test]
        public void FollowingEachOther_MeetAndStand()
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            sim.Queue(new ManualFollowRequest { Character = hero, Ally = ally });
            sim.OrderManualFollow(ally, hero);

            sim.Tick(Ticks);

            Assert.That(EdgeDistance(sim, hero, ally), Is.InRange(0.4f, StopDistance + 0.01f));
            var place = sim.LocalPosition(ally);
            AssertStands(sim, hero);
            Assert.That(math.distance(sim.LocalPosition(ally), place), Is.LessThan(0.05f));
        }

        /// <summary>A follow order starts now, as a move order does: what the hero is doing is broken off.</summary>
        [Test]
        public void Order_BreaksASwingOrACharge([Values] bool isCharge)
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _far);
            StartAction(sim, hero, isCharge);

            sim.OrderManualFollow(hero, ally);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Charge>(hero).IsCancelled, Is.EqualTo(isCharge));
            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(_entry.x + 0.1f), "it is on its way");
        }

        public enum Followed
        {
            Self,
            Enemy,
            OtherGroup,
            Dead,
            Elsewhere,
            Nobody,
        }

        /// <summary>The order before it goes on, and so does the swing.</summary>
        [Test]
        public void NotAnAllyHere_Rejected([Values] Followed followed)
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            var ordered = sim.SpawnEnemy("rat", Arena, _far);
            var target = followed switch
            {
                Followed.Self => hero,
                Followed.Enemy => ordered,
                Followed.OtherGroup => sim.Hire("stranger", "warrior"),
                Followed.Nobody => Entity.Null,
                _ => ally,
            };
            if (followed == Followed.OtherGroup)
            {
                sim.SendGroup(sim.CreateGroup(target), Arena);
            }
            else if (followed == Followed.Dead)
            {
                Kill(sim, ally);
                sim.Tick();
            }
            else if (followed == Followed.Elsewhere)
            {
                sim.EntityManager.SetSharedComponent(ally, new LocationId { Index = 0 });
            }

            sim.OrderManualAttack(hero, ordered);
            StartAction(sim, hero, isCharge: false);
            sim.OrderManualFollow(hero, target);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { NotAnAlly }));
            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).Target), Is.EqualTo((ManualOrderKind.Attack, ordered)));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True);
        }

        [Test]
        public void OnAutobattleOrUnwatched_Rejected([Values] bool isAuto)
        {
            using var sim = NewSim();
            var (hero, ally) = Pair(sim, _near);
            if (isAuto)
            {
                sim.SetControlMode(hero, ControlMode.Auto);
            }
            else
            {
                sim.Observe(Entity.Null);
            }

            sim.OrderManualFollow(hero, ally);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { isAuto ? "Character is not under manual control." : "Character's group is not observed." }));
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        private ContentDefinitions Content()
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            return content;
        }

        /// <summary>With a melee blow by hand at one named enemy.</summary>
        private ContentDefinitions WithBolt()
        {
            var content = Content();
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

        /// <summary>With the arena's cells of y 5 walled off from the rest.</summary>
        private ContentDefinitions WithPassage()
        {
            var content = Content();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(
                Enumerable.Range(0, 10).SelectMany(x => new[] { new int2(x, 4), new int2(x, 6) }));
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? Content(), enemyDecisions: false);
        }

        /// <summary>
        /// A watched group of three under manual control: the hero, which leads, the ally and a member out of the way.
        /// </summary>
        private (Entity Hero, Entity Ally) Pair(SimTestWorld sim, float2 allyPlace)
        {
            var crew = Crew(sim, _entry, allyPlace, new float2(8.5f, 8.5f));
            return (crew[0], crew[1]);
        }

        /// <summary>
        /// A watched group under manual control at these places; only the first, which leads, has its auto-attack on.
        /// </summary>
        private Entity[] Crew(SimTestWorld sim, params float2[] places)
        {
            var names = new[] { "hero", "ally", "member", "fourth" };
            var crew = places.Select((_, i) => sim.Hire(names[i], "warrior")).ToArray();
            var group = sim.CreateGroup(crew);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            foreach (var character in crew)
            {
                sim.SetAutoAttack(character, character == crew[0]);
                sim.SetControlMode(character, ControlMode.Manual);
            }

            for (int i = 0; i < crew.Length; i++)
            {
                sim.Teleport(crew[i], places[i]);
            }

            return crew;
        }

        /// <summary>Until the follower is well inside FollowDistance and still on its way.</summary>
        private void TickUntilNear(SimTestWorld sim, Entity hero, Entity ally)
        {
            for (int tick = 0; tick < Ticks && EdgeDistance(sim, hero, ally) > FollowDistance - 0.3f; tick++)
            {
                sim.Tick();
            }
        }

        /// <summary>After a while nobody walks or moves any more.</summary>
        private void AssertComeToRest(SimTestWorld sim, Entity[] crew)
        {
            sim.Tick(3 * Ticks);
            var places = crew.Select(sim.LocalPosition).ToArray();
            for (int tick = 0; tick < 30; tick++)
            {
                Assert.That(crew.Select(character => IsWalking(sim, character)), Is.All.False);
                sim.Tick();
            }

            for (int i = 0; i < crew.Length; i++)
            {
                Assert.That(math.distance(sim.LocalPosition(crew[i]), places[i]), Is.LessThan(0.05f));
            }
        }

        /// <summary>A long swing, or a charge at nobody.</summary>
        private void StartAction(SimTestWorld sim, Entity hero, bool isCharge)
        {
            if (isCharge)
            {
                sim.EntityManager.SetComponentData(hero, new Charge { SkillId = Id(Slash), Level = 1, EndTick = sim.CurrentTick + 50 });
                sim.EntityManager.SetComponentEnabled<Charge>(hero, true);
                return;
            }

            sim.EntityManager.SetComponentData(hero, new Swing { SkillId = Id("battle_cry"), StartTick = sim.CurrentTick, ImpactTick = sim.CurrentTick + 50 });
            sim.EntityManager.SetComponentEnabled<Swing>(hero, true);
        }

        /// <summary>For a while it hits nobody and stays where it is.</summary>
        private void AssertStands(SimTestWorld sim, Entity hero)
        {
            var place = sim.LocalPosition(hero);
            Assert.That(sim.SkillsSwung(hero, 30), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), place), Is.LessThan(0.05f));
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 1_000_000);
            sim.Tick();
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(character);
        }

        private bool IsWalking(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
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
