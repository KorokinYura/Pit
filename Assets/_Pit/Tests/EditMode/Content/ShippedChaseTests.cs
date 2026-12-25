using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Tests.Content.FieldWays;
using Pit.Tests.Support;
using Unity.Mathematics;
using Deciding = Pit.Tests.Content.FieldWays.ShippedFieldStage.Deciding;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The chase rule (ChaseMemory) with the shipped shares on the shipped field: how long the ways round its trees, fences and water are,
    /// that whoever sets out on one gets there, and where it leads. The samples are small, from a fixed seed; the [Explicit] reports
    /// look at many more pairs.
    /// </summary>
    public sealed class ShippedChaseTests
    {
        private const uint Seed = 20261225;
        private const string Bandit = "bandit";
        private readonly Stopwatch _stopwatch = new Stopwatch();

        [SetUp]
        public void StartTheClock() => _stopwatch.Restart();

        [TearDown]
        public void PrintTheTime() => TestContext.WriteLine($"took {_stopwatch.Elapsed.TotalSeconds:F1} s");

        /// <summary>
        /// Past one tree or boulder nobody remembers a target its ordinary rules may lose. Nearer than every enemy's aggro range the way
        /// round one is longer by more, which changes nothing: that target is held anyway.
        /// </summary>
        [Test]
        public void Field_PastALoneTree_LongerByLessThanDetourPercent()
        {
            const int pairsOfAKind = 1000;
            using var stage = new ShippedFieldStage(Deciding.Nobody);
            float nearestLost = stage.Zones.Min(zone => stage.BetweenMiddles(zone.Enemy, stage.AggroRangeOf(zone.Enemy)));

            var survey = new WaySurvey(stage);

            var ways = survey.MeasureKinds(new FieldSample(stage.Grid, Seed), pairsOfAKind);

            survey.Print(ways);
            var pastTrees = ways[ObstacleKind.LoneTree].Where(way => way.Pair.Distance >= nearestLost).ToList();
            Assert.That(pastTrees, Is.Not.Empty, "precondition: pairs were found");
            Assert.That(pastTrees.Max(way => way.DetourPercent), Is.LessThan(stage.Rules.DetourPercent), "percent longer than the straight line");
            Assert.That(ways.Values.SelectMany(kind => kind).Count(way => !way.IsWhole), Is.Zero, "failed or partial paths");
        }

        /// <summary>
        /// Every enemy that sees its target across the stream or a pond gets there, and so does one shot from beyond its aggro range,
        /// slowed all the way or not. A way hardly longer than DetourPercent may be less than that after the first step, when it is first
        /// measured, and its target may still be lost there: such pairs are counted and left out of what is asserted.
        /// </summary>
        [Test]
        public void Field_AcrossTheStream_EnemiesArrive()
        {
            const int pairsOfAKind = 25;
            using var stage = new ShippedFieldStage(Deciding.Enemies);

            WalkEnemies(stage, ObstacleKind.Water, pairsOfAKind);
        }

        [Test]
        public void Field_AcrossTheStream_CharactersArrive()
        {
            const int pairs = 60;
            using var stage = new ShippedFieldStage(Deciding.Characters);

            WalkCharacters(stage, ObstacleKind.Water, pairs, stage.Rules.DefaultSearchRadius);
        }

        /// <summary>The same rule round the field's fences, whose ways are the longest: nothing in it is about water.</summary>
        [Test]
        public void Field_RoundAFence_Arrive([Values] bool areCharacters)
        {
            const int enemyPairsOfAKind = 12;
            const int characterPairs = 24;
            using var stage = new ShippedFieldStage(areCharacters ? Deciding.Characters : Deciding.Enemies);

            if (areCharacters)
            {
                WalkCharacters(stage, ObstacleKind.Fence, characterPairs, stage.Rules.DefaultSearchRadius);
            }
            else
            {
                WalkEnemies(stage, ObstacleKind.Fence, enemyPairsOfAKind);
            }
        }

        /// <summary>
        /// ChaseRoomPercent covers what a walk costs until the target is seen again, with eleven others in the way too. The world gives far
        /// more room, so that one who needed more would show how much. Printed too: what the whole walk costs beyond the way.
        /// </summary>
        [Test]
        public void Field_TwelveTogether_SeeItAgainWithinChaseRoomPercent([Values] bool areCharacters)
        {
            const int pairs = 4;

            FollowInCrowds(areCharacters, pairs);
        }

        /// <summary>
        /// Which zones the ways of characters on autobattle lead past, from anywhere within the search distance they start with: to an enemy
        /// in its zone, and to one that stands anywhere, as one that came after somebody.
        /// </summary>
        [Test]
        public void Field_WaysRound_PastOtherZones_Printed()
        {
            const int pairs = 2000;
            using var stage = new ShippedFieldStage(Deciding.Nobody);

            PrintPassedCamps(stage, "after an enemy in its zone", stage.Zones.SelectMany(zone => zone.Cells).Distinct().ToList(), pairs);
            PrintPassedCamps(stage, "after an enemy anywhere", WalkableCells(stage, 1), pairs);
        }

        [Test, Explicit("Walks many more pairs than the ordinary tests, for numbers.")]
        public void Field_ManyWaysRound_Report([Values(ObstacleKind.Trees, ObstacleKind.Fence, ObstacleKind.Water)] ObstacleKind kind)
        {
            const int pairs = 200;
            using (var stage = new ShippedFieldStage(Deciding.Enemies))
            {
                WalkEnemies(stage, kind, pairs);
            }

            using (var stage = new ShippedFieldStage(Deciding.Characters))
            {
                WalkCharacters(stage, kind, pairs, stage.Rules.DefaultSearchRadius);
                // Round a fence no way leads farther from the target than this, so nobody needs the memory.
                WalkCharacters(stage, kind, pairs, stage.Rules.MaxSearchRadius, isMemoryNeeded: kind != ObstacleKind.Fence);
            }
        }

        [Test, Explicit("Walks many more pairs than the ordinary tests, for numbers.")]
        public void Field_ManyCrowds_Report([Values] bool areCharacters)
        {
            const int pairs = 150;

            FollowInCrowds(areCharacters, pairs);
        }

        /// <summary>The longest walks a character on autobattle can choose, over every start for every cell of a zone, and a cell in sixteen of all others.</summary>
        [Test, Explicit("Looks at all pairs of the field, for numbers.")]
        public void Field_LongestWays_Report()
        {
            const int stride = 4;
            using var stage = new ShippedFieldStage(Deciding.Nobody);
            using var walked = new ShippedFieldStage(Deciding.Characters);
            var camps = new FieldCamps(stage.Zones);
            var longest = new LongestWays(stage.Grid, stage.Definition.Size);
            var anywhere = WalkableCells(stage, stride);
            foreach (float searchDistance in new[] { stage.Rules.DefaultSearchRadius, stage.Rules.MaxSearchRadius })
            {
                float within = stage.BetweenMiddles(ShippedFieldStage.Rat, searchDistance);
                foreach (var camp in camps.All)
                {
                    Print(stage, camps, walked, $"after {camp}", longest.ToEach(camp.Cells, within), searchDistance);
                }

                Print(stage, camps, walked, "after one that stands anywhere", longest.ToEach(anywhere, within), searchDistance);
            }
        }

        /// <summary>Every so many cells along both axes.</summary>
        private List<int2> WalkableCells(ShippedFieldStage stage, int stride)
        {
            var cells = new List<int2>();
            for (int y = 0; y < stage.Definition.Size.y; y += stride)
            {
                for (int x = 0; x < stage.Definition.Size.x; x += stride)
                {
                    if (stage.Grid.IsWalkable(new int2(x, y)))
                    {
                        cells.Add(new int2(x, y));
                    }
                }
            }

            return cells;
        }

        private void Print(ShippedFieldStage stage, FieldCamps camps, ShippedFieldStage walked, string title, List<FieldPair> pairs, float searchDistance)
        {
            const int candidates = 50;
            var way = stage.Measure(pairs.Take(candidates).ToList()).OrderByDescending(way => way.Length).First();
            var walk = walked.ChaseByCharacter(way.Pair, searchDistance);
            var passed = camps.Passed(way, stage.BetweenMiddles(ShippedFieldStage.Rat, stage.Rules.DefaultSearchRadius));
            TestContext.WriteLine($"looking {searchDistance:F0} far, {title}: {way}, {way.Length / stage.TilesPerSecond:F0} s{(way.IsWhole ? "" : ", NOT WHOLE")}; walked: {(walk.HasArrived ? "arrived" : "DID NOT ARRIVE " + walk.End)} after {walk.Ticks} ticks, {walk.MemoryTicks} by memory; past {string.Join(", ", passed.Select(camp => $"{camp.Camp} ({camp.Distance:F1})"))}");
        }

        private void WalkEnemies(ShippedFieldStage stage, ObstacleKind kind, int pairsOfAKind)
        {
            var survey = new ChaseSurvey(stage, new FieldSample(stage.Grid, Seed));
            AssertArrived(survey, survey.WalkEnemies(stage.Obstacles.CellsOf(kind), pairsOfAKind, Across(stage, kind)));
        }

        private void WalkCharacters(ShippedFieldStage stage, ObstacleKind kind, int pairs, float searchDistance, bool isMemoryNeeded = true)
        {
            var survey = new ChaseSurvey(stage, new FieldSample(stage.Grid, Seed));
            AssertArrived(survey, survey.WalkCharacters(stage.Obstacles.CellsOf(kind), pairs, searchDistance, Across(stage, kind)), isMemoryNeeded);
        }

        private void AssertArrived(ChaseSurvey survey, List<FieldChase> walks, bool isMemoryNeeded = true)
        {
            Assert.That(walks, Is.Not.Empty, "precondition: pairs were found");
            survey.Print(walks);
            if (isMemoryNeeded)
            {
                Assert.That(walks.Count(walk => walk.HasArrived && walk.MemoryTicks > 0), Is.Positive, "precondition: some arrived only by memory");
            }

            Assert.That(walks.Where(walk => walk.MustArrive && !walk.HasArrived), Is.Empty, "did not arrive");
            Assert.That(walks.Where(walk => walk.WasPartial), Is.Empty, "a search ran out of its budget");
        }

        private void FollowInCrowds(bool areCharacters, int pairs)
        {
            using var stage = new ShippedFieldStage(areCharacters ? Deciding.Characters : Deciding.Enemies);
            int shipped = stage.Rules.ChaseRoomPercent;
            var rules = stage.Rules;
            // Enough for anybody who isn't stuck for good.
            rules.ChaseRoomPercent = 900;
            stage.Sim.SetSingleton(rules);
            var survey = new CrowdSurvey(stage, new FieldSample(stage.Grid, Seed));
            var followers = new List<FieldFollower>();
            foreach (var kind in new[] { ObstacleKind.Water, ObstacleKind.Fence })
            {
                var obstacles = stage.Obstacles.CellsOf(kind);
                var isAcross = Across(stage, kind);
                if (areCharacters)
                {
                    float sight = stage.BetweenMiddles(ShippedFieldStage.Rat, stage.Rules.MinSearchRadius);
                    float most = stage.BetweenMiddles(ShippedFieldStage.Rat, stage.Rules.DefaultSearchRadius);
                    followers.AddRange(survey.Follow($"characters round {kind}", obstacles, sight, most, pairs, isAcross, stage.FollowByCharacters));
                    continue;
                }

                foreach (string enemy in new[] { ShippedFieldStage.Rat, Bandit })
                {
                    float sight = stage.BetweenMiddles(enemy, stage.AggroRangeOf(enemy));
                    followers.AddRange(survey.Follow($"{enemy}s round {kind}", obstacles, sight, stage.ShotReach, pairs, isAcross, (starts, target) => stage.FollowByEnemies(enemy, starts, target)));
                }
            }

            Assert.That(followers, Is.Not.Empty, "precondition: some followed by memory alone");
            Assert.That(followers.All(follower => follower.HasSeenAgain), Is.True, "all got there");
            Assert.That(followers.Max(follower => follower.CountedPercent), Is.LessThan(100 + shipped), "percent of its way counted before one saw its target again");
        }

        /// <summary>Of ways to these cells: which camps they come near of, and which only the way round leads to, with neither end near them.</summary>
        private void PrintPassedCamps(ShippedFieldStage stage, string title, IReadOnlyList<int2> targets, int count)
        {
            var camps = new FieldCamps(stage.Zones);
            float sight = stage.BetweenMiddles(ShippedFieldStage.Rat, stage.Rules.DefaultSearchRadius);
            var pairs = new FieldSample(stage.Grid, Seed).Toward(targets, sight, count, pair => stage.Grid.AreConnected(pair.From, pair.To));
            var ways = stage.Measure(pairs).Where(way => way.DetourPercent > stage.Rules.DetourPercent).ToList();
            Assert.That(ways, Is.Not.Empty, "precondition: some ways are long");
            var near = ways.SelectMany(way => camps.Passed(way, sight).Select(passed => (Way: way, passed.Camp, passed.Distance))).ToList();
            var led = near.Where(pass => pass.Camp.DistanceTo((float2)pass.Way.Pair.From + 0.5f) > sight && pass.Camp.DistanceTo((float2)pass.Way.Pair.To + 0.5f) > sight).ToList();

            TestContext.WriteLine($"{title}: {pairs.Count} pairs, {ways.Count} of them on a long way; {near.Select(pass => pass.Way).Distinct().Count()} of those come within {sight:F1} of another camp ({near.Where(pass => pass.Camp.Kind != camps.At(pass.Way.Pair.To)?.Kind).Select(pass => pass.Way).Distinct().Count()} of another kind's), {led.Select(pass => pass.Way).Distinct().Count()} of one that is near neither end");
            foreach (var passes in near.GroupBy(pass => (After: camps.At(pass.Way.Pair.To)?.ToString() ?? "one outside the camps", Past: pass.Camp.ToString())).OrderByDescending(passes => passes.Count()))
            {
                var nearest = passes.OrderBy(pass => pass.Distance).First();
                TestContext.WriteLine($"  after {passes.Key.After}, past {passes.Key.Past}: {passes.Count()} ways, {led.Count(pass => passes.Contains(pass))} only by the way round; the nearest comes within {nearest.Distance:F1} ({nearest.Way}); the longest {passes.OrderByDescending(pass => pass.Way.Length).First().Way}");
            }
        }

        private Func<FieldPair, bool> Across(ShippedFieldStage stage, ObstacleKind kind)
        {
            // Anything may stand on the line beside the water; the others are looked at alone.
            return pair => stage.Grid.AreConnected(pair.From, pair.To)
                && (kind == ObstacleKind.Water
                    ? new CellLine().IsBetween(stage.Grid, stage.Obstacles.IsWater, (float2)pair.From + 0.5f, (float2)pair.To + 0.5f)
                    : stage.Obstacles.Between(pair) == kind);
        }
    }
}
