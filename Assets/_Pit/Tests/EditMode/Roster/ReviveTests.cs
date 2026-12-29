#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Save;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Roster
{
    /// <summary>
    /// Resurrection (Plan 06 M7): a FallenAlly skill's impact starts a dead member of the user's group getting up where its
    /// body lies, and RiseTicks (10) later it is a unit there with a share of its health and mana. A use takes 20 ticks to
    /// land and its request is handled in the tick after. In most tests "a" raises "b", nobody decides, and the arena is empty.
    /// </summary>
    public sealed class ReviveTests
    {
        private const string Arena = "arena";
        private const string Field = "field";
        private const string Resurrection = ReviveContent.Resurrection;
        private const string Stance = ToggleContent.Berserker;
        private const int Impact = ReviveContent.ImpactTicks;
        private const int RiseTicks = 10;
        private const int MainHand = 0;
        private static readonly float2 Entry = new float2(1.5f, 1.5f);
        /// <summary>Where "b" dies.</summary>
        private static readonly float2 Grave = new float2(5.5f, 4.5f);
        /// <summary>Where "a" stands: 1.7 tiles from its edge to the grave.</summary>
        private static readonly float2 Beside = new float2(3.5f, 4.5f);

        [Test]
        public void RisesWhereItLay_AfterRiseTicks()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            var body = BodyOf(sim, dead);
            var place = sim.EntityManager.GetComponentData<LocalTransform>(body).Position.xy;

            Cast(sim, raiser, dead);
            sim.Tick(Impact);
            Assert.That(sim.EntityManager.GetComponentData<FallenBody>(body).RiseTick, Is.Zero, "landed, handled in the next tick");
            sim.Tick();

            var rising = sim.EntityManager.GetComponentData<FallenBody>(body);
            Assert.That((rising.RiseTick, rising.RisePercent), Is.EqualTo((sim.CurrentTick + RiseTicks, ReviveContent.Percent)));
            var rise = Rises(sim).Single();
            Assert.That((rise.Character, rise.LocationIndex), Is.EqualTo((dead, IndexOf(sim, Arena))));
            Assert.That(math.distance(rise.Position, place), Is.LessThan(0.001f));
            sim.Tick();
            Assert.That(Rises(sim), Is.Empty, "told once");
            sim.Tick(RiseTicks - 2);
            Assert.That((IsFallen(sim, dead), BodyOf(sim, dead)), Is.EqualTo((true, body)), "a tick before it stands");
            sim.AssertNoBodyLeaks();

            sim.Tick();

            AssertStands(sim, dead);
            Assert.That(math.distance(sim.LocalPosition(dead), Grave), Is.LessThan(0.01f));
            var home = sim.EntityManager.GetComponentData<HomePosition>(dead).Value;
            Assert.That(math.distance(home, sim.ToWorld(Arena, Entry)), Is.LessThan(0.001f), "home is the entry, as for one that arrived");
        }

        [TestCase(100, 30, 3000, 30)]
        [TestCase(95, 30, 2850, 28)]
        [TestCase(50, 1, 100, 0, Description = "never less than 1 health")]
        public void HealthAndMana_ShareOfMax(int max, int percent, int healthInHundredths, int mana)
        {
            var content = Content(percent);
            var warrior = content.Classes.Find(definition => definition.Key == "warrior");
            (warrior.BaseStats.MaxHp, warrior.BaseStats.MaxMana) = (max, max);
            using var sim = NewSim(content);
            var (raiser, dead) = RaiserAndDead(sim);

            RaiseUp(sim, raiser, dead);

            Assert.That((sim.EntityManager.HealthInHundredths(dead), ManaOf(sim, dead)), Is.EqualTo((healthInHundredths, mana)));
            Assert.That(ManaOf(sim, raiser), Is.EqualTo(max - ReviveContent.ManaCost));
        }

        [TestCase(2, 45)]
        [TestCase(3, 60)]
        public void HigherLevel_MoreHealth(int level, int health)
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            sim.SetKnownLevel(raiser, Resurrection, level);

            RaiseUp(sim, raiser, dead);

            Assert.That((HealthOf(sim, dead), ManaOf(sim, dead)), Is.EqualTo((health, health)));
        }

        [Test]
        public void WhileRising_NotAUnit_CantBeHit()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            StartRise(sim, raiser, dead);
            var rat = sim.SpawnEnemy("rat", Arena, Grave + new float2(0.7f, 0f));

            sim.RequestDamage(dead, 1000);
            sim.OrderSkill(rat, "bite", dead);
            sim.Tick();

            Assert.That(ResultOf(sim, rat), Is.EqualTo(SkillUseResult.InvalidTarget));
            Assert.That(sim.EntityManager.HasComponent<Team>(dead), Is.False);
            Assert.That(sim.EntityManager.HasComponent<PhysicsCollider>(BodyOf(sim, dead)), Is.False);
            sim.Tick(RiseTicks - 1);
            AssertStands(sim, dead);
            Assert.That(HealthOf(sim, dead), Is.EqualTo(ReviveContent.Percent));

            sim.OrderSkill(rat, "bite", dead);
            sim.Tick(2);
            Assert.That(HealthOf(sim, dead), Is.LessThan(ReviveContent.Percent), "nothing protects it once it stands");
        }

        [Test]
        public void BodyGone_GroupMemberAgain()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            var group = GroupOf(sim, dead);
            uint fell = sim.EntityManager.GetComponentData<Fallen>(dead).Tick;

            RaiseUp(sim, raiser, dead);

            Assert.That(sim.Bodies(), Is.Empty);
            var fallen = sim.EntityManager.GetComponentData<Fallen>(dead);
            Assert.That((fallen.Body, fallen.Tick), Is.EqualTo((Entity.Null, fell)), "the fall is remembered");
            Assert.That(GroupOf(sim, dead), Is.EqualTo(group));
            var members = sim.EntityManager.GetBuffer<GroupMemberEntry>(group, true).AsNativeArray().ToArray();
            Assert.That(members.Select(member => member.Character), Is.EqualTo(new[] { raiser, dead }));
        }

        [Test]
        public void OtherGroupsBody_InvalidTarget()
        {
            using var sim = NewSim();
            var (raiser, _) = RaiserAndDead(sim);
            var others = SendParty(sim, Arena, "x", "y");
            KillAt(sim, others[0], Grave + new float2(1f, 0f));

            AssertRefused(sim, raiser, others[0], SkillUseResult.InvalidTarget);
        }

        /// <summary>The target is a dead member: neither the user, a living one, a dead member's body entity nor nobody.</summary>
        [Test]
        public void NotADeadMember_InvalidTarget()
        {
            using var sim = NewSim();
            var heroes = SendParty(sim, Arena, "a", "b", "c");
            MakeRaiser(sim, heroes[0]);
            KillAt(sim, heroes[2], Grave);
            sim.Teleport(heroes[0], Beside);

            foreach (var target in new[] { heroes[0], heroes[1], BodyOf(sim, heroes[2]), Entity.Null })
            {
                AssertRefused(sim, heroes[0], target, SkillUseResult.InvalidTarget);
            }
        }

        [Test]
        public void OtherLocation_InvalidTarget()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            sim.EntityManager.SetSharedComponent(BodyOf(sim, dead), new LocationId { Index = IndexOf(sim, Field) });

            AssertRefused(sim, raiser, dead, SkillUseResult.InvalidTarget);
        }

        /// <summary>One that already gets up can't be raised once more.</summary>
        [Test]
        public void AlreadyRising_InvalidTarget()
        {
            using var sim = NewSim();
            var heroes = SendParty(sim, Arena, "a", "b", "c");
            MakeRaiser(sim, heroes[0]);
            MakeRaiser(sim, heroes[2]);
            KillAt(sim, heroes[1], Grave);
            sim.Teleport(heroes[0], Beside);
            sim.Teleport(heroes[2], Beside + new float2(0f, 1f));
            StartRise(sim, heroes[0], heroes[1]);

            AssertRefused(sim, heroes[2], heroes[1], SkillUseResult.InvalidTarget);
        }

        /// <summary>From the user's edge to the body's place: 5.1 tiles are too far, 4.9 are not.</summary>
        [Test]
        public void OutOfRange_NothingSpent()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            sim.Teleport(raiser, Grave + new float2(-0.1f, 5.4f));

            AssertRefused(sim, raiser, dead, SkillUseResult.OutOfRange);

            sim.Teleport(raiser, Grave + new float2(-0.1f, 5.18f));
            RaiseUp(sim, raiser, dead);
        }

        [Test]
        public void AcrossWall_Works()
        {
            using var sim = NewSim(new ReviveContent().Add(new TestContent().CreateFieldWithWall()));
            var heroes = SendParty(sim, Field, "a", "b");
            MakeRaiser(sim, heroes[0]);
            KillAt(sim, heroes[1], new float2(9.5f, 5.5f));
            sim.Teleport(heroes[0], new float2(7.5f, 5.5f));

            RaiseUp(sim, heroes[0], heroes[1]);
        }

        [Test]
        public void RaiserHitDuringCast_StillLands()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            Cast(sim, raiser, dead);
            sim.Tick(5);

            sim.RequestDamage(raiser, 30);
            sim.Tick(Impact - 5 + 1 + RiseTicks);

            Assert.That(HealthOf(sim, raiser), Is.EqualTo(70), "precondition: hit");
            AssertStands(sim, dead);
        }

        [Test]
        public void MoveOrderDuringCast_StillRaises_ThenWalks()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            sim.Observe(GroupOf(sim, raiser));
            sim.SetControlMode(raiser, ControlMode.Manual);
            Cast(sim, raiser, dead);
            sim.Tick(5);

            sim.EnableSystem<CharacterDecisionSystem>();
            sim.OrderManualMove(raiser, Entry);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(raiser), Is.True);
            sim.Tick(Impact - 5 + RiseTicks);

            AssertStands(sim, dead);
            Assert.That(ManaOf(sim, raiser), Is.EqualTo(100 - ReviveContent.ManaCost), "spent once");
            Assert.That(math.distance(sim.LocalPosition(raiser), Entry), Is.LessThan(math.distance(Beside, Entry) - 0.5f), "on its way");
        }

        [Test]
        public void RaiserDiesDuringCast_NobodyRises()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            Cast(sim, raiser, dead);
            sim.Tick(5);

            Kill(sim, raiser);
            sim.Tick(Impact + 1 + RiseTicks);

            AssertLies(sim, dead);
            AssertLies(sim, raiser);
        }

        /// <summary>The higher percent wins, whichever of the two casts first; both paid.</summary>
        [Test]
        public void TwoCasts_SameTick_OneRise_SecondWasted([Values] bool isHigherFirst)
        {
            using var sim = NewSim();
            var heroes = SendParty(sim, Arena, "a", "b", "c");
            var raisers = new[] { heroes[0], heroes[2] };
            MakeRaiser(sim, raisers[0], isHigherFirst ? 3 : 1);
            MakeRaiser(sim, raisers[1], isHigherFirst ? 1 : 3);
            KillAt(sim, heroes[1], Grave);
            sim.Teleport(raisers[0], Beside);
            sim.Teleport(raisers[1], Beside + new float2(0f, 1f));

            sim.OrderSkill(raisers[0], Resurrection, heroes[1]);
            sim.OrderSkill(raisers[1], Resurrection, heroes[1]);
            sim.Tick(1 + Impact);
            Assert.That(sim.CountEntitiesWith<ReviveRequest>(), Is.EqualTo(2), "precondition: both landed");
            sim.Tick();

            Assert.That(Rises(sim), Has.Length.EqualTo(1));
            Assert.That(sim.CountEntitiesWith<ReviveRequest>(), Is.Zero);
            sim.Tick(RiseTicks);
            AssertStands(sim, heroes[1]);
            Assert.That(HealthOf(sim, heroes[1]), Is.EqualTo(60));
            Assert.That(raisers.Select(raiser => ManaOf(sim, raiser)), Has.All.EqualTo(100 - ReviveContent.ManaCost));
            sim.Tick(RiseTicks + 1);
            Assert.That(HealthOf(sim, heroes[1]), Is.EqualTo(60), "raised once");
        }

        /// <summary>A Rejoin during the cast, or in the very tick its request is handled, comes first: the cast is wasted.</summary>
        [TestCase(5)]
        [TestCase(Impact)]
        public void RejoinDuringCast_Wasted(int ticksAfterStart)
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            Cast(sim, raiser, dead);
            sim.Tick(ticksAfterStart);
            Assert.That(sim.CountEntitiesWith<ReviveRequest>(), Is.EqualTo(ticksAfterStart == Impact ? 1 : 0), "precondition");

            sim.Rejoin(GroupOf(sim, dead));

            AssertArrivedOnce(sim, dead);
            Assert.That(ManaOf(sim, raiser), Is.EqualTo(100 - ReviveContent.ManaCost), "stays spent");
        }

        /// <summary>The cast was at the fall it began with: a new one, in reach too, is another.</summary>
        [Test]
        public void RejoinedAndDiedAgainDuringCast_Wasted()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            Cast(sim, raiser, dead);
            sim.Rejoin(GroupOf(sim, dead));
            AssertStands(sim, dead);
            KillAt(sim, dead, Grave);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(raiser), Is.True, "precondition: still casting");

            for (int tick = 0; tick < Impact + RiseTicks + 2; tick++)
            {
                sim.Tick();
                AssertLies(sim, dead);
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(raiser), Is.False, "it landed on nobody");
            Assert.That(ManaOf(sim, raiser), Is.EqualTo(100 - ReviveContent.ManaCost), "stays spent");
            sim.AssertNoBodyLeaks();
        }

        /// <summary>The tick of the fall is before the use's own, so one without a cast time, started right after it, still raises.</summary>
        [Test]
        public void InstantUse_TickAfterTheFall_Raises()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == Resurrection).ImpactTicks = 0;
            using var sim = NewSim(content);
            var (raiser, dead) = RaiserAndDead(sim);
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(dead).Tick, Is.EqualTo(sim.CurrentTick), "precondition: just died");

            sim.OrderSkill(raiser, Resurrection, dead);
            sim.Tick(2 + RiseTicks);

            AssertStands(sim, dead);
        }

        /// <summary>Right after the rise began, and in the tick the member would stand up in.</summary>
        [TestCase(0)]
        [TestCase(RiseTicks - 1)]
        public void RejoinDuringRise_ArrivesAtEntryOnce(int ticksIntoRise)
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            StartRise(sim, raiser, dead);
            sim.Tick(ticksIntoRise);

            sim.Rejoin(GroupOf(sim, dead));

            AssertArrivedOnce(sim, dead);
        }

        /// <summary>The debug panel's heal raises everyone at the entry as a Rejoin does.</summary>
        [Test]
        public void HealGroupDuringRise_ArrivesAtEntryOnce()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            StartRise(sim, raiser, dead);
            sim.Tick(RiseTicks - 1);

            sim.Queue(new HealGroupRequest { Group = GroupOf(sim, dead) });
            sim.Tick();

            AssertArrivedOnce(sim, dead);
        }

        /// <summary>With the cast's request still waiting, right after the rise began, and in the tick the member would stand up in.</summary>
        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(RiseTicks - 1)]
        public void RecallDuringRise_NothingLeft(int ticksIntoRise)
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            Cast(sim, raiser, dead);
            sim.Tick(Impact + 1 + ticksIntoRise);
            Assert.That(sim.EntityManager.GetComponentData<FallenBody>(BodyOf(sim, dead)).RiseTick > 0, Is.EqualTo(ticksIntoRise >= 0), "precondition");

            sim.Recall(GroupOf(sim, dead));
            sim.Tick(RiseTicks + 1);

            Assert.That(sim.Bodies(), Is.Empty);
            Assert.That(sim.CountEntitiesWith<ReviveRequest>(), Is.Zero);
            Assert.That(IsFallen(sim, dead), Is.False);
            Assert.That(new[] { raiser, dead }.Select(hero => sim.EntityManager.HasComponent<Team>(hero)), Has.All.False, "both in the hub");
            sim.AssertNoBodyLeaks();
        }

        /// <summary>The whole group lies dead for a moment, and one of it stands up again.</summary>
        [Test]
        public void RaiserDiesDuringRise_StillRises()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim);
            StartRise(sim, raiser, dead);

            Kill(sim, raiser);
            sim.Tick(RiseTicks - 1);

            AssertStands(sim, dead);
            AssertLies(sim, raiser);
            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(dead), Is.False, "nobody is left to walk back to");
        }

        /// <summary>The body lies against the wall right of it, one member stands exactly on it and one half on it.</summary>
        [Test]
        public void UnitsOnBody_PushedApart_NobodyInWall()
        {
            using var sim = NewSim(new ReviveContent().Add(new TestContent().CreateFieldWithWall()));
            var heroes = SendParty(sim, Field, "a", "b", "c", "d");
            MakeRaiser(sim, heroes[0]);
            var grave = new float2(7.69f, 5.5f);
            KillAt(sim, heroes[1], grave);
            sim.Teleport(heroes[0], new float2(5.5f, 5.5f));
            StartRise(sim, heroes[0], heroes[1]);
            sim.Teleport(heroes[2], grave);
            sim.Teleport(heroes[3], grave + new float2(-0.3f, 0.1f));

            for (int tick = 0; tick < RiseTicks + 30; tick++)
            {
                sim.Tick();
                Assert.That(Living(sim, heroes).Select(hero => sim.LocalPosition(hero).x), Has.All.LessThan(7.75f), $"tick {tick}: in the wall");
            }

            var places = Living(sim, heroes).Select(hero => sim.LocalPosition(hero)).ToArray();
            Assert.That(places, Has.Length.EqualTo(4));
            for (int i = 0; i < places.Length; i++)
            {
                for (int j = i + 1; j < places.Length; j++)
                {
                    Assert.That(math.distance(places[i], places[j]), Is.GreaterThan(0.55f), $"{places[i]} and {places[j]}");
                }
            }
        }

        [Test]
        public void RaisedNearGroup_FirstInOrder_LeadsAtOnce()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim, isDeadFirst: true);

            RaiseUp(sim, raiser, dead);

            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(dead), Is.False, "in the tick it stands up");
            Assert.That(LeaderOf(sim, GroupOf(sim, dead)), Is.EqualTo(dead));
        }

        /// <summary>Its group walked off while it got up: it leads again only when it is back.</summary>
        [Test]
        public void RaisedFarFromGroup_WalksBackFirst()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim, isDeadFirst: true);
            StartRise(sim, raiser, dead);
            sim.Teleport(raiser, new float2(1.5f, 9f));
            sim.EnableSystem<CharacterDecisionSystem>();

            sim.Tick(RiseTicks);
            AssertStands(sim, dead);
            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(dead), Is.True, "5.4 tiles away, edge to edge");
            Assert.That(LeaderOf(sim, GroupOf(sim, dead)), Is.EqualTo(raiser));
            for (int tick = 0; tick < 100 && sim.EntityManager.IsComponentEnabled<Rejoining>(dead); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(dead), Is.False);
            Assert.That(math.distance(sim.LocalPosition(dead), Grave), Is.GreaterThan(0.5f), "it walked");
        }

        /// <summary>The rat sees 5 tiles; a hit counts for 50 ticks and the member stands up about 35 after it.</summary>
        [Test]
        public void EnemyItHadHit_HasForgottenIt()
        {
            var content = Content();
            var rats = content.Enemies.Find(enemy => enemy.Key == "rat");
            rats.Stats.MoveSpeed = 10;
            rats.Stats.MaxHp = 1000;
            using var sim = NewSim(content);
            sim.EnableSystem<EnemyDecisionSystem>();
            var heroes = SendParty(sim, Field, "a", "b");
            MakeRaiser(sim, heroes[0]);
            sim.Teleport(heroes[0], new float2(1.5f, 12.5f));
            sim.Teleport(heroes[1], new float2(1.5f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            sim.RequestDamage(rat, 1, source: heroes[1]);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]), "precondition");

            Kill(sim, heroes[1]);
            RaiseUp(sim, heroes[0], heroes[1]);

            for (int tick = 0; tick < 10; tick++)
            {
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"{tick} ticks after it stood up");
                sim.Tick();
            }

            sim.RequestDamage(rat, 1, source: heroes[1]);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]), "hit after it stood up");
        }

        /// <summary>
        /// A stance that worked at the fall works at once with the mana of one drain (1% of 100 is one point, a drain half of
        /// one), though that is far below the share a sleeping one wakes at; with no mana it falls asleep.
        /// </summary>
        [TestCase(100, false)]
        [TestCase(50, true)]
        public void WorkingStance_WorksWithManaForOneDrain(int maxMana, bool isAsleep)
        {
            var content = new ReviveContent().Add(new ToggleContent().Create(), percent: 1);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxMana = maxMana;
            using var sim = NewSim(content);
            var (raiser, dead) = RaiserAndDead(sim, prepare: hero => SwitchStanceOn(sim, hero));

            RaiseUp(sim, raiser, dead);

            Assert.That((IsStanceAsleep(sim, dead), HasEffect(sim, dead, ToggleContent.BerserkerEffect)), Is.EqualTo((isAsleep, !isAsleep)));
        }

        /// <summary>A stance asleep at the fall is asleep when its character stands up, until the mana is back at 30%.</summary>
        [Test]
        public void SleepingStance_SleepsOn()
        {
            using var sim = NewSim(new ReviveContent().Add(new ToggleContent().Create(), percent: 10));
            var (raiser, dead) = RaiserAndDead(sim, prepare: hero => PutStanceToSleep(sim, hero));

            RaiseUp(sim, raiser, dead);

            Assert.That(ManaOf(sim, dead), Is.EqualTo(10));
            Assert.That((IsStanceAsleep(sim, dead), HasEffect(sim, dead, ToggleContent.BerserkerEffect)), Is.EqualTo((true, false)));
            sim.SetMana(dead, 30);
            sim.Tick();
            Assert.That((IsStanceAsleep(sim, dead), HasEffect(sim, dead, ToggleContent.BerserkerEffect)), Is.EqualTo((false, true)));
        }

        /// <summary>
        /// Raised with the very share a sleeping stance wakes at (30%), it wakes in the tick its character stands up; where the
        /// share is rounded down (28 of 95) it is just short of it, and the stance sleeps on.
        /// </summary>
        [TestCase(100, 30, false)]
        [TestCase(95, 28, true)]
        public void SleepingStance_RaisedWithTheWakeShare(int maxMana, int mana, bool isAsleep)
        {
            var content = new ReviveContent().Add(new ToggleContent().Create());
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxMana = maxMana;
            using var sim = NewSim(content);
            Assert.That(sim.GetSingleton<RegenRules>().ToggleWakePercent, Is.EqualTo(ReviveContent.Percent), "precondition");
            var (raiser, dead) = RaiserAndDead(sim, prepare: hero => PutStanceToSleep(sim, hero));

            RaiseUp(sim, raiser, dead);

            Assert.That(ManaOf(sim, dead), Is.EqualTo(mana));
            Assert.That((IsStanceAsleep(sim, dead), HasEffect(sim, dead, ToggleContent.BerserkerEffect)), Is.EqualTo((isAsleep, !isAsleep)));
        }

        /// <summary>Its levels differ in the revive percent alone, and that is a change worth a raise.</summary>
        [Test]
        public void HigherLevel_OnlyReviveChanges_Bakes()
        {
            using var blob = new ContentBlobBuilder().Build(Content());

            ref var skill = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId(Resurrection))];
            Assert.That((skill.Target, skill.Revives, skill.MaxLevel), Is.EqualTo((SkillTarget.FallenAlly, true, 3)));
            Assert.That((skill.AtLevel(1).RevivePercent, skill.AtLevel(2).RevivePercent, skill.AtLevel(3).RevivePercent), Is.EqualTo((30, 45, 60)));
            Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("battle_cry"))].Revives, Is.False);
        }

        [Test]
        public void Cooldowns_Kept()
        {
            using var sim = NewSim();
            var (raiser, dead) = RaiserAndDead(sim, prepare: hero =>
            {
                sim.OrderSkill(hero, "battle_cry", hero);
                sim.Tick();
            });
            uint ready = ReadyTick(sim, dead, "battle_cry");
            Assert.That(ready, Is.GreaterThan(sim.CurrentTick), "precondition: used");

            RaiseUp(sim, raiser, dead);

            Assert.That(ReadyTick(sim, dead, "battle_cry"), Is.EqualTo(ready));
        }

        [Test]
        public void DiesAgain_RejoinDelayAnew()
        {
            using var sim = NewSim();
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 40;
            sim.SetSingleton(config);
            var (raiser, dead) = RaiserAndDead(sim);
            RaiseUp(sim, raiser, dead);
            sim.Tick(10);

            Kill(sim, dead);
            uint fell = sim.CurrentTick;

            Assert.That(sim.EntityManager.GetComponentData<Fallen>(dead).Tick, Is.EqualTo(fell));
            AssertLies(sim, dead);
            sim.Rejoin(GroupOf(sim, dead));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "No fallen member is ready to rejoin yet." }), "over 40 ticks after its first fall");
            sim.Tick(38);
            sim.Rejoin(GroupOf(sim, dead));
            Assert.That((sim.RejectionReasons().Length, IsFallen(sim, dead)), Is.EqualTo((0, false)));
        }

        /// <summary>The rise is not saved: the member loads as dead, and its new body lies.</summary>
        [Test]
        public void SavedWhileRising_LoadsDead()
        {
            var serializer = new SaveSerializer();
            string json;
            using (var original = NewSim())
            {
                var (raiser, dying) = RaiserAndDead(original);
                original.Observe(GroupOf(original, raiser));
                StartRise(original, raiser, dying);
                json = serializer.Serialize(new SaveWriter().Write(original.World));
            }

            using var sim = new SimTestWorld(Content(), decisions: false, ticks: 1);
            var report = new SaveLoader().Load(sim.World, serializer.Deserialize(json));
            sim.Tick(RiseTicks + 3);

            Assert.That(report.Warnings, Is.Empty);
            AssertLies(sim, sim.FindCharacter("b"));
            sim.AssertNoBodyLeaks();
        }

        /// <summary>Two groups that fight on autobattle, each raising a dead member in the middle of it; compared every tick.</summary>
        [Test]
        public void SameSeed_SameResult()
        {
            var first = Fight(seed: 3, out int rises);
            Assert.That(rises, Is.EqualTo(2), "precondition: both were raised");
            Assert.That(Fight(seed: 3, out _), Is.EqualTo(first));
        }

        /// <summary>The hash after each tick, and how many members began to get up.</summary>
        private ulong[] Fight(uint seed, out int rises)
        {
            using var sim = new SimTestWorld(Content(), seed);
            sim.Tick();
            sim.ActiveCharacterLimit = 6;
            var hashes = new List<ulong>();
            var hasher = new SimStateHasher();
            var parties = new[] { SendParty(sim, Field, "a", "b", "c"), SendParty(sim, Field, "x", "y", "z") };
            foreach (var party in parties)
            {
                MakeRaiser(sim, party[0], 3);
                sim.AddModifier(party[0], StatType.MaxHp, 10000);
                sim.EntityManager.SetHealth(party[0], 10000);
            }

            sim.Tick(60);
            foreach (var party in parties)
            {
                Kill(sim, party[1]);
            }

            // The raisers' own decisions would take the order's place.
            sim.DisableSystem<CharacterDecisionSystem>();
            foreach (var party in parties)
            {
                sim.EntityManager.SetComponentEnabled<Swing>(party[0], false);
                sim.SetMana(party[0], 100);
                sim.EntityManager.SetComponentData(party[0], sim.EntityManager.GetComponentData<LocalTransform>(BodyOf(sim, party[1])));
                sim.OrderSkill(party[0], Resurrection, party[1]);
            }

            rises = 0;
            for (int tick = 0; tick < 200; tick++)
            {
                if (tick == Impact + 5)
                {
                    sim.EnableSystem<CharacterDecisionSystem>();
                }

                sim.Tick();
                rises += Rises(sim).Length;
                hashes.Add(hasher.Hash(sim));
            }

            return hashes.ToArray();
        }

        private ContentDefinitions Content(int percent = ReviveContent.Percent)
        {
            return new ReviveContent().Add(new TestContent().Create(), percent);
        }

        /// <summary>A world where nobody decides: only the tests' orders are carried out.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? Content(), decisions: false);
        }

        private Entity[] SendParty(SimTestWorld sim, string location, params string[] names)
        {
            var heroes = names.Select(name => sim.Hire(name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), location);
            return heroes;
        }

        /// <summary>
        /// "a", who can raise, beside the body of "b" in the arena, the two of them a group in which "a" comes first unless
        /// <paramref name="isDeadFirst"/>. <paramref name="prepare"/> gets "b" before it dies.
        /// </summary>
        private (Entity Raiser, Entity Dead) RaiserAndDead(SimTestWorld sim, bool isDeadFirst = false, Action<Entity>? prepare = null)
        {
            var heroes = SendParty(sim, Arena, isDeadFirst ? new[] { "b", "a" } : new[] { "a", "b" });
            var (raiser, dead) = isDeadFirst ? (heroes[1], heroes[0]) : (heroes[0], heroes[1]);
            MakeRaiser(sim, raiser);
            sim.Teleport(raiser, Beside);
            prepare?.Invoke(dead);
            KillAt(sim, dead, Grave);
            return (raiser, dead);
        }

        private void MakeRaiser(SimTestWorld sim, Entity hero, int level = 1)
        {
            sim.SetKnownLevel(hero, Resurrection, level);
            sim.Equip(hero, ReviveContent.Staff, MainHand);
        }

        private void KillAt(SimTestWorld sim, Entity hero, float2 place)
        {
            sim.Teleport(hero, place);
            Kill(sim, hero);
        }

        private void Kill(SimTestWorld sim, Entity hero)
        {
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(IsFallen(sim, hero), Is.True, "precondition: dead");
        }

        /// <summary>Starts the use in this tick; it lands Impact ticks later.</summary>
        private void Cast(SimTestWorld sim, Entity raiser, Entity dead)
        {
            sim.OrderSkill(raiser, Resurrection, dead);
            sim.Tick();
            Assert.That((ResultOf(sim, raiser), sim.EntityManager.IsComponentEnabled<Swing>(raiser)), Is.EqualTo((SkillUseResult.Used, true)), "precondition: it casts");
        }

        /// <summary>Casts and runs through the tick in which the member begins to get up.</summary>
        private void StartRise(SimTestWorld sim, Entity raiser, Entity dead)
        {
            Cast(sim, raiser, dead);
            sim.Tick(Impact + 1);
            Assert.That(sim.EntityManager.GetComponentData<FallenBody>(BodyOf(sim, dead)).RiseTick, Is.EqualTo(sim.CurrentTick + RiseTicks), "precondition: it gets up");
        }

        /// <summary>Casts and runs through the tick in which the member stands.</summary>
        private void RaiseUp(SimTestWorld sim, Entity raiser, Entity dead)
        {
            StartRise(sim, raiser, dead);
            sim.Tick(RiseTicks);
            AssertStands(sim, dead);
        }

        /// <summary>The skill ordered on this target doesn't start and costs nothing.</summary>
        private void AssertRefused(SimTestWorld sim, Entity raiser, Entity target, SkillUseResult reason)
        {
            int mana = ManaOf(sim, raiser);
            sim.OrderSkill(raiser, Resurrection, target);
            sim.Tick();
            Assert.That(ResultOf(sim, raiser), Is.EqualTo(reason));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(raiser), Is.False);
            Assert.That((ManaOf(sim, raiser), ReadyTick(sim, raiser, Resurrection)), Is.EqualTo((mana, 0u)));
        }

        private void AssertStands(SimTestWorld sim, Entity hero)
        {
            Assert.That((IsFallen(sim, hero), sim.EntityManager.HasComponent<Team>(hero)), Is.EqualTo((false, true)), "it stands");
            sim.AssertNoBodyLeaks();
        }

        private void AssertLies(SimTestWorld sim, Entity hero)
        {
            Assert.That((IsFallen(sim, hero), sim.EntityManager.HasComponent<Team>(hero)), Is.EqualTo((true, false)), "it lies dead");
            var body = sim.EntityManager.GetComponentData<FallenBody>(BodyOf(sim, hero));
            Assert.That((body.RiseTick, body.RisePercent), Is.EqualTo((0u, 0)), "and doesn't get up");
        }

        /// <summary>It came back through a Rejoin in this tick, whole and at the entry, and no rise follows.</summary>
        private void AssertArrivedOnce(SimTestWorld sim, Entity hero)
        {
            AssertStands(sim, hero);
            Assert.That(math.distance(sim.LocalPosition(hero), Entry), Is.LessThan(0.01f));
            sim.Tick(Impact + RiseTicks + 2);
            AssertStands(sim, hero);
            Assert.That(sim.Bodies(), Is.Empty);
            Assert.That(math.distance(sim.LocalPosition(hero), Entry), Is.LessThan(0.01f), "it stays there");
            Assert.That(HealthOf(sim, hero), Is.EqualTo(100));
        }

        private void SwitchStanceOn(SimTestWorld sim, Entity hero)
        {
            sim.SetKnownLevel(hero, Stance, 1);
            sim.PutOnBar(hero, 10, Stance);
            sim.SwitchToggle(hero, Stance, true);
            Assert.That(HasEffect(sim, hero, ToggleContent.BerserkerEffect), Is.True, "precondition: it works");
        }

        private void PutStanceToSleep(SimTestWorld sim, Entity hero)
        {
            SwitchStanceOn(sim, hero);
            sim.SetMana(hero, 0);
            sim.Tick(50);
            Assert.That(IsStanceAsleep(sim, hero), Is.True, "precondition: no mana for a drain");
        }

        /// <summary>The group's leader as this tick left it, by the rule the decisions ask (GroupLeaders).</summary>
        private Entity LeaderOf(SimTestWorld sim, Entity group)
        {
            var entities = sim.EntityManager;
            var living = new LivingUnits(sim.GetLookup<Team>(), sim.GetLookup<Dead>(), entities);
            using var groups = new NativeArray<Entity>(new[] { group }, Allocator.Temp);
            var leaders = new GroupLeaders(1, Allocator.Temp);
            leaders.Fill(sim.GetLocation(Arena), IndexOf(sim, Arena), groups, sim.GetLookup<Group>(), sim.GetBufferLookup<GroupMemberEntry>(), living, sim.GetLookup<Rejoining>());
            var leader = leaders.LeaderOf(group);
            leaders.Dispose();
            return leader;
        }

        private bool IsStanceAsleep(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetBuffer<ActiveToggle>(hero, true)[0].IsAsleep;
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effect)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit, true).AsNativeArray().ToArray().Any(active => active.EffectId == new ContentId(effect));
        }

        private Entity[] Living(SimTestWorld sim, Entity[] heroes)
        {
            return heroes.Where(hero => sim.EntityManager.HasComponent<Team>(hero)).ToArray();
        }

        private RiseEvent[] Rises(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RiseEvent>(), ComponentType.ReadOnly<SimEvent>());
            using var events = query.ToComponentDataArray<RiseEvent>(Allocator.Temp);
            return events.ToArray();
        }

        private bool IsFallen(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.IsComponentEnabled<Fallen>(hero);
        }

        private Entity BodyOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Fallen>(hero).Body;
        }

        private Entity GroupOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }

        private int ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit).Current;
        }

        private SkillUseResult ResultOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        /// <summary>The tick the skill is ready again in; 0 when it was never used.</summary>
        private uint ReadyTick(SimTestWorld sim, Entity unit, string skill)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(unit, true).AsNativeArray().ToArray().FirstOrDefault(cooldown => cooldown.SkillId == new ContentId(skill)).ReadyTick;
        }

        private int IndexOf(SimTestWorld sim, string location)
        {
            return sim.EntityManager.GetComponentData<Location>(sim.GetLocation(location)).Index;
        }
    }
}
