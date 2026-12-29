using NUnit.Framework;
using Pit.Sim.AI;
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
    /// A character's auto-loot: on autobattle, on, it walks to loot; off, loot changes nothing it does. What lies within the pickup
    /// radius it takes either way. Enemies decide nothing; a hero stands at the arena's entry (1.5, 1.5).
    /// </summary>
    public sealed class AutoLootTests
    {
        private const string Arena = "arena";
        private const string Tail = "rat_tail";
        private const string Spark = "spark";
        /// <summary>More than the walk to the tail takes.</summary>
        private const int Ticks = 30;
        /// <summary>Two tiles above the entry, past the pickup radius.</summary>
        private static readonly float2 Away = new float2(1.5f, 3.5f);

        [Test]
        public void NewCharacter_On()
        {
            using var sim = NewSim();

            Assert.That(IsOn(sim, sim.Hire("hero", "warrior")), Is.True);
        }

        [Test]
        public void Autobattle_WalksToLoot_OnlyWhileOn([Values] bool isOn)
        {
            using var sim = NewSim();
            var hero = Send(sim, isOn);
            var before = sim.LocalPosition(hero);
            sim.DropItem(Tail, 1, Arena, Away);

            sim.Tick(Ticks);

            Assert.That(sim.CountOf(hero, Tail), Is.EqualTo(isOn ? 1 : 0));
            Assert.That(math.distance(before, sim.LocalPosition(hero)) > 0.5f, Is.EqualTo(isOn));
        }

        /// <summary>On, the loot comes before a calm enemy; off, it has no say: the rat is attacked at once.</summary>
        [Test]
        public void Off_CalmPassiveInReach_StruckAtOnce([Values] bool isOn, [Values] bool isLooped)
        {
            using var sim = NewSim();
            var hero = Send(sim, isOn);
            if (isLooped)
            {
                LoopSpark(sim, hero);
            }

            sim.SpawnEnemy("rat", Arena, new float2(2.4f, 1.5f));
            sim.DropItem(Tail, 1, Arena, Away);

            Assert.That(sim.SkillsSwung(hero, 1), isOn ? Is.Empty : Is.Not.Empty);
        }

        /// <summary>The leader is far away and the tail lies beside the member: off, the member follows as if nothing lay there.</summary>
        [Test]
        public void Off_MemberFollowsItsLeader([Values] bool isOn)
        {
            using var sim = NewSim();
            var (leader, member) = SendApart(sim, isOn);
            sim.DropItem(Tail, 1, Arena, Away);

            sim.Tick();

            AssertWalksTo(sim, member, isOn ? Away : sim.LocalPosition(leader));
        }

        [Test]
        public void WithinPickupRadius_TakenEitherWay([Values] bool isOn, [Values] ControlMode mode)
        {
            using var sim = NewSim();
            var hero = Send(sim, isOn);
            sim.SetControlMode(hero, mode);
            float reach = sim.EntityManager.GetComponentData<BodyRadius>(hero).Value + sim.GetSingleton<Pit.Sim.Core.SimConfig>().PickupRadius;
            sim.DropItem(Tail, 1, Arena, sim.LocalPosition(hero) + new float2(0f, reach - 0.05f));

            sim.Tick();

            Assert.That(sim.CountOf(hero, Tail), Is.EqualTo(1));
        }

        /// <summary>Its leader stands far off and the tail lies on the way there: it takes it without turning to it.</summary>
        [Test]
        public void Off_PassedOnTheWay_Taken()
        {
            using var sim = NewSim();
            var (leader, member) = SendApart(sim, isOn: false);
            var tail = new float2(4.5f, 1.5f);
            sim.DropItem(Tail, 1, Arena, tail);
            sim.Tick();
            Assert.That(sim.CountOf(member, Tail), Is.Zero, "precondition: out of reach at first");

            for (int tick = 0; tick < Ticks && sim.CountOf(member, Tail) == 0; tick++)
            {
                AssertWalksTo(sim, member, sim.LocalPosition(leader));
                sim.Tick();
            }

            Assert.That(sim.CountOf(member, Tail), Is.EqualTo(1));
            AssertWalksTo(sim, member, sim.LocalPosition(leader));
        }

        /// <summary>Switched off on its way to the tail, it gives the walk up in the same tick: a member goes to its leader, one alone stops.</summary>
        [Test]
        public void SwitchedOffOnTheWay_GivesTheWalkUp([Values] bool hasLeader)
        {
            using var sim = NewSim();
            var (leader, hero) = hasLeader ? SendApart(sim, isOn: true) : (Entity.Null, Send(sim, isOn: true));
            sim.DropItem(Tail, 1, Arena, new float2(1.5f, 6.5f));
            sim.Tick(3);
            AssertWalksTo(sim, hero, new float2(1.5f, 6.5f));

            sim.SetAutoLoot(hero, false);

            if (hasLeader)
            {
                AssertWalksTo(sim, hero, sim.LocalPosition(leader));
            }
            else
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
            }

            sim.Tick(Ticks);
            Assert.That(sim.CountOf(hero, Tail), Is.Zero);
        }

        [Test]
        public void Manual_NeverWalksToLoot([Values] bool isOn)
        {
            using var sim = NewSim();
            var hero = Send(sim, isOn);
            sim.SetControlMode(hero, ControlMode.Manual);
            var before = sim.LocalPosition(hero);
            sim.DropItem(Tail, 1, Arena, Away);

            sim.Tick(Ticks);

            Assert.That(math.distance(before, sim.LocalPosition(hero)), Is.LessThan(0.01f));
            Assert.That(sim.CountOf(hero, Tail), Is.Zero);
        }

        [Test]
        public void Request_SetsItsOwnKindOnly()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");

            sim.SetAutoLoot(hero, false);
            Assert.That((IsOn(sim, hero), AutoAttacks(sim, hero), IsOn(sim, other)), Is.EqualTo((false, true, true)));

            sim.SetAutoAttack(hero, false);
            sim.SetAutoLoot(hero, true);
            Assert.That((IsOn(sim, hero), AutoAttacks(sim, hero)), Is.EqualTo((true, false)));
            Assert.That(sim.CountEntitiesWith<SetAutoActionRequest>(), Is.Zero);
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        /// <summary>Whom a manually controlled character attacks by itself or goes round something after has nothing to do with loot.</summary>
        [Test]
        public void Request_Off_KeepsTheTargets()
        {
            using var sim = NewSim();
            var hero = Send(sim, isOn: true);
            sim.SetControlMode(hero, ControlMode.Manual);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).AutoTarget, Is.EqualTo(rat), "precondition");
            sim.DisableDecisions();
            sim.EntityManager.SetComponentData(hero, new ChasedTarget { Unit = rat, WalkLeft = 3f, RememberedTick = sim.CurrentTick });

            sim.SetAutoLoot(hero, false);

            Assert.That(IsOn(sim, hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).AutoTarget, Is.EqualTo(rat));
            var chased = sim.EntityManager.GetComponentData<ChasedTarget>(hero);
            Assert.That((chased.Unit, chased.WalkLeft), Is.EqualTo((rat, 3f)));
        }

        [Test]
        public void Request_NotACharacter_Refused()
        {
            using var sim = NewSim();
            sim.Hire("hero", "warrior");

            sim.SetAutoLoot(sim.Stash, true);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Only a character has an auto-loot setting." }));
        }

        [Test]
        public void Request_UnknownKind_Refused()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");

            sim.Queue(new SetAutoActionRequest { Character = hero, Kind = (AutoActionKind)5, IsOn = false });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Unknown automatic action." }));
            Assert.That((IsOn(sim, hero), AutoAttacks(sim, hero)), Is.EqualTo((true, true)));
        }

        /// <summary>Of several in one tick switching on wins, for each kind apart.</summary>
        [Test]
        public void Request_SeveralInOneTick_OnWinsPerKind([Values] bool first)
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            sim.SetAutoLoot(hero, false);

            sim.Queue(new SetAutoActionRequest { Character = hero, Kind = AutoActionKind.Loot, IsOn = first });
            sim.Queue(new SetAutoActionRequest { Character = hero, Kind = AutoActionKind.Attack, IsOn = false });
            sim.Queue(new SetAutoActionRequest { Character = hero, Kind = AutoActionKind.Loot, IsOn = !first });
            sim.Tick();

            Assert.That((IsOn(sim, hero), AutoAttacks(sim, hero)), Is.EqualTo((true, false)));
        }

        private void LoopSpark(SimTestWorld sim, Entity hero)
        {
            sim.SetKnownLevel(hero, Spark, 1);
            for (int slot = 0; slot < sim.BarOf(hero).Length; slot++)
            {
                sim.PutOnBar(hero, slot);
            }

            sim.PutOnBar(hero, 0, Spark, isLooped: true);
            sim.SetAutoAttack(hero, false);
        }

        private bool IsOn(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<AutoLoot>(character).IsOn;
        }

        private bool AutoAttacks(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<AutoAttack>(character).IsOn;
        }

        private Entity Send(SimTestWorld sim, bool isOn)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetAutoLoot(hero, isOn);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        /// <summary>A member at the entry and its leader, which stands without an order seven tiles to the right.</summary>
        private (Entity Leader, Entity Member) SendApart(SimTestWorld sim, bool isOn)
        {
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            sim.SendGroup(sim.CreateGroup(leader, member), Arena);
            sim.SetAutoLoot(member, isOn);
            sim.SetControlMode(leader, ControlMode.Manual);
            sim.Teleport(leader, new float2(8.5f, 1.5f));
            sim.Teleport(member, new float2(1.5f, 1.5f));
            return (leader, member);
        }

        private void AssertWalksTo(SimTestWorld sim, Entity unit, float2 localPosition)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(unit), Is.True, "it walks");
            Assert.That(math.distance(sim.EntityManager.GetComponentData<MoveIntent>(unit).TargetPosition, sim.ToWorld(Arena, localPosition)), Is.LessThan(0.01f));
        }

        private SimTestWorld NewSim()
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Temperament = Temperament.Passive;
            content.Skills.Find(skill => skill.Key == Spark).Range = 5f;
            return new SimTestWorld(content, enemyDecisions: false);
        }
    }
}
