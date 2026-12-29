using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.Tests.Timing;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>What many searches for a stand at once cost, and how long units wait for their turn, in crowds made for it.</summary>
    [Category("Performance")]
    public sealed class StandCrowdTests
    {
        private const string Field = "field";

        [OneTimeSetUp]
        public void RequireSynchronousBurstAndWarmUp()
        {
            new SynchronousBurst().Require();
            using var crowd = new StandCrowd(isWall: false, hasStands: true);
            crowd.Measure();
        }

        /// <summary>
        /// 48 characters and 48 enemies with bows in four locations (<see cref="StandCrowd"/>), more than the cells of a tick serve: over a
        /// stream, where the characters have a stand and all lose it in one tick, and at a wall, where nobody has one. The same crowd
        /// without the rule is printed beside it: 96 units that go round something 70 tiles long after walking targets search paths for
        /// more than the ceiling of a tick with or without it, so what is asserted is that the searches for a stand keep to their share.
        /// </summary>
        [Test]
        public void MoreAskersThanCells_Printed([Values] bool isWall)
        {
            using var crowd = new StandCrowd(isWall, hasStands: true);
            crowd.Measure();
            using var without = new StandCrowd(isWall, hasStands: false);
            without.Measure();

            int worst = crowd.SlowestFirst[0];
            TestContext.WriteLine($"[Stress] {StandCrowd.LocationCount * StandCrowd.PerSide} characters and as many enemies with bows {(isWall ? "at a wall, no stand for anyone" : "over a stream")}: {crowd.TickMs.Average():F3} ms per tick (average), p99 {crowd.P99Ms:F3} ms, worst {crowd.TickMs[worst]:F3} ms ({crowd.DescribeTick(worst)}); without stands {without.TickMs.Average():F3}, p99 {without.P99Ms:F3}, worst {without.TickMs.Max():F3} ms");
            TestContext.WriteLine($"[Stress]   {crowd.Stands.Describe()}");
            TestContext.WriteLine($"[Stress]   path requests a tick {crowd.Searches.Average(tick => tick.Searches):F1} closing {crowd.Searches.Average(tick => tick.ClosedCells):F0} cells (most {crowd.Searches.Max(tick => tick.ClosedCells)}); without stands {without.Searches.Average(tick => tick.Searches):F1} closing {without.Searches.Average(tick => tick.ClosedCells):F0} (most {without.Searches.Max(tick => tick.ClosedCells)})");
            TestContext.WriteLine($"[Stress]   {crowd.DescribeLoss()}");
            // The last search of a tick begins under its share; one that finds a stand may look at a bend after it.
            int most = crowd.Rules.StandCellsPerTick + 2 * crowd.Rules.StandSearchCells;
            Assert.That(crowd.Stands.Characters.Concat(crowd.Stands.Enemies).Max(tick => crowd.Stands.CostOf(tick)), Is.LessThanOrEqualTo(most), "cells and rays of one system in a tick");
            Assert.That(math.cmin(crowd.Stands.LongestWait), Is.Positive, "precondition: in both systems some waited for a turn");
            var answers = crowd.Stands.Answers;
            Assert.That(answers.GetValueOrDefault(StandAnswer.Stand) > answers.GetValueOrDefault(StandAnswer.NotKnown) + answers.GetValueOrDefault(StandAnswer.None), Is.EqualTo(!isWall), "precondition: over the stream most have a stand, at the wall most have none");
        }

        /// <summary>
        /// A whole group on manual control ordered in one tick, again every round, at a rat 20 tiles off: across a stream with a ford 25 tiles
        /// off; and with no way at all, at a rat in a closed room by the stream, so that no way bounds any search and those for the places
        /// on the far bank run to MovementRules.MaxSearchNodes.
        /// </summary>
        [Test]
        public void GroupOrderedAcross_TickUnderCeiling([Values] bool hasWay)
        {
            const int roundTicks = 50;
            const int rounds = 10;
            const int size = 200;
            const int members = 12;
            var rat = new int2(102, 100);
            var content = new BowContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = UnitReset.SturdyHp;
            var field = content.Locations.Find(location => location.Key == Field);
            field.Size = new int2(size, size);
            field.SpawnZones.Clear();
            int fordRow = hasWay ? 75 : 0;
            new TestContent().AddLow(field, Enumerable.Range(0, 3 * size).Select(i => new int2(97 + i % 3, i / 3)).Where(cell => cell.y != fordRow).ToArray());
            if (!hasWay)
            {
                rat = new ClosedRoom(field, rat).Middle;
            }

            using var sim = new SimTestWorld(content, enemyDecisions: false);
            sim.Tick();
            sim.ActiveCharacterLimit = members;
            var archers = Enumerable.Range(0, members).Select(i => sim.Hire($"archer{i}", "warrior")).ToArray();
            var group = sim.CreateGroup(archers);
            sim.Observe(group);
            sim.SendGroup(group, Field);
            foreach (var archer in archers)
            {
                sim.Equip(archer, BowContent.ShortBow, 0);
                sim.SetControlMode(archer, ControlMode.Manual);
            }

            var target = sim.SpawnEnemy("rat", Field, (float2)rat + 0.5f);
            var reset = new UnitReset(sim);
            var stands = new StandCounts();
            var tickMs = new List<double>();
            var searches = new List<PathSearchCounts>();
            int lastAnswer = 0;
            using var measured = new MeasuredTime();
            var stopwatch = new Stopwatch();
            for (int tick = 0; tick < (rounds + 1) * roundTicks; tick++)
            {
                for (int i = 0; i < members && tick % roundTicks == 0; i++)
                {
                    reset.PutBack(archers[i], new float2(82.5f + i / 6, 97.5f + i % 6));
                    sim.Queue(new ManualAttackRequest { Character = archers[i], Target = target });
                }

                reset.PutBack(target, (float2)rat + 0.5f);
                stopwatch.Restart();
                sim.Tick();
                stopwatch.Stop();
                bool isCounted = tick >= roundTicks;
                stands.Look(sim, isCounted);
                // StandCounts sees only those that walk; without a way they stand until their first answer.
                bool isSomeoneUnanswered = archers.Any(archer => sim.EntityManager.GetComponentData<ChosenStand>(archer).Answer == StandAnswer.NotAsked);
                lastAnswer = math.max(lastAnswer, isSomeoneUnanswered ? tick % roundTicks + 1 : 0);
                if (isCounted)
                {
                    tickMs.Add(stopwatch.Elapsed.TotalMilliseconds);
                    measured.Add(tickMs[^1]);
                    searches.Add(sim.LastPathSearches());
                }
            }

            int worst = Enumerable.Range(0, tickMs.Count).OrderByDescending(tick => tickMs[tick]).First();
            TestContext.WriteLine($"[Stress] a group of {members} ordered at one target {(hasWay ? "across a stream" : "no way leads to")}: {tickMs.Average():F3} ms per tick (average), worst {tickMs[worst]:F3} ms ({worst % roundTicks} ticks after the order, {searches[worst].Searches} path requests closing {searches[worst].ClosedCells} cells, {stands.DescribeTick(worst)}); the last of them had its first answer {lastAnswer} ticks after the order");
            TestContext.WriteLine($"[Stress]   {stands.Describe()}");
            TestContext.WriteLine($"[Stress]   the first ticks of a round, on average: {string.Join("; ", Enumerable.Range(0, 6).Select(after => $"T+{after} {Enumerable.Range(0, rounds).Average(round => tickMs[round * roundTicks + after]):F3} ms, {stands.DescribeTick(after)}, paths {searches[after].ClosedCells} cells"))}");
            Assert.That(tickMs.Average(), Is.LessThan(StressTests.TickCeilingMs));
            Assert.That(stands.Characters.Sum(tick => tick.Searches), Is.GreaterThanOrEqualTo(members * rounds), "every one of them asked in every round");
            int most = stands.Characters.Max(tick => stands.CostOf(tick));
            int bound = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            Assert.That(hasWay ? most < bound : most >= bound, Is.True, $"precondition: without a way a search takes all cells it may ({most})");
        }
    }
}
