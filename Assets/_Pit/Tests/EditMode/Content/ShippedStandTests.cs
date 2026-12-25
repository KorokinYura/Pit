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
    /// The rule of the stand (Stands) with the shipped numbers on the shipped field: across the stream, the ponds and the fences whoever
    /// has a bow shoots from this side when it can, and nobody who shot from the way round before stays without a shot, but for one whose
    /// target walks out of its sight: on the short way to a stand nothing is remembered (ChaseMemory). The samples are small, from a fixed
    /// seed; the [Explicit] report looks at many more pairs.
    /// </summary>
    public sealed class ShippedStandTests
    {
        private const uint Seed = 20261225;
        private readonly Stopwatch _stopwatch = new Stopwatch();

        public enum Obstacle
        {
            Stream = 0,
            Ponds = 10,
            Fence = 20,
        }

        [SetUp]
        public void StartTheClock() => _stopwatch.Restart();

        [TearDown]
        public void PrintTheTime() => TestContext.WriteLine($"took {_stopwatch.Elapsed.TotalSeconds:F1} s");

        [Test]
        public void Field_TargetStands_WhoeverShotBeforeStillShoots([Values] Obstacle obstacle, [Values] bool areCharacters)
        {
            const int pairs = 20;

            var shots = Shoot(obstacle, areCharacters, pairs, areTargetsWalking: false);

            Assert.That(shots.Where(shot => shot.Without.HasShot && !shot.With.HasShot).Select(shot => shot.With), Is.Empty, "shot from the way round before, and now don't");
        }

        [Test]
        public void Field_TargetWalksToAndFro_WhoeverKeepsItShoots([Values] Obstacle obstacle, [Values] bool areCharacters)
        {
            const int pairs = 10;

            var shots = Shoot(obstacle, areCharacters, pairs, areTargetsWalking: true);

            Assert.That(shots.Where(shot => shot.Without.HasShot && !shot.With.HasShot && !shot.With.HasGivenUp).Select(shot => shot.With), Is.Empty, "are still after a target they shot from the way round before");
        }

        [Test, Explicit("Has many more pairs shoot than the ordinary tests, for numbers.")]
        public void Field_ManyShooters_Report([Values] Obstacle obstacle, [Values] bool areCharacters, [Values] bool areTargetsWalking)
        {
            const int pairs = 300;

            Shoot(obstacle, areCharacters, pairs, areTargetsWalking);
        }

        private List<(FieldShot With, FieldShot Without)> Shoot(Obstacle obstacle, bool areCharacters, int pairs, bool areTargetsWalking)
        {
            using var stage = new ShippedFieldStage(areCharacters ? Deciding.Characters : Deciding.Enemies);
            using var survey = new StandSurvey(stage, Seed, areCharacters);
            bool isFence = obstacle == Obstacle.Fence;
            var cells = obstacle == Obstacle.Stream ? stage.Obstacles.StreamCells : isFence ? stage.Obstacles.CellsOf(ObstacleKind.Fence) : stage.Obstacles.PondCells;

            var shots = survey.Shoot(cells, pairs, isFence, areTargetsWalking, pair => stage.Grid.AreConnected(pair.From, pair.To) && IsAcross(stage, obstacle, pair));

            Assert.That(shots, Has.Count.EqualTo(areCharacters ? pairs : 2 * pairs), "precondition: pairs were found");
            survey.Print($"{obstacle}, the target {(areTargetsWalking ? "walks" : "stands")}", shots);
            Assert.That(shots.Count(shot => shot.With.HadStand), Is.Positive, "precondition: some found a stand");
            return shots;
        }

        /// <summary>The straight line crosses it; for the stream the two are on its two banks.</summary>
        private bool IsAcross(ShippedFieldStage stage, Obstacle obstacle, FieldPair pair)
        {
            if (obstacle == Obstacle.Fence)
            {
                return stage.Obstacles.Between(pair) == ObstacleKind.Fence;
            }

            return new WaterLine().IsBetween(stage.Grid, (float2)pair.From + 0.5f, (float2)pair.To + 0.5f)
                && (obstacle == Obstacle.Ponds || !stage.Obstacles.AreOnOneBank(pair.From, pair.To));
        }
    }
}
