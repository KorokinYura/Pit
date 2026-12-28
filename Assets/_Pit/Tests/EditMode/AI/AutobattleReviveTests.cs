#nullable enable
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// Raising dead members on autobattle (Plan 06 M7 Task 4), with the looped resurrection (range 5, 20 ticks to land) or a
    /// looped scroll (range 2, at once). The heroes stand in the arena (10 x 10, entry (1.5, 1.5)) with empty skill bars the
    /// tests fill, nobody decides before Decide, and enemies never do. Bodies are 0.3 in radius; ranges count from the edge.
    /// </summary>
    public sealed class AutobattleReviveTests
    {
        private const string Arena = "arena";
        private const string Field = "field";
        private const string Resurrection = ReviveContent.Resurrection;
        private const string Scroll = ReviveContent.Scroll;
        private const string ReadScroll = ReviveContent.ReadScroll;
        private const int MainHand = 0;
        private const int FullMana = 100;
        private const float LongReach = 7f;
        /// <summary>From the start of the swing through the tick the member stands in.</summary>
        private const int UntilStands = ReviveContent.ImpactTicks + 1 + 10;
        private static readonly float2 Beside = new float2(3.5f, 4.5f);
        /// <summary>1.7 from the edge of who stands at <see cref="Beside"/>.</summary>
        private static readonly float2 Grave = new float2(5.5f, 4.5f);
        /// <summary>9.6 from the edge of who stands at the entry.</summary>
        private static readonly float2 FarGrave = new float2(8.5f, 8.5f);
        private static readonly float2 Entry = new float2(1.5f, 1.5f);
        /// <summary>2.4 from the edge of who stands at the entry: near, and out of the basic attack's reach.</summary>
        private static readonly float2 NearEntry = new float2(1.5f, 4.5f);

        [Test]
        public void Autobattle_BodyInRange_RaisedInFight()
        {
            using var sim = NewSim();
            var (raiser, dead) = LoopedRaiserAndDead(sim, Beside, Grave);
            // Within the reach of the basic attack.
            sim.SpawnEnemy("rat", Arena, new float2(3.5f, 5.3f));

            Decide(sim);

            AssertRaisingNow(sim, raiser, dead);
            sim.Tick(UntilStands);
            Assert.That(IsFallen(sim, dead), Is.False, "it stands");
        }

        /// <summary>The group's order counts, the leader's place first: not the nearest body, not the lowest id.</summary>
        [Test]
        public void Autobattle_GroupOrder_LeaderFirst()
        {
            using var sim = NewSim();
            var second = Hero(sim, "second");
            var raiser = Hero(sim, "raiser");
            var leader = Hero(sim, "leader");
            sim.SendGroup(sim.CreateGroup(leader, raiser, second), Arena);
            LoopResurrection(sim, raiser);
            sim.Teleport(raiser, Beside);
            KillAt(sim, second, new float2(4.5f, 4.5f));
            KillAt(sim, leader, new float2(6.5f, 4.5f));

            Decide(sim);

            AssertRaisingNow(sim, raiser, leader);
        }

        /// <summary>
        /// Two raisers decide in the same tick, and again while the first one swings: one use, one spent mana. The leader
        /// raises, whichever of the two has the lower id.
        /// </summary>
        [Test]
        public void Autobattle_TwoHealers_OneBody_OnlyOneCasts([Values] bool isLeaderHiredSecond)
        {
            using var sim = NewSim();
            var hired = new[] { Hero(sim, "a"), Hero(sim, "b") };
            var dead = Hero(sim, "dead");
            var (first, other) = isLeaderHiredSecond ? (hired[1], hired[0]) : (hired[0], hired[1]);
            sim.SendGroup(sim.CreateGroup(first, other, dead), Arena);
            LoopResurrection(sim, first);
            LoopResurrection(sim, other);
            sim.Teleport(first, Beside);
            sim.Teleport(other, new float2(5.5f, 6.5f));
            KillAt(sim, dead, Grave);

            Decide(sim);

            AssertRaisingNow(sim, first, dead);
            Assert.That(IsSwinging(sim, other), Is.False, "in the same tick");
            for (int tick = 0; tick < UntilStands; tick++)
            {
                sim.Tick();
                Assert.That(IsSwinging(sim, other), Is.False, $"tick {tick}");
            }

            Assert.That(IsFallen(sim, dead), Is.False, "it stands");
            Assert.That(ReadyTick(sim, other, Resurrection), Is.Zero, "never used");
            Assert.That((ManaOf(sim, first), ManaOf(sim, other)), Is.EqualTo((FullMana - ReviveContent.ManaCost, FullMana)));
        }

        [Test]
        public void Autobattle_TwoHealers_TwoBodies_OneEach()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Arena, "a", "b", "c", "d");
            LoopResurrection(sim, heroes[0]);
            LoopResurrection(sim, heroes[1]);
            sim.Teleport(heroes[0], Beside);
            sim.Teleport(heroes[1], new float2(5.5f, 6.5f));
            KillAt(sim, heroes[2], Grave);
            KillAt(sim, heroes[3], new float2(4.5f, 5.5f));

            Decide(sim);

            AssertRaisingNow(sim, heroes[0], heroes[2]);
            AssertRaisingNow(sim, heroes[1], heroes[3]);
        }

        /// <summary>In spread mode nobody follows the leader, so a step of the far one could only be toward the body.</summary>
        [Test]
        public void Autobattle_FarBodyBeingRaised_NobodyElseWalks()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Arena, "near", "far", "dead");
            var (near, far, dead) = (heroes[0], heroes[1], heroes[2]);
            sim.SetGroupTargetMode(GroupOf(sim, near), GroupTargetMode.Spread);
            LoopResurrection(sim, near);
            LoopResurrection(sim, far);
            sim.Teleport(near, new float2(8.5f, 6.5f));
            KillAt(sim, dead, FarGrave);

            Decide(sim);

            AssertRaisingNow(sim, near, dead);
            Assert.That(IsWalking(sim, far), Is.False, "in the same tick");
            for (int tick = 0; tick < UntilStands; tick++)
            {
                sim.Tick();
                Assert.That(IsWalking(sim, far), Is.False, $"tick {tick}");
            }

            Assert.That(IsFallen(sim, dead), Is.False, "it stands");
        }

        [Test]
        public void Autobattle_FarBody_NoEnemyNear_WalksAndRaises()
        {
            using var sim = NewSim();
            var (raiser, dead) = LoopedRaiserAndDead(sim, new float2(1.5f, 1.5f), FarGrave);

            Decide(sim);
            Assert.That(math.distance(MoveTarget(sim, raiser), PlaceOf(sim, dead)), Is.LessThan(0.001f), "it walks to the body");
            TickUntilSwinging(sim, raiser);

            AssertRaisingNow(sim, raiser, dead);
            float distance = math.distance(sim.LocalPosition(raiser), FarGrave) - 0.3f;
            Assert.That(distance, Is.InRange(ReviveContent.Range - 0.5f, ReviveContent.Range), "it stopped within the range, no nearer than it must");
            sim.Tick(UntilStands);
            Assert.That(IsFallen(sim, dead), Is.False, "it stands");
        }

        /// <summary>The walk to a body stops at the range of the level the raiser knows the skill at: 5 at the first, 7 at the second.</summary>
        [Test]
        public void Autobattle_FarBody_WalkStopsAtRangeOfKnownLevel([Values] bool isRaised)
        {
            using var sim = NewSim(LongReachContent());
            var (raiser, dead) = LoopedRaiserAndDead(sim, new float2(1.5f, 1.5f), FarGrave);
            sim.SetKnownLevel(raiser, Resurrection, isRaised ? 2 : 1);
            float range = isRaised ? LongReach : ReviveContent.Range;

            Decide(sim);
            Assert.That(math.distance(MoveTarget(sim, raiser), PlaceOf(sim, dead)), Is.LessThan(0.001f), "it walks to the body");
            Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(raiser).StopDistance, Is.EqualTo(range));
            TickUntilSwinging(sim, raiser);

            AssertRaisingNow(sim, raiser, dead);
            Assert.That(math.distance(sim.LocalPosition(raiser), FarGrave) - 0.3f, Is.InRange(range - 0.5f, range), "it stopped within the range, no nearer than it must");
        }

        /// <summary>A body between the ranges of the two levels is raised from where a raiser of the second stands; one of the first walks to it.</summary>
        [Test]
        public void Autobattle_BodyBetweenRangesOfLevels_RaisedAtRaisedLevelOnly([Values] bool isRaised)
        {
            using var sim = NewSim(LongReachContent());
            // Edge distance 5.7.
            var (raiser, dead) = LoopedRaiserAndDead(sim, new float2(1.5f, 4.5f), new float2(7.5f, 4.5f));
            sim.SetKnownLevel(raiser, Resurrection, isRaised ? 2 : 1);

            Decide(sim);

            Assert.That((IsSwinging(sim, raiser), IsWalking(sim, raiser)), Is.EqualTo((isRaised, !isRaised)));
            if (isRaised)
            {
                AssertRaisingNow(sim, raiser, dead);
            }
        }

        /// <summary>By the skill and by the scroll; nothing lies on the ground. Angry is a passive one that has a target.</summary>
        [Test]
        public void Autobattle_FarBody_AggressiveOrAngryNear_Fights([Values] bool isAngry, [Values] bool isScroll)
        {
            using var sim = NewSim(TemperedContent(isAngry ? Temperament.Passive : Temperament.Aggressive));
            var (raiser, _) = isScroll ? LoopedReaderAndDead(sim, Entry, FarGrave, scrolls: 1) : LoopedRaiserAndDead(sim, Entry, FarGrave);
            var rat = sim.SpawnEnemy("rat", Arena, NearEntry);
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = isAngry ? raiser : Entity.Null });

            Decide(sim);

            Assert.That(MoveTarget(sim, raiser), Is.EqualTo(PositionOf(sim, rat)));
        }

        /// <summary>As with loot (Yura, 2026-12-28), and with nothing on the ground.</summary>
        [Test]
        public void Autobattle_FarBody_CalmPassiveNear_WalksAndRaises([Values] bool isScroll)
        {
            using var sim = NewSim(TemperedContent(Temperament.Passive));
            var (raiser, dead) = isScroll ? LoopedReaderAndDead(sim, Entry, FarGrave, scrolls: 1) : LoopedRaiserAndDead(sim, Entry, FarGrave);
            sim.SpawnEnemy("rat", Arena, NearEntry);

            Decide(sim);
            Assert.That(math.distance(MoveTarget(sim, raiser), PlaceOf(sim, dead)), Is.LessThan(0.001f), "it walks to the body");
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.Zero, "precondition: no loot");
            for (int tick = 0; tick < 100 && IsFallen(sim, dead); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsFallen(sim, dead), Is.False, "it stands");
        }

        /// <summary>One calm rat and one that is angry with the raiser, the nearer of them either: the angry one counts.</summary>
        [Test]
        public void Autobattle_FarBody_CalmAndAngryNear_Fights([Values] bool isAngryNearer)
        {
            using var sim = NewSim(TemperedContent(Temperament.Passive));
            var (raiser, dead) = LoopedRaiserAndDead(sim, Entry, FarGrave);
            var nearer = sim.SpawnEnemy("rat", Arena, NearEntry);
            var farther = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.EntityManager.SetComponentData(isAngryNearer ? nearer : farther, new EnemyTarget { Value = raiser });

            Decide(sim);

            Assert.That(math.distance(MoveTarget(sim, raiser), PlaceOf(sim, dead)), Is.GreaterThan(1f), "not to the body");
        }

        /// <summary>
        /// A calm rat in a one-cell way with a bend, the only one to the body: it can't be pushed out of it, so the raiser, once it gets no
        /// farther, fights it as if there were no body, and then raises.
        /// </summary>
        [Test]
        public void Autobattle_FarBody_CalmPassiveBlocksTheOnlyWay_FoughtThenRaised()
        {
            var content = TemperedContent(Temperament.Passive);
            var walls = content.Locations.Find(location => location.Key == Arena).BlockedCells;
            // The way: (5, 5), (6, 5), (6, 6), (6, 7), (7, 7).
            for (int y = 0; y < 10; y++)
            {
                walls.AddRange(new[] { new int2(5, y), new int2(6, y), new int2(7, y) });
            }

            walls.RemoveAll(cell => (cell.y == 5 && cell.x <= 6) || (cell.x == 6 && (cell.y == 6 || cell.y == 7)) || (cell.y == 7 && cell.x == 7));
            using var sim = NewSim(content);
            var (_, dead) = LoopedReaderAndDead(sim, new float2(1.5f, 5.5f), new float2(8.5f, 5.5f), scrolls: 1);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 5.5f));

            // It goes back to its place whenever it can.
            sim.EnableSystem<EnemyDecisionSystem>();
            Decide(sim);
            sim.Tick(15);
            Assert.That(HealthOf(sim, rat), Is.EqualTo(30), "spared while the walk gets on");
            for (int tick = 0; tick < 300 && IsFallen(sim, dead); tick++)
            {
                sim.Tick();
            }

            Assert.That(IsFallen(sim, dead), Is.False, "it stands");
        }

        /// <summary>
        /// An ally that nothing shoves aside fills the only way to the body, and the calm rat stands out of reach on the raiser's side: the
        /// raiser goes for it for good, instead of a step to it and back again and again.
        /// </summary>
        [Test]
        public void Autobattle_FarBody_AllyBlocksTheOnlyWay_CalmPassiveOutOfReach_Hit()
        {
            using var sim = NewSim(DoorwayContent());
            var (raiser, _, _) = RaiserAllyInDoorwayAndDead(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 1.5f));

            Decide(sim);
            int searches = 0;
            for (int tick = 0; tick < 100 && HealthOf(sim, rat) == 30; tick++)
            {
                sim.Tick();
                searches += sim.EntityManager.GetComponentData<PathState>(raiser).SearchTick == sim.CurrentTick ? 1 : 0;
            }

            Assert.That(HealthOf(sim, rat), Is.LessThan(30));
            Assert.That(searches, Is.LessThanOrEqualTo(6), "two or three before the doorway, one to the rat, and the rat may be shoved");
        }

        /// <summary>An ally in the way that steps aside after the first check that found no progress is no reason to wake a calm rat within reach.</summary>
        [Test]
        public void Autobattle_FarBody_AllyInTheWayForOneCheck_CalmPassiveSpared()
        {
            using var sim = NewSim(DoorwayContent());
            var (raiser, ally, dead) = RaiserAllyInDoorwayAndDead(sim);
            // Beside the place the ally holds the raiser up at.
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4.6f, 4.75f));
            Decide(sim);
            uint firstSearch = sim.EntityManager.GetComponentData<PathState>(raiser).SearchTick;
            for (int tick = 0; tick < 60 && sim.EntityManager.GetComponentData<PathState>(raiser).SearchTick == firstSearch; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.LocalPosition(raiser).x, Is.GreaterThan(4.5f), "precondition: a check failed before the doorway");
            sim.Teleport(ally, new float2(1.5f, 8.5f));
            for (int tick = 0; tick < 100 && sim.CountOf(raiser, Scroll) == 1; tick++)
            {
                sim.Tick();
                Assert.That(HealthOf(sim, rat), Is.EqualTo(30), $"tick {tick}");
            }

            sim.Tick(UntilStands);
            Assert.That(IsFallen(sim, dead), Is.False, "it stands");
        }

        /// <summary>On its way to a body a character saves its mana: a calm target, beyond LootSafeRadius or near, is no reason to buff.</summary>
        [Test]
        public void Autobattle_FarBody_CalmPassive_NoBuffThatCostsMana([Values] bool hasBody, [Values] bool isNear)
        {
            const string Buff = "battle_cry";
            var content = TemperedContent(Temperament.Passive);
            content.Skills.Find(skill => skill.Key == Buff).ManaCost = 10;
            using var sim = NewSim(content);
            var (raiser, _) = LoopedReaderAndDead(sim, Entry, FarGrave, scrolls: hasBody ? 1 : 0);
            sim.SetKnownLevel(raiser, Buff, 1);
            sim.PutOnBar(raiser, 1, Buff, isLooped: true);
            // Edge distance 3.4 or 6.4.
            sim.SpawnEnemy("rat", Arena, new float2(isNear ? 5.5f : 8.5f, 1.5f));

            int mana = ManaOf(sim, raiser);
            Decide(sim);

            Assert.That(ManaOf(sim, raiser), Is.EqualTo(hasBody ? mana : mana - 10));
        }

        [Test]
        public void Autobattle_FarBody_BeyondSearchRadius_NotWalkedTo()
        {
            using var sim = NewSim();
            var (raiser, _) = LoopedRaiserAndDead(sim, new float2(1.5f, 1.5f), FarGrave);
            sim.SetSearchRadius(raiser, 9f);

            Decide(sim);

            Assert.That(IsWalking(sim, raiser), Is.False);
        }

        /// <summary>A wall across the field between the hero and the body: it goes for the rat on its side instead.</summary>
        [Test]
        public void Autobattle_BodyUnreachable_FightsOn()
        {
            var content = new TestContent().AddFieldWall(Content());
            content.Locations.Find(location => location.Key == Field).SpawnZones.Clear();
            using var sim = NewSim(content);
            var heroes = Send(sim, Field, "a", "dead");
            LoopResurrection(sim, heroes[0]);
            KillAt(sim, heroes[1], new float2(12.5f, 1.5f));
            // Beyond LootSafeRadius, so the enemy itself keeps nobody from walking to a body.
            var rat = sim.SpawnEnemy("rat", Field, new float2(1.5f, 12.5f));

            Decide(sim);

            Assert.That(MoveTarget(sim, heroes[0]), Is.EqualTo(PositionOf(sim, rat)));
        }

        /// <summary>A body it can't walk to is no reason to spare a calm rat: nobody stands idle beside one.</summary>
        [Test]
        public void Autobattle_WalkToBodyFails_CalmPassiveNear_Fights()
        {
            using var sim = NewSim(TemperedContent(Temperament.Passive));
            var (raiser, _) = LoopedRaiserAndDead(sim, Entry, FarGrave);
            var rat = sim.SpawnEnemy("rat", Arena, NearEntry);
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            Decide(sim);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(raiser).PathFailed, Is.True, "precondition: the walk failed");
            sim.SetSearchBudget(budget);

            sim.Tick();
            Assert.That(MoveTarget(sim, raiser), Is.EqualTo(PositionOf(sim, rat)));
            sim.Tick(30);

            Assert.That(!sim.EntityManager.Exists(rat) || HealthOf(sim, rat) < 30, Is.True, "it was hit");
        }

        /// <summary>
        /// The path search to a body in the same region may still fail (its budget): the body waits UnreachableRetryTicks as an
        /// unreachable enemy does, and the hero goes on with the rest instead of standing.
        /// </summary>
        [Test]
        public void Autobattle_WalkToBodyFails_FightsOn()
        {
            using var sim = NewSim();
            var (raiser, dead) = LoopedRaiserAndDead(sim, new float2(1.5f, 1.5f), FarGrave);
            // Edge distance 6.4, beyond LootSafeRadius (5).
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            Decide(sim);
            var path = sim.EntityManager.GetComponentData<PathState>(raiser);
            Assert.That(path.PathFailed, Is.True, "precondition: the walk failed");
            Assert.That(math.distance(path.PlannedTarget, PlaceOf(sim, dead)), Is.LessThan(0.001f), "precondition: it walked to the body");
            sim.SetSearchBudget(budget);

            sim.Tick();

            var dropped = sim.EntityManager.GetComponentData<DroppedTarget>(raiser).Entries;
            Assert.That((dropped.Length, dropped[0].Target), Is.EqualTo((1, dead)));
            Assert.That(MoveTarget(sim, raiser), Is.EqualTo(PositionOf(sim, rat)));
        }

        /// <summary>
        /// Two bodies 0.3 apart, both within RetargetDistance of either failed search's goal: each failure drops the one it
        /// searched for, so the second drops the second body and not the group's first again.
        /// </summary>
        [Test]
        public void Autobattle_WalkToBodyFails_DropsTheNearestOnly()
        {
            using var sim = NewSim();
            var (raiser, first, second) = LoopedRaiserAndTwoDead(sim, FarGrave, FarGrave - new float2(0f, 0.3f));
            Assert.That(sim.GetSingleton<MovementRules>().RetargetDistance, Is.GreaterThan(0.3f), "precondition");
            sim.SetSearchBudget(1);
            Decide(sim);
            var failed = sim.EntityManager.GetComponentData<PathState>(raiser);
            Assert.That(failed.PathFailed, Is.True, "precondition: the walk failed");

            sim.Tick();

            var dropped = sim.EntityManager.GetComponentData<DroppedTarget>(raiser).Entries;
            Assert.That((dropped.Length, dropped[0].Target), Is.EqualTo((1, first)));
            // The intent itself: this near the failed goal, movement gives the walk up in the same tick until RepathTick.
            var target = sim.EntityManager.GetComponentData<MoveIntent>(raiser).TargetPosition;
            Assert.That(math.distance(target, PlaceOf(sim, second)), Is.LessThan(0.001f), "it means to walk to the other one");
            while (sim.CurrentTick < failed.RepathTick)
            {
                sim.Tick();
            }

            var failedAgain = sim.EntityManager.GetComponentData<PathState>(raiser);
            Assert.That((failedAgain.PathFailed, failedAgain.SearchTick), Is.EqualTo((true, sim.CurrentTick)), "precondition: that walk failed too");
            sim.Tick();

            dropped = sim.EntityManager.GetComponentData<DroppedTarget>(raiser).Entries;
            Assert.That((dropped.Length, dropped[0].Target, dropped[1].Target), Is.EqualTo((2, first, second)));
        }

        /// <summary>
        /// A drop that pushes out an entry still waiting begins the hold (DroppedTarget.HoldTick) in the same decision: no walk
        /// to the next body before it ends.
        /// </summary>
        [Test]
        public void Autobattle_WalkToBodyFails_DroppedFull_HoldsAtOnce()
        {
            using var sim = NewSim();
            var (raiser, _, second) = LoopedRaiserAndTwoDead(sim, FarGrave, new float2(8.5f, 4.5f));
            var full = new DroppedTarget();
            for (int i = 0; i < DroppedTarget.Capacity; i++)
            {
                // Waiting entries that name nobody it could walk to.
                full.Entries.Add(new DroppedEntry { Target = raiser, RetryTick = sim.CurrentTick + 1000 });
            }

            sim.EntityManager.SetComponentData(raiser, full);
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            Decide(sim);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(raiser).PathFailed, Is.True, "precondition: the walk failed");
            sim.SetSearchBudget(budget);

            sim.Tick();

            uint holdTick = sim.EntityManager.GetComponentData<DroppedTarget>(raiser).HoldTick;
            Assert.That(holdTick, Is.GreaterThan(sim.CurrentTick), "precondition: the drop began the hold");
            while (sim.CurrentTick < holdTick)
            {
                Assert.That(IsWalking(sim, raiser), Is.False, $"tick {sim.CurrentTick}, held until {holdTick}");
                sim.Tick();
            }

            Assert.That(math.distance(MoveTarget(sim, raiser), PlaceOf(sim, second)), Is.LessThan(0.001f), "then it walks to the other one");
        }

        /// <summary>A dropped body is only not walked to: in range it is raised, its wait still running.</summary>
        [Test]
        public void Autobattle_DroppedBodyInRange_StillRaised()
        {
            using var sim = NewSim();
            var (raiser, dead) = LoopedRaiserAndDead(sim, Beside, Grave);
            var dropped = new DroppedTarget();
            dropped.Entries.Add(new DroppedEntry { Target = dead, RetryTick = sim.CurrentTick + 1000 });
            sim.EntityManager.SetComponentData(raiser, dropped);

            Decide(sim);

            AssertRaisingNow(sim, raiser, dead);
        }

        /// <summary>A member under manual control raises the body by hand: the one on autobattle leaves it alone.</summary>
        [Test]
        public void Autobattle_BodyRaisedByHand_LeftAlone()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Arena, "manual", "auto", "dead");
            var (manual, auto, dead) = (heroes[0], heroes[1], heroes[2]);
            LoopResurrection(sim, manual);
            sim.PutOnBar(manual, 0, Resurrection);
            LoopResurrection(sim, auto);
            sim.SetControlMode(manual, ControlMode.Manual);
            sim.Observe(GroupOf(sim, manual));
            sim.Teleport(manual, Beside);
            sim.Teleport(auto, new float2(5.5f, 6.5f));
            KillAt(sim, dead, Grave);

            sim.Queue(new UseSkillBarSlotRequest { Character = manual, Slot = 0, SkillId = new ContentId(Resurrection), Aim = new SkillAim { Kind = AimKind.Unit, Unit = dead } });
            Decide(sim);

            AssertRaisingNow(sim, manual, dead);
            for (int tick = 0; tick < UntilStands; tick++)
            {
                Assert.That(IsSwinging(sim, auto), Is.False, $"tick {tick}");
                sim.Tick();
            }

            Assert.That((IsFallen(sim, dead), ReadyTick(sim, auto, Resurrection)), Is.EqualTo((false, 0u)), "it stands, and the other never cast");
        }

        /// <summary>Nobody walks to a body it could do nothing with: the skill cools down, or the mana is short.</summary>
        [Test]
        public void Autobattle_SkillCoolingDown_DoesNotWalk([Values] bool isManaShort)
        {
            using var sim = NewSim();
            var (raiser, _) = LoopedRaiserAndDead(sim, new float2(1.5f, 1.5f), FarGrave);
            if (isManaShort)
            {
                sim.SetMana(raiser, 0);
            }
            else
            {
                new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(raiser)).SetReadyTick(new ContentId(Resurrection), sim.CurrentTick + 100);
            }

            AssertDoesNothing(sim, raiser);
        }

        [Test]
        public void Autobattle_NotLooped_NotUsed([Values] bool isBodyFar)
        {
            using var sim = NewSim();
            var (raiser, _) = LoopedRaiserAndDead(sim, isBodyFar ? new float2(1.5f, 1.5f) : Beside, isBodyFar ? FarGrave : Grave);
            sim.PutOnBar(raiser, 0, Resurrection);

            AssertDoesNothing(sim, raiser);
        }

        [Test]
        public void Autobattle_NoScrollLeft_SlotSkipped()
        {
            using var sim = NewSim();
            var (reader, dead) = LoopedReaderAndDead(sim, Beside, Grave, scrolls: 0);
            sim.PutOnBar(reader, 1, "drink_rage", isLooped: true);

            Decide(sim);

            Assert.That(SwingOf(sim, reader).SkillId, Is.EqualTo(new ContentId("drink_rage")), "the next slot");
            sim.Teleport(reader, new float2(1.5f, 1.5f));
            sim.Tick(3);
            Assert.That((IsWalking(sim, reader), IsFallen(sim, dead)), Is.EqualTo((false, true)), "nor does it walk to the body");
        }

        /// <summary>A warrior without the skill or a staff: the body gets up from the next tick on, with 30%, for one scroll.</summary>
        [Test]
        public void Scroll_AnyClass_RaisesAtOnce_OneUsedUp()
        {
            using var sim = NewSim();
            var (reader, dead) = LoopedReaderAndDead(sim, Beside, Grave, scrolls: 3);

            Decide(sim);
            sim.Tick();

            var body = sim.EntityManager.GetComponentData<FallenBody>(BodyOf(sim, dead));
            Assert.That((body.IsRising, body.RisePercent), Is.EqualTo((true, ReviveContent.Percent)));
            sim.Tick(10);
            Assert.That((IsFallen(sim, dead), HealthOf(sim, dead), ManaOf(sim, dead)), Is.EqualTo((false, 30, 30)));
            Assert.That((sim.CountOf(reader, Scroll), ManaOf(sim, reader)), Is.EqualTo((2, FullMana)));
        }

        /// <summary>The scroll's range is 2: a farther body is walked to and raised from there.</summary>
        [Test]
        public void Scroll_FarBody_WalksAndRaises()
        {
            using var sim = NewSim();
            var (reader, dead) = LoopedReaderAndDead(sim, new float2(1.5f, 1.5f), FarGrave, scrolls: 1);

            sim.EnableSystem<CharacterDecisionSystem>();
            sim.Tick(60);

            Assert.That((IsFallen(sim, dead), sim.CountOf(reader, Scroll)), Is.EqualTo((false, 0)));
        }

        /// <summary>The scroll waits 600 ticks of its own, beside the skill's cooldown.</summary>
        [Test]
        public void Scroll_OwnCooldown()
        {
            using var sim = NewSim();
            var heroes = Send(sim, Arena, "a", "b", "c");
            var reader = heroes[0];
            LoopScroll(sim, reader, 2);
            new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(reader)).SetReadyTick(new ContentId(Resurrection), sim.CurrentTick + 1000);
            sim.Teleport(reader, Beside);
            KillAt(sim, heroes[1], Grave);
            KillAt(sim, heroes[2], new float2(4.5f, 5.5f));

            Decide(sim);
            uint used = sim.CurrentTick;

            Assert.That((SwingOf(sim, reader).SkillId, SwingOf(sim, reader).Target), Is.EqualTo((new ContentId(ReadScroll), heroes[1])));
            Assert.That(ReadyTick(sim, reader, ReadScroll), Is.EqualTo(used + 600));
            sim.Tick(20);
            Assert.That((IsFallen(sim, heroes[2]), sim.CountOf(reader, Scroll)), Is.EqualTo((true, 1)), "the second one waits for it");
        }

        [Test]
        public void Autobattle_FarBody_BeforeLoot()
        {
            using var sim = NewSim();
            var (raiser, dead) = LoopedRaiserAndDead(sim, new float2(1.5f, 1.5f), FarGrave);
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 3.5f));

            Decide(sim);

            Assert.That(math.distance(MoveTarget(sim, raiser), PlaceOf(sim, dead)), Is.LessThan(0.001f));
        }

        private ContentDefinitions Content()
        {
            return new ReviveContent().Add(new TestContent().Create());
        }

        /// <summary>The same with rats of this temperament.</summary>
        private ContentDefinitions TemperedContent(Temperament temperament)
        {
            var content = Content();
            content.Enemies.Find(enemy => enemy.Key == "rat").Temperament = temperament;
            return content;
        }

        /// <summary>Calm passive rats, and a wall across the arena at x = 5 with one doorway at y = 5.</summary>
        private ContentDefinitions DoorwayContent()
        {
            var content = TemperedContent(Temperament.Passive);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 10).Where(y => y != 5).Select(y => new int2(5, y)));
            return content;
        }

        /// <summary>One with a looped scroll, one in the doorway that stands there for good, and a dead one behind it.</summary>
        private (Entity Raiser, Entity Ally, Entity Dead) RaiserAllyInDoorwayAndDead(SimTestWorld sim)
        {
            var heroes = Send(sim, Arena, "a", "ally", "dead");
            LoopScroll(sim, heroes[0], 1);
            sim.Teleport(heroes[0], new float2(3.5f, 5.5f));
            sim.StandForGood(heroes[1], new float2(5.5f, 5.5f));
            KillAt(sim, heroes[2], new float2(8.5f, 5.5f));
            return (heroes[0], heroes[1], heroes[2]);
        }

        /// <summary>The same with a second level of the resurrection that reaches <see cref="LongReach"/>.</summary>
        private ContentDefinitions LongReachContent()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == Resurrection).Raises[0].Range = LongReach;
            return content;
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? Content(), decisions: false);
        }

        /// <summary>A warrior with nothing on its skill bar.</summary>
        private Entity Hero(SimTestWorld sim, string name)
        {
            var hero = sim.Hire(name, "warrior");
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                bar[slot] = default;
            }

            return hero;
        }

        private Entity[] Send(SimTestWorld sim, string location, params string[] names)
        {
            var heroes = names.Select(name => Hero(sim, name)).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), location);
            return heroes;
        }

        private (Entity Raiser, Entity Dead) LoopedRaiserAndDead(SimTestWorld sim, float2 raiserPlace, float2 grave)
        {
            var heroes = Send(sim, Arena, "a", "dead");
            LoopResurrection(sim, heroes[0]);
            sim.Teleport(heroes[0], raiserPlace);
            KillAt(sim, heroes[1], grave);
            return (heroes[0], heroes[1]);
        }

        /// <summary>The raiser at the entry and two bodies, the first of them first in the group's order.</summary>
        private (Entity Raiser, Entity First, Entity Second) LoopedRaiserAndTwoDead(SimTestWorld sim, float2 firstGrave, float2 secondGrave)
        {
            var heroes = Send(sim, Arena, "a", "first", "second");
            LoopResurrection(sim, heroes[0]);
            sim.Teleport(heroes[0], new float2(1.5f, 1.5f));
            KillAt(sim, heroes[1], firstGrave);
            KillAt(sim, heroes[2], secondGrave);
            return (heroes[0], heroes[1], heroes[2]);
        }

        private (Entity Reader, Entity Dead) LoopedReaderAndDead(SimTestWorld sim, float2 readerPlace, float2 grave, int scrolls)
        {
            var heroes = Send(sim, Arena, "a", "dead");
            LoopScroll(sim, heroes[0], scrolls);
            sim.Teleport(heroes[0], readerPlace);
            KillAt(sim, heroes[1], grave);
            return (heroes[0], heroes[1]);
        }

        private void LoopResurrection(SimTestWorld sim, Entity hero)
        {
            sim.SetKnownLevel(hero, Resurrection, 1);
            sim.Equip(hero, ReviveContent.Staff, MainHand);
            sim.PutOnBar(hero, 0, Resurrection, isLooped: true);
        }

        private void LoopScroll(SimTestWorld sim, Entity hero, int count)
        {
            if (count > 0)
            {
                sim.Give(hero, Scroll, count);
            }

            sim.PutOnBar(hero, 0, itemKey: Scroll, isLooped: true);
        }

        private void KillAt(SimTestWorld sim, Entity hero, float2 place)
        {
            sim.Teleport(hero, place);
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(IsFallen(sim, hero), Is.True, "precondition: dead");
        }

        /// <summary>The first tick the characters decide in.</summary>
        private void Decide(SimTestWorld sim)
        {
            sim.EnableSystem<CharacterDecisionSystem>();
            sim.Tick();
        }

        private void TickUntilSwinging(SimTestWorld sim, Entity hero)
        {
            for (int tick = 0; tick < 60 && !IsSwinging(sim, hero); tick++)
            {
                sim.Tick();
            }
        }

        private void AssertRaisingNow(SimTestWorld sim, Entity raiser, Entity dead)
        {
            var swing = SwingOf(sim, raiser);
            Assert.That((swing.SkillId, swing.Target, swing.StartTick), Is.EqualTo((new ContentId(Resurrection), dead, sim.CurrentTick)), "it starts to raise it in this tick");
        }

        /// <summary>The hero neither uses anything nor walks in the next ticks.</summary>
        private void AssertDoesNothing(SimTestWorld sim, Entity hero)
        {
            sim.EnableSystem<CharacterDecisionSystem>();
            uint lastSwing = SwingOf(sim, hero).StartTick;
            for (int tick = 0; tick < 10; tick++)
            {
                sim.Tick();
                Assert.That((SwingOf(sim, hero).StartTick, IsWalking(sim, hero)), Is.EqualTo((lastSwing, false)), $"tick {tick}");
            }
        }

        private Swing SwingOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Swing>(hero);
        }

        private bool IsSwinging(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(hero);
        }

        private bool IsWalking(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(hero);
        }

        private float2 MoveTarget(SimTestWorld sim, Entity hero)
        {
            Assert.That(IsWalking(sim, hero), Is.True, "it walks");
            return sim.EntityManager.GetComponentData<MoveIntent>(hero).TargetPosition;
        }

        private bool IsFallen(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.IsComponentEnabled<Fallen>(hero);
        }

        private Entity BodyOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Fallen>(hero).Body;
        }

        /// <summary>Where the dead hero's body lies, a world position.</summary>
        private float2 PlaceOf(SimTestWorld sim, Entity dead)
        {
            return PositionOf(sim, BodyOf(sim, dead));
        }

        private float2 PositionOf(SimTestWorld sim, Entity entity)
        {
            return sim.EntityManager.GetComponentData<LocalTransform>(entity).Position.xy;
        }

        private Entity GroupOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }

        private int ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit).Current;
        }

        /// <summary>The tick the skill is ready again in; 0 when it was never used.</summary>
        private uint ReadyTick(SimTestWorld sim, Entity unit, string skill)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(unit, true).AsNativeArray().ToArray().FirstOrDefault(cooldown => cooldown.SkillId == new ContentId(skill)).ReadyTick;
        }
    }
}
