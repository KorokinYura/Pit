#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A character on autobattle that can reach its target from its own side of a stream goes to the nearest place it can do so from
    /// (Stands), as one under orders does (<see cref="StandTests"/>), and what it remembers of a chase meanwhile (ChaseMemory). The
    /// heroes see the whole field but where a test says otherwise. Enemies don't decide, and nobody kills them.
    /// </summary>
    public sealed class StandAutobattleTests : StandFixture
    {
        private const string BattleCry = "battle_cry";
        private const int LongEnough = 400;

        /// <summary>The leader and a member, in every mode.</summary>
        [Test]
        public void AcrossTheStream_StepsToTheShore_Shoots([Values(GroupTargetMode.Defend, GroupTargetMode.Focus, GroupTargetMode.Spread)] GroupTargetMode mode)
        {
            using var sim = NewSim(WithStream());
            var archers = Archers(sim, mode, Bank, Bank + new float2(0f, 1f));
            var rat = Rat(sim, Across);

            var walks = WalkUntilAllUsed(sim, archers, out int ticks);

            for (int i = 0; i < archers.Length; i++)
            {
                TestContext.WriteLine($"archer {i} shoots from {sim.LocalPosition(archers[i])} after {walks[i]:F1} tiles, all after {ticks} ticks");
            }

            Assert.That(archers.Select(archer => (SwingOf(sim, archer).Target, sim.LocalPosition(archer).x < 7f)), Is.All.EqualTo((rat, true)));
            Assert.That(walks, Is.All.LessThan(6f), "straight there");
        }

        /// <summary>
        /// The own shore lies behind a wall whose open end is far off, and on the way there the rat is out of sight: a stand behind a long
        /// bend is remembered like any long way.
        /// </summary>
        [Test]
        public void LosesSightOnTheWayToTheStand_StillArrives()
        {
            const float sight = 8f;
            var content = WithStream();
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(1, 6).Select(x => new int2(x, 13)));
            using var sim = NewSim(content);
            var archer = Archers(sim, GroupTargetMode.Defend, new float2(5.5f, 14.5f))[0];
            sim.SetSearchRadius(archer, sight);
            var rat = Rat(sim, Across);

            float farthest = 0f;
            float walked = WalkUntilUsed(sim, archer, BowContent.Shot, () => farthest = math.max(farthest, EdgeDistance(sim, archer, rat)));

            Assert.That(farthest, Is.GreaterThan(sight + 1f), "precondition: out of sight");
            Assert.That(sim.LocalPosition(archer).x, Is.LessThan(7f), $"from its own shore, after {walked} tiles");
        }

        /// <summary>
        /// The rat gets out of the shore's reach, still in sight: the way round begins, a tick later it is remembered, and it leads out of
        /// sight.
        /// </summary>
        [Test]
        public void StandLost_GoesRound_Remembered()
        {
            const float sight = 10f;
            using var sim = NewSim(WithStream());
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            sim.SetSearchRadius(archer, sight);
            var rat = Rat(sim, Across);
            sim.Tick(12);
            AssertStand(sim, archer, Shore);
            Assert.That(ChaseOf(sim, archer).WalkLeft, Is.Zero, "a short way");

            sim.Teleport(rat, new float2(14.5f, 10.5f));
            sim.Tick(sim.GetSingleton<MovementRules>().RepathIntervalTicks + 2);

            Assert.That((ChaseOf(sim, archer).Unit, ChaseOf(sim, archer).WalkLeft > sight), Is.EqualTo((rat, true)));
            float farthest = 0f;
            WalkUntilUsed(sim, archer, BowContent.Shot, () => farthest = math.max(farthest, EdgeDistance(sim, archer, rat)));
            Assert.That(farthest, Is.GreaterThan(sight + 1f), "precondition: out of sight");
        }

        [Test]
        public void ShortWayToAStand_NothingRemembered()
        {
            using var sim = NewSim(WithStream());
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            Rat(sim, Across);

            float most = 0f;
            WalkUntilUsed(sim, archer, BowContent.Shot, () => most = math.max(most, ChaseOf(sim, archer).WalkLeft));

            Assert.That(sim.LocalPosition(archer).x, Is.LessThan(7f), "precondition: from the own shore");
            Assert.That(most, Is.Zero);
        }

        /// <summary>
        /// The rat walks to the water and back and rests at either end. The archer turns off for it, but doesn't end up walking to and fro
        /// as well, though some of the rests are just longer than a look at it (RepathIntervalTicks). The way round alone takes 75 ticks.
        /// With the small budget no search finds a stand on the far bank.
        /// </summary>
        [Test]
        public void TargetToAndFro_ShootsAtLast([Values(4, 6, 10, 20)] int walkTicks, [Values(0, 6, 11, 25)] int restTicks, [Values(600, 40)] int budget)
        {
            var (ticks, turns) = ToAndFro(new Rhythm { Reach = 6f, Water = 3, Size = 20, Near = Across.x, Far = 17.5f, WalkTicks = walkTicks, RestTicks = restTicks, Budget = budget });

            Assert.That((turns <= 4, ticks < 150), Is.EqualTo((true, true)), $"{turns} turns, used after {ticks} ticks");
        }

        /// <summary>
        /// The same where a stand on the far bank doesn't reach the rat by the water, so each stand is lost in turn: over narrow water,
        /// with a rat that walks far or a short reach.
        /// </summary>
        [TestCase(6f, 1, 20, 8.5f, 18.5f, 24, 6)]
        [TestCase(6f, 1, 40, 8.5f, 23.5f, 24, 6)]
        [TestCase(3f, 1, 20, 8.5f, 13.5f, 16, 6)]
        [TestCase(3f, 1, 20, 8.5f, 13.5f, 16, 11)]
        [TestCase(6f, 3, 40, 10.5f, 20.5f, 24, 11)]
        public void TargetFarToAndFro_ShootsAtLast(float reach, int water, int size, float near, float far, int walkTicks, int restTicks)
        {
            var (ticks, turns) = ToAndFro(new Rhythm { Reach = reach, Water = water, Size = size, Near = near, Far = far, WalkTicks = walkTicks, RestTicks = restTicks, Budget = 600 });

            Assert.That((turns <= 5, ticks < 200), Is.EqualTo((true, true)), $"{turns} turns, used after {ticks} ticks");
        }

        /// <summary>
        /// On a bank that bends the rat shuttles a step to the water and back without a rest, as often as the archer looks for a stand: each
        /// look finds another place a few steps away, on the same shore, and each time the archer turned to it.
        /// </summary>
        [Test]
        public void TargetShuttlesAStep_ShootsAtLast()
        {
            const int step = 5;
            const int width = 4;
            const int size = 40;
            var bends = new[] { 0, 0, 1, 2, 3, 3, 2, 1 };
            var content = Open(size);
            new TestContent().AddDeepWater(FieldOf(content), Enumerable.Range(1, size - 1).SelectMany(y => Enumerable.Range(7 + bends[y % bends.Length], width).Select(x => new int2(x, y))).ToArray());
            using var sim = NewSim(content);
            var hero = Heroes(sim, GroupTargetMode.Defend, new float2(5.5f, 1.5f))[0];
            sim.SetBasicAttackUse(hero, true);
            sim.PutOnBar(hero, 0, ShootContent.Shoot, isLooped: true);
            var near = new float2(13f, 10.5f);
            var rat = sim.SpawnEnemy("rat", Field, near);
            uint before = SwingOf(sim, hero).StartTick;
            int tick = 0;
            for (; tick < LongEnough && SwingOf(sim, hero).StartTick == before; tick++)
            {
                if (tick % step == 0)
                {
                    sim.OrderMove(rat, tick / step % 2 == 0 ? near + new float2(12f, 0f) : near);
                }

                sim.Tick();
            }

            Assert.That(tick, Is.LessThan(150), $"the hero is at {sim.LocalPosition(hero)}, its stand {StandPlace(sim, hero)}");
        }

        /// <summary>
        /// The archer has had its one turn and goes on round. Nobody clicks for it, so once the rat has stood still at the water for a while
        /// it may turn again: from the way to the far stand it holds, and, with the small budget, from the way to the rat itself.
        /// </summary>
        [Test]
        public void HasTurned_TargetStandsStill_TurnsAgain([Values(600, 40)] int budget)
        {
            using var sim = NewSim(WithStream());
            SetStandBudget(sim, budget);
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            var rat = Rat(sim, new float2(17.5f, 10.5f));
            sim.Tick(4);
            var chosen = StandOf(sim, archer);
            Assert.That(chosen.Answer, Is.EqualTo(budget == 600 ? StandAnswer.Stand : StandAnswer.NotKnown), "precondition");
            chosen.Turns = 1;
            sim.EntityManager.SetComponentData(archer, chosen);

            sim.Teleport(rat, Across);
            int rest = sim.GetSingleton<MovementRules>().RepathIntervalTicks << 1;
            CountSearches(sim, rest, () => Assert.That(StandOf(sim, archer).Turns, Is.EqualTo(1), "not before the rat has stood still for long enough"));

            Assert.That(WalkUntilUsed(sim, archer, BowContent.Shot), Is.LessThan(14f));
            Assert.That(sim.LocalPosition(archer).x, Is.LessThan(7f), "from its own shore");
        }

        /// <summary>
        /// Twelve archers and one rat: with the rat at the water's edge all fit on the own shore, with it farther off five do and the
        /// others go round. Everybody shoots.
        /// </summary>
        [Test]
        public void TwelveArchers_AllShoot([Values(10.5f, 12.5f)] float ratX)
        {
            using var sim = NewSim(WithStream());
            var archers = Archers(sim, GroupTargetMode.Defend, Enumerable.Range(0, 12).Select(i => new float2(0.5f + i % 3, 8.5f + i / 3)).ToArray());
            var rat = Rat(sim, new float2(ratX, 10.5f));

            var walks = WalkUntilAllUsed(sim, archers, out int ticks);

            int own = archers.Count(archer => sim.LocalPosition(archer).x < 7f);
            TestContext.WriteLine($"all twelve have shot after {ticks} ticks, {own} from the own shore; they walked {string.Join(" ", walks.OrderBy(walk => walk).Select(walk => walk.ToString("F1")))}");
            Assert.That(archers.Select(archer => SwingOf(sim, archer).Target), Is.All.EqualTo(rat));
            Assert.That(own, ratX < 11f ? Is.EqualTo(12) : Is.GreaterThanOrEqualTo(4));
        }

        /// <summary>
        /// Twelve archers whose searches all run out, so that each asks every few ticks, and cells for three a tick: nobody waits longer
        /// than the four ticks one round takes.
        /// </summary>
        [Test]
        public void MoreAskersThanCells_EveryoneGetsATurn()
        {
            using var sim = NewSim(WithWater(new int2(27, 1), new int2(29, 39), size: 40));
            var archers = Archers(sim, GroupTargetMode.Spread, Enumerable.Range(0, 12).Select(i => new float2(0.5f + i % 3, 18.5f + i / 3)).ToArray());
            Rat(sim, new float2(38.5f, 20.5f));
            var waits = new int[archers.Length];
            var turns = new int[archers.Length];
            var asked = new uint[archers.Length];
            int longest = 0;
            int most = 0;
            for (int tick = 0; tick < 40; tick++)
            {
                sim.Tick();
                var counts = sim.CharacterStandSearches();
                most = math.max(most, counts.ClosedCells + counts.Rays);
                for (int i = 0; i < archers.Length; i++)
                {
                    uint next = StandOf(sim, archers[i]).AskAgainTick;
                    turns[i] += next != asked[i] ? 1 : 0;
                    asked[i] = next;
                    waits[i] = next <= sim.CurrentTick ? waits[i] + 1 : 0;
                    longest = math.max(longest, waits[i]);
                }
            }

            TestContext.WriteLine($"the longest wait is {longest} ticks, the most in a tick {most} cells, turns {string.Join(" ", turns)}");
            var rules = sim.GetSingleton<DecisionRules>();
            Assert.That(archers.Select(archer => StandOf(sim, archer).Answer), Is.All.EqualTo(StandAnswer.NotKnown), "precondition: they run out");
            Assert.That(most, Is.InRange(rules.StandCellsPerTick, rules.StandCellsPerTick + rules.StandSearchCells));
            Assert.That(turns, Is.All.GreaterThanOrEqualTo(4));
            Assert.That(longest, Is.LessThanOrEqualTo(4));
        }

        /// <summary>
        /// The tick has no cells left: a lost stand isn't looked for, and everything the archer knew stays as it was until there are some.
        /// </summary>
        [Test]
        public void OutOfCells_NothingChanges_UntilThereAreSome()
        {
            using var sim = NewSim(WithStream());
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            var rat = Rat(sim, Across);
            sim.Tick(4);
            AssertStand(sim, archer, Shore);
            var chosen = StandOf(sim, archer);
            var rules = sim.GetSingleton<DecisionRules>();
            int cells = rules.StandCellsPerTick;
            rules.StandCellsPerTick = 0;
            sim.SetSingleton(rules);

            sim.Teleport(rat, new float2(12.5f, 15.5f));
            Assert.That(CountSearches(sim, 10, () => { }), Is.Zero);
            Assert.That(StandOf(sim, archer), Is.EqualTo(chosen));

            rules.StandCellsPerTick = cells;
            sim.SetSingleton(rules);
            sim.Tick();
            Assert.That((StandOf(sim, archer).Answer, StandPlace(sim, archer).y > 11f), Is.EqualTo((StandAnswer.Stand, true)));
        }

        /// <summary>
        /// Two rats across the stream take turns at being the nearest. The archer's stand has both in reach, so it stays on its straight
        /// way there, and only a new target's way is remembered, if it is long.
        /// </summary>
        [Test]
        public void PickChanges_StandCoversBoth_Kept()
        {
            using var sim = NewSim(WithStream());
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            var first = Rat(sim, Across);
            var second = Rat(sim, Across + new float2(1.5f, 0f));
            sim.Tick(3);
            AssertStand(sim, archer, Shore);
            int turns = StandOf(sim, archer).Turns;

            for (int swap = 0; swap < 3; swap++)
            {
                sim.Teleport(first, Across + new float2(swap % 2 == 0 ? 0.8f : 0f, 0f));
                sim.Teleport(second, Across + new float2(swap % 2 == 0 ? 0f : 0.8f, 0f));
                sim.Tick();
                var nearest = swap % 2 == 0 ? second : first;
                AssertStand(sim, archer, Shore);
                Assert.That(StandOf(sim, archer).Target, Is.EqualTo(nearest), "of the unit it goes after now");
                Assert.That(math.distance(sim.EntityManager.GetComponentData<MoveIntent>(archer).TargetPosition, StandOf(sim, archer).Place), Is.LessThan(0.01f));
                Assert.That(ChaseOf(sim, archer).WalkLeft, Is.Zero, "a short way");
            }

            Assert.That(StandOf(sim, archer).Turns, Is.EqualTo(turns));
            Assert.That(WalkUntilUsed(sim, archer, BowContent.Shot), Is.LessThan(6f));
        }

        /// <summary>
        /// The archer has used up its steps after one rat and keeps a stand that doesn't do; another rat, now the nearest, is looked at at
        /// once and has steps of its own.
        /// </summary>
        [Test]
        public void PickChanges_StepsUsedUp_LookedAtAtOnce()
        {
            using var sim = NewSim(WithStream());
            var archer = Archers(sim, GroupTargetMode.Defend, new float2(0.5f, 10.5f))[0];
            var first = Rat(sim, Across);
            var second = Rat(sim, Across + new float2(3f, 6f));
            sim.Tick(3);
            var chosen = StandOf(sim, archer);
            Assert.That((chosen.Answer, chosen.Target), Is.EqualTo((StandAnswer.Stand, first)), "precondition");
            chosen.Steps = 20;
            sim.EntityManager.SetComponentData(archer, chosen);

            sim.Teleport(first, new float2(18.5f, 10.5f));
            sim.Teleport(second, new float2(12.5f, 15.5f));
            sim.Tick();

            chosen = StandOf(sim, archer);
            Assert.That((chosen.Answer, chosen.Target, chosen.Steps <= 1), Is.EqualTo((StandAnswer.Stand, second, true)), $"{chosen.Steps} steps");
            Assert.That((StandPlace(sim, archer).x < 7f, StandPlace(sim, archer).y), Is.EqualTo((true, 13.5f)).Within(1.1f));
        }

        /// <summary>The looped shot it walked for ends the way to the stand in that tick, whatever its target does during the swing.</summary>
        [Test]
        public void LoopedShotUsed_StandForgotten()
        {
            using var sim = NewSim(WithStream());
            var hero = Heroes(sim, GroupTargetMode.Defend, Bank)[0];
            sim.SetBasicAttackUse(hero, true);
            sim.PutOnBar(hero, 0, ShootContent.Shoot, isLooped: true);
            Rat(sim, Across);
            sim.Tick(3);
            var chosen = StandOf(sim, hero);
            Assert.That(chosen.Answer, Is.EqualTo(StandAnswer.Stand), "precondition");
            (chosen.Turns, chosen.Steps) = (2, 3);
            sim.EntityManager.SetComponentData(hero, chosen);

            WalkUntilUsed(sim, hero, ShootContent.Shoot);

            Assert.That(StandOf(sim, hero), Is.EqualTo(default(ChosenStand)));
        }

        /// <summary>
        /// The stand lies round a long bend: the way there is remembered for the rat the archer goes after now, not only for the first.
        /// </summary>
        [Test]
        public void PickChanges_LongWayToTheStand_RememberedForTheOther()
        {
            var content = WithStream();
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(1, 6).Select(x => new int2(x, 13)));
            using var sim = NewSim(content);
            var archer = Archers(sim, GroupTargetMode.Defend, new float2(5.5f, 14.5f))[0];
            var first = Rat(sim, Across);
            var second = Rat(sim, Across + new float2(1.5f, 0f));
            sim.Tick(6);
            var stand = StandOf(sim, archer).Place;
            Assert.That((StandOf(sim, archer).Answer, ChaseOf(sim, archer).Unit), Is.EqualTo((StandAnswer.Stand, first)), "precondition");

            sim.Teleport(first, Across + new float2(1.5f, 0f));
            sim.Teleport(second, Across);
            sim.Tick();

            Assert.That((StandOf(sim, archer).Target, math.all(StandOf(sim, archer).Place == stand)), Is.EqualTo((second, true)));
            Assert.That((ChaseOf(sim, archer).Unit, ChaseOf(sim, archer).WalkLeft > 5f), Is.EqualTo((second, true)));
        }

        /// <summary>
        /// Four groups of twelve and cells for three a tick: whoever asked early doesn't come again before the others had their turn. One
        /// round takes sixteen ticks.
        /// </summary>
        [Test]
        public void FarMoreAskersThanCells_EveryoneGetsATurn()
        {
            const int groups = 4;
            using var sim = NewSim(WithWater(new int2(42, 1), new int2(44, 59), size: 60));
            var archers = Enumerable.Range(0, groups).SelectMany(group => Archers(sim, GroupTargetMode.Spread, Enumerable.Range(0, 12).Select(i => new float2(0.5f + i % 3, 32.5f + 4 * group + i / 3)).ToArray())).ToArray();
            Rat(sim, new float2(58.5f, 40.5f));
            var last = new int[archers.Length];
            int longest = 0;
            for (int tick = 1; tick <= 60; tick++)
            {
                var before = archers.Select(archer => StandOf(sim, archer).AskAgainTick).ToArray();
                sim.Tick();
                for (int i = 0; i < archers.Length; i++)
                {
                    if (StandOf(sim, archers[i]).AskAgainTick != before[i])
                    {
                        last[i] = tick;
                    }

                    longest = math.max(longest, tick - last[i]);
                }
            }

            TestContext.WriteLine($"the longest time between two turns of one archer is {longest} ticks");
            Assert.That(archers.Select(archer => StandOf(sim, archer).Answer), Is.All.EqualTo(StandAnswer.NotKnown), "precondition: they run out");
            Assert.That(longest, Is.LessThanOrEqualTo(24));
        }

        /// <summary>
        /// Enemies decide before the characters: what the searches of one decision system cost, however much one of them runs over, is
        /// taken from its own share.
        /// </summary>
        [Test]
        public void TwoSystems_EachItsOwnCells()
        {
            using var sim = NewSim(WithStream());
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            var rat = Rat(sim, Across);
            var rules = sim.GetSingleton<DecisionRules>();
            rules.StandCellsPerTick = 0;
            sim.SetSingleton(rules);
            sim.Tick(4);
            Assert.That(StandOf(sim, archer).Answer, Is.EqualTo(StandAnswer.NotAsked), "precondition: on its way round, without an answer");

            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<CharacterDecisionSystem>();
            ref var state = ref sim.World.Unmanaged.ResolveSystemStateRef(handle);
            var first = new Stands(ref state);
            var second = new Stands(ref state);
            try
            {
                first.Update(ref state, rules, sim.GetSingleton<MovementRules>(), sim.CurrentTick, 1);
                second.Update(ref state, rules, sim.GetSingleton<MovementRules>(), sim.CurrentTick, 1);
                Assert.That((AsksAnew(sim, ref first, ref state, archer, rat), AsksAnew(sim, ref second, ref state, archer, rat)), Is.EqualTo((true, true)));
            }
            finally
            {
                first.Dispose();
                second.Dispose();
            }
        }

        /// <summary>
        /// One search took the cells of several, as one with no way to the target may: the twelve it kept waiting are served at the usual
        /// pace in the next ticks, not one a tick. A use by hand never waits, nor for its next look.
        /// </summary>
        [Test]
        public void OneSearchTookAllCells_QueueCountsUsualOnes([Values] bool mayWait)
        {
            const int refused = 12;
            const int cellsPerTick = 4;
            using var sim = NewSim(WithWater(new int2(7, 0), new int2(9, 19)));
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            var rat = Rat(sim, Across);
            var rules = sim.GetSingleton<DecisionRules>();
            rules.StandSearchCells = cellsPerTick / 2;
            var movement = sim.GetSingleton<MovementRules>();
            ref var state = ref sim.World.Unmanaged.ResolveSystemStateRef(sim.World.Unmanaged.GetExistingUnmanagedSystem<CharacterDecisionSystem>());
            var stands = new Stands(ref state);
            try
            {
                stands.Update(ref state, rules, movement, sim.CurrentTick, cellsPerTick);
                Assert.That(AsksAnew(sim, ref stands, ref state, archer, rat), Is.True);
                Assert.That(stands.Counts.ClosedCells, Is.GreaterThan(cellsPerTick), "precondition");
                for (int i = 0; i < refused; i++)
                {
                    Assert.That(AsksAnew(sim, ref stands, ref state, archer, rat), Is.False);
                }

                int queue = mayWait ? stands.QueueTicks : 0;
                Assert.That(queue, Is.EqualTo(mayWait ? refused / 2 : 0));

                stands.Update(ref state, rules, movement, sim.CurrentTick, cellsPerTick);
                Assert.That(AsksAnew(sim, ref stands, ref state, archer, rat, mayWait), Is.True);
                Assert.That(StandOf(sim, archer).AskAgainTick - sim.CurrentTick, Is.EqualTo(movement.RepathIntervalTicks + queue));
            }
            finally
            {
                stands.Dispose();
            }
        }

        /// <summary>
        /// The stream runs across the field and bends, as the shipped one does, and the rat walks along its bank ahead of the archer. Each
        /// new stand is a step farther along the archer's own shore, round a bend or not, and no turn: it shoots from there.
        /// </summary>
        [Test]
        public void TargetWalksAlongABendingStream_NoTurn()
        {
            const int size = 60;
            var content = Open(size);
            var firsts = new int[size];
            firsts[0] = 55;
            for (int y = 1; y < size; y++)
            {
                firsts[y] = firsts[y - 1] - (y > 22 && y < 27 ? 2 : y > 30 && y < 36 ? 0 : 1);
            }

            new TestContent().AddDeepWater(FieldOf(content), Enumerable.Range(1, size - 1).SelectMany(y => Enumerable.Range(firsts[y] - 1, 4).Where(x => x >= 0).Select(x => new int2(x, y))).ToArray());
            using var sim = NewSim(content);
            var archer = Archers(sim, GroupTargetMode.Defend, new float2(firsts[8] - 2.5f, 8.5f))[0];
            var rat = Rat(sim, new float2(firsts[20] + 4.5f, 20.5f));
            var way = new[] { 22, 27, 30, 36, 42 };
            uint before = SwingOf(sim, archer).StartTick;
            var stands = new List<float2>();
            int most = 0;
            int tick = 0;
            for (; tick < LongEnough && SwingOf(sim, archer).StartTick == before; tick++)
            {
                if (tick % 25 == 0 && tick / 25 < way.Length)
                {
                    int row = way[tick / 25];
                    sim.OrderMove(rat, new float2(firsts[row] + 4.5f, row + 0.5f));
                }

                sim.Tick();
                most = math.max(most, StandOf(sim, archer).Turns);
                if (StandOf(sim, archer).Answer == StandAnswer.Stand && (stands.Count == 0 || !math.all(stands[^1] == StandPlace(sim, archer))))
                {
                    stands.Add(StandPlace(sim, archer));
                }
            }

            TestContext.WriteLine($"{most} turns in {tick} ticks, stands {string.Join(" ", stands)}, the archer at {sim.LocalPosition(archer)}, the rat at {sim.LocalPosition(rat)}");
            Assert.That(most, Is.Zero);
            Assert.That(stands, Has.Count.GreaterThan(3), "precondition");
            Assert.That((tick < LongEnough, sim.LocalPosition(archer).x < firsts[(int)sim.LocalPosition(archer).y]), Is.EqualTo((true, true)), "from its own shore");
        }

        /// <summary>
        /// The skill it waits for is swapped on the way to a stand. The stand is kept when the other one covers the rat from there too; the
        /// one of a skill that doesn't reach over the stream lies on the far bank, and going there is a turn like any other.
        /// </summary>
        [TestCase(Longshot, ShootContent.Shoot, 0)]
        [TestCase(ShootContent.Shoot, Longshot, 0)]
        [TestCase(Longshot, Mend, 1)]
        public void OtherReach_AsAnotherTarget(string first, string second, int turns)
        {
            var content = WithStream();
            // Mend stands in for a shot too short to cross the stream.
            var mend = content.Skills.Find(skill => skill.Key == Mend);
            (mend.Target, mend.HealAmount, mend.DamagePercent, mend.Range) = (SkillTarget.Enemy, 0, 1, 3f);
            using var sim = NewSim(content);
            var hero = Heroes(sim, GroupTargetMode.Defend, new float2(0.5f, 10.5f))[0];
            sim.SetBasicAttackUse(hero, true);
            sim.PutOnBar(hero, 0, first, isLooped: true);
            Rat(sim, Across);
            sim.Tick(3);
            var stand = StandPlace(sim, hero);
            Assert.That((StandOf(sim, hero).Answer, stand.x < 7f), Is.EqualTo((StandAnswer.Stand, true)), "precondition");

            sim.PutOnBar(hero, 0, second, isLooped: true);
            sim.Tick();

            Assert.That((StandOf(sim, hero).Answer, (int)StandOf(sim, hero).Turns), Is.EqualTo((StandAnswer.Stand, turns)));
            Assert.That(StandPlace(sim, hero).x > 7f, Is.EqualTo(turns > 0));
            if (second == Longshot)
            {
                Assert.That(StandPlace(sim, hero), Is.EqualTo(stand), "kept");
            }

            WalkUntilUsed(sim, hero, second);
        }

        /// <summary>
        /// A place failed for the first skill, and the next one, of another reach, takes the stand over: a stand that does for it, or one it
        /// has to keep for a while though it doesn't, its steps being used up. For the new reach the place is as good as any other.
        /// </summary>
        [TestCase(ShootContent.Shoot, Longshot)]
        [TestCase(Longshot, ShootContent.Shoot)]
        public void OtherReach_FreesTheFailedPlace(string first, string second)
        {
            using var sim = NewSim(WithStream());
            var hero = Heroes(sim, GroupTargetMode.Defend, new float2(0.5f, 10.5f))[0];
            sim.SetBasicAttackUse(hero, true);
            sim.PutOnBar(hero, 0, first, isLooped: true);
            Rat(sim, Across);
            sim.Tick(3);
            var chosen = StandOf(sim, hero);
            Assert.That(chosen.Answer, Is.EqualTo(StandAnswer.Stand), "precondition");
            (chosen.Steps, chosen.HasFailedPlace, chosen.FailedPlace) = (20, true, sim.ToWorld(Field, Shore));
            sim.EntityManager.SetComponentData(hero, chosen);

            sim.PutOnBar(hero, 0, second, isLooped: true);
            sim.Tick();

            var kept = StandOf(sim, hero);
            Assert.That((math.all(kept.Place == chosen.Place), kept.Reach.Equals(chosen.Reach)), Is.EqualTo((true, false)), "precondition: the stand is kept, for the new reach");
            Assert.That((kept.HasFailedPlace, kept.FailedPlace), Is.EqualTo((false, float2.zero)));
            if (second == ShootContent.Shoot)
            {
                for (int tick = 0; tick < 30 && math.all(StandOf(sim, hero).Place == kept.Place); tick++)
                {
                    sim.Tick();
                }

                Assert.That(StandPlace(sim, hero), Is.EqualTo(Shore), "the place that failed for the other skill");
            }
        }

        /// <summary>One with a sword that waits for its looped shot goes where that one reaches from.</summary>
        [Test]
        public void HoldsBackItsBasicAttack_StandForItsLoopedReach()
        {
            using var sim = NewSim(WithStream());
            var hero = Heroes(sim, GroupTargetMode.Defend, Bank)[0];
            sim.SetBasicAttackUse(hero, true);
            sim.PutOnBar(hero, 0, ShootContent.Shoot, isLooped: true);
            Rat(sim, Across);

            float walked = WalkUntilUsed(sim, hero, ShootContent.Shoot);

            Assert.That((sim.LocalPosition(hero).x < 7f, walked < 6f), Is.EqualTo((true, true)), $"it is at {sim.LocalPosition(hero)} after {walked} tiles");
        }

        /// <summary>A sword has to be beside its enemy: it asks for no stand.</summary>
        [Test]
        public void Melee_GoesRound()
        {
            using var sim = NewSim(WithStream());
            var hero = Heroes(sim, GroupTargetMode.Defend, Bank)[0];
            Rat(sim, Across);

            int searches = 0;
            float walked = WalkUntilUsed(sim, hero, "slash", () => searches += sim.CharacterStandSearches().Searches);

            Assert.That((walked > 15f, searches), Is.EqualTo((true, 0)));
        }

        [Test]
        public void BodyAcrossTheStream_RaisedFromTheShore([Values] bool isScroll)
        {
            // The scroll reaches 2 tiles: over one of water, not over three.
            using var sim = NewSim(isScroll ? WithWater(new int2(7, 1), new int2(7, 19)) : WithStream());
            var heroes = Heroes(sim, GroupTargetMode.Defend, Bank, isScroll ? new float2(8.5f, 10.5f) : new float2(11.5f, 10.5f));
            if (isScroll)
            {
                sim.Give(heroes[0], ReviveContent.Scroll, 1);
                sim.PutOnBar(heroes[0], 0, itemKey: ReviveContent.Scroll, isLooped: true);
            }
            else
            {
                sim.Equip(heroes[0], ReviveContent.Wand, 0);
                sim.SetKnownLevel(heroes[0], ReviveContent.Resurrection, 1);
                sim.PutOnBar(heroes[0], 0, ReviveContent.Resurrection, isLooped: true);
            }

            sim.Teleport(heroes[0], Bank);
            sim.RequestDamage(heroes[1], 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True, "precondition: dead");

            float walked = WalkUntilUsed(sim, heroes[0], isScroll ? ReviveContent.ReadScroll : ReviveContent.Resurrection);

            Assert.That((SwingOf(sim, heroes[0]).Target, sim.LocalPosition(heroes[0]).x < 7f), Is.EqualTo((heroes[1], true)), $"after {walked} tiles");
            Assert.That(walked, Is.LessThan(5f), "straight there");
        }

        /// <summary>
        /// The leash counts from the leader to the enemy, wherever the stand is: a member goes to the shore for a rat within it, and for one
        /// beyond it goes nowhere but back to its leader.
        /// </summary>
        [Test]
        public void Member_LeashAsEver([Values] bool isBeyond)
        {
            const float sight = 8f;
            using var sim = NewSim(WithStream());
            var archers = Archers(sim, GroupTargetMode.Defend, isBeyond ? new float2(0.5f, 18.5f) : Bank, new float2(5.4f, 10.5f));
            sim.SetSearchRadius(archers[0], 3f);
            sim.SetSearchRadius(archers[1], sight);
            sim.Teleport(archers[1], new float2(5.4f, 10.5f));
            var rat = Rat(sim, Across);
            float leash = sight + sim.GetSingleton<DecisionRules>().RegroupDistance;
            Assert.That(EdgeDistance(sim, archers[0], rat) > leash, Is.EqualTo(isBeyond), "precondition");

            if (!isBeyond)
            {
                WalkUntilUsed(sim, archers[1], BowContent.Shot);
                Assert.That(sim.LocalPosition(archers[1]).x, Is.LessThan(7f));
                return;
            }

            int searches = CountSearches(sim, 60, () => { });
            Assert.That((searches, StandOf(sim, archers[1])), Is.EqualTo((0, default(ChosenStand))));
            Assert.That(EdgeDistance(sim, archers[0], archers[1]), Is.LessThan(sim.GetSingleton<DecisionRules>().RegroupDistance), "back to its leader");
        }

        /// <summary>The answer lives as long as its target is chased.</summary>
        [Test]
        public void TargetDies_StandForgotten()
        {
            using var sim = NewSim(WithStream());
            var archer = Archers(sim, GroupTargetMode.Defend, Bank)[0];
            var rat = Rat(sim, Across);
            sim.Tick(4);
            AssertStand(sim, archer, Shore);

            sim.RequestDamage(rat, 10_000_000);
            sim.Tick(2);

            Assert.That(StandOf(sim, archer), Is.EqualTo(default(ChosenStand)));
        }

        /// <summary>
        /// The archer asks for a stand for its shot at the rat, knowing none; whether one was found. Straight to Stands, which the test has
        /// updated, for what no decision of its own shows.
        /// </summary>
        private bool AsksAnew(SimTestWorld sim, ref Stands stands, ref SystemState state, Entity archer, Entity rat, bool mayWait = true)
        {
            sim.EntityManager.SetComponentData(archer, new ChosenStand());
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            using var query = sim.EntityManager.CreateEntityQuery(typeof(LocationRegistry));
            var registry = new LocationLookup(sim.EntityManager.GetBuffer<LocationEntry>(query.GetSingletonEntity(), true));
            var locations = state.GetComponentLookup<Location>(true);
            var id = sim.EntityManager.GetSharedComponent<LocationId>(archer);
            var location = locations[registry.GetLocation(id.Index)];
            stands.EnsureFits(content, registry, locations);
            stands.BeginLocation(id);
            var body = new UnitBody(sim.EntityManager.GetComponentData<LocalTransform>(rat).Position.xy, sim.EntityManager.GetComponentData<BodyRadius>(rat).Value);
            var line = new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
            return stands.TryFind(archer, rat, body, new SkillReach(6f, 0f, true, false), new NavGridView(content, location.ContentIndex, location.Origin), line, mayWait, out _);
        }

        /// <summary>How the rat walks to and fro along the archer's row, and where.</summary>
        private struct Rhythm
        {
            public float Reach;
            /// <summary>How many columns of water, from the seventh on; the ford is the lowest row.</summary>
            public int Water;
            public int Size;
            public float Near;
            public float Far;
            public int WalkTicks;
            public int RestTicks;
            public int Budget;
        }

        /// <summary>A hero that waits for its looped shot goes after the rat: how many ticks until it shoots, and how often it turned back meanwhile.</summary>
        private (int Ticks, int Turns) ToAndFro(in Rhythm rhythm)
        {
            const int patience = 500;
            var content = WithWater(new int2(7, 1), new int2(6 + rhythm.Water, rhythm.Size - 1), rhythm.Size);
            content.Skills.Find(skill => skill.Key == ShootContent.Shoot).Range = rhythm.Reach;
            using var sim = NewSim(content);
            SetStandBudget(sim, rhythm.Budget);
            var hero = Heroes(sim, GroupTargetMode.Defend, Bank)[0];
            sim.SetBasicAttackUse(hero, true);
            sim.PutOnBar(hero, 0, ShootContent.Shoot, isLooped: true);
            var rat = Rat(sim, new float2(rhythm.Near, Bank.y));
            uint before = SwingOf(sim, hero).StartTick;
            int turns = 0;
            var way = float2.zero;
            int tick = 0;
            for (; tick < patience && SwingOf(sim, hero).StartTick == before; tick++)
            {
                int half = rhythm.WalkTicks + rhythm.RestTicks;
                if (tick % half == 0)
                {
                    sim.OrderMove(rat, new float2(tick / half % 2 == 0 ? rhythm.Far : rhythm.Near, Bank.y));
                }
                else if (tick % half == rhythm.WalkTicks)
                {
                    sim.EntityManager.SetComponentEnabled<MoveIntent>(rat, false);
                }

                var place = sim.LocalPosition(hero);
                sim.Tick();
                var step = sim.LocalPosition(hero) - place;
                turns += math.dot(step, way) < 0f ? 1 : 0;
                way = step;
            }

            return (tick, turns);
        }

        /// <summary>Ticks until each has used its basic attack; how far each walked until then.</summary>
        private float[] WalkUntilAllUsed(SimTestWorld sim, Entity[] archers, out int ticks)
        {
            var walks = new float[archers.Length];
            var before = archers.Select(archer => SwingOf(sim, archer).StartTick).ToArray();
            bool HasShot(int i) => SwingOf(sim, archers[i]).StartTick != before[i];
            for (ticks = 0; ticks < LongEnough && !Enumerable.Range(0, archers.Length).All(HasShot); ticks++)
            {
                var places = archers.Select(archer => sim.LocalPosition(archer)).ToArray();
                var walking = Enumerable.Range(0, archers.Length).Where(i => !HasShot(i)).ToArray();
                sim.Tick();
                foreach (int i in walking)
                {
                    walks[i] += math.distance(places[i], sim.LocalPosition(archers[i]));
                }
            }

            var late = Enumerable.Range(0, archers.Length).Where(i => !HasShot(i)).Select(i => $"{i} at {sim.LocalPosition(archers[i])}, {StandOf(sim, archers[i]).Answer} {StandPlace(sim, archers[i])}");
            Assert.That(late, Is.Empty, "everybody shoots");
            return walks;
        }

        private ChasedTarget ChaseOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<ChasedTarget>(unit);
        }

        private float EdgeDistance(SimTestWorld sim, Entity a, Entity b)
        {
            return math.distance(sim.LocalPosition(a), sim.LocalPosition(b)) - sim.EntityManager.GetComponentData<BodyRadius>(a).Value - sim.EntityManager.GetComponentData<BodyRadius>(b).Value;
        }

        private Entity[] Archers(SimTestWorld sim, GroupTargetMode mode, params float2[] places)
        {
            var heroes = Heroes(sim, mode, places);
            foreach (var hero in heroes)
            {
                sim.Equip(hero, BowContent.ShortBow, 0);
            }

            return heroes;
        }

        /// <summary>One group on autobattle with a hero at each place, the first its leader; nobody watches it.</summary>
        private Entity[] Heroes(SimTestWorld sim, GroupTargetMode mode, params float2[] places)
        {
            var heroes = places.Select((_, i) => sim.Hire($"hero {i}", "warrior")).ToArray();
            sim.ActiveCharacterLimit += places.Length;
            var group = sim.CreateGroup(heroes);
            sim.SetGroupTargetMode(group, mode);
            sim.SendGroup(group, Field);
            sim.Tick(2);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], places[i]);
            }

            return heroes;
        }

        private SimTestWorld NewSim(ContentDefinitions content)
        {
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 1_000_000;
            // Their buff would be a swing as well.
            content.Classes.Find(definition => definition.Key == "warrior").Skills.Remove(BattleCry);
            return new SimTestWorld(content, enemyDecisions: false);
        }
    }
}
