using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Spells;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.Tests.Timing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics.Systems;
using Unity.Transforms;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.Tilemaps;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Vector3Int = UnityEngine.Vector3Int;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The plan's performance ceilings, measured in a batchmode EditMode run (Burst compiled synchronously, safety checks on):
    /// hundreds of fighting units per simulation tick, and hundreds of visible unit views per presentation frame.
    /// </summary>
    [Category("Performance")]
    public sealed class StressTests
    {
        internal const double TickCeilingMs = 10.0;   // one tenth of the 100 ms tick interval (Global Constraints)
        internal const double SpawnTickCeilingMs = 10.0;   // a mass spawn (a crowd's first tick) and the shipped world's first tick, without enemies
        // About 1.5 times the worst average of three noisy runs, 3.59 ms (measurements.md).
        private const double EnemyChargeTickCeilingMs = 5.5;
        // About 1.7 times the average in noise, 2.39 ms; 2.13 without (measurements.md).
        private const double FarthestLeapTickCeilingMs = 4.0;
        private const double ViewSyncCeilingMs = 2.0;
        // Every walker's path drawn (All), 50 long paths whose feet move every frame: about 1.5 times the measured 0.859 ms
        // (measurements.md), rounded up; pending Yura's OK.
        private const double PathLinesCeilingMs = 1.3;
        // The first frame after every walker's goal moved, all 50 lines laid whole: about 1.5 times the measured 6.582 ms
        // (measurements.md), rounded up; pending Yura's OK.
        private const double PathLinesWholeCeilingMs = 10.0;
        private const int PathWalkers = 50;
        private const int PathWaypoints = 20;
        // PropFade.Sync for 250 drawn units among the shipped field's walls, idle or busy ([builder]).
        private const double PropFadeCeilingMs = 0.5;
        // How its units walk: so many ticks one way, a step along x each (cells), then back.
        private const int PropFadeLegTicks = 12;
        private const float PropFadeStep = 0.25f;
        // A loose bound on one frame's view sync: catches a frame that redoes work for every view, not noise.
        private const double ViewSyncWorstCeilingMs = 15.0;
        // A loose bound on the big field's worst measured tick: the walkers' long searches land on one tick.
        internal const double BigFieldWorstTickCeilingMs = 20.0;
        // Between the least that a tick of ZonesRoundObstacles.IsWave closed (27 748) and what one closed with some of the ways missing (24 165).
        private const int FewestWaveCells = 26_000;
        // The game's cadence: rendered frames per second.
        private const int FramesPerSecond = 60;
        private const int LayersPerCharacter = 4;

        /// <summary>In the editor alone TextMeshPro copies every text it is given, for the inspector: an array and a string (TMP_Text.InternalTextBackingArrayToString).</summary>
        private const int AllocationsPerText = 2;

        private const int WarmUpTicks = CrowdRun.WarmUpTicks;
        private const int MeasuredTicks = CrowdRun.MeasuredTicks;
        // The slowest hundredth of the measured ticks: those from the p99 up.
        private const int SlowestTicks = MeasuredTicks / 100;
        private const int EnemiesPerSpreadLocation = 40;
        private const int TanksPerSpreadLocation = 4;
        /// <summary>Tanks a location where the characters' decisions are to weigh in the tick.</summary>
        private const int ManyTanks = 20;
        // The same 44 units a location, so many of them characters that many bows shoot at once.
        private const int EnemiesPerArcherLocation = 24;
        private const int ArchersPerLocation = 20;
        // What makes the provoked shooting crowd the case it is, about half of what was counted (100 and 266 on average, 2026-12-22).
        private const double FewestCrowdArrows = 50.0;
        private const double FewestFarChasers = 130.0;

        // What makes the area crowds the cases they are, about half of what was counted (2027-01-02; the bursting ones: measurements.md, 2026-12-23).
        private const int FewestAreas = 440;
        private const int FewestSecondSpins = 138;
        private const int FewestSecondStrikes = 53;
        private const int FewestBursts = 680;
        private const double FewestBurstingCrowdArrows = 56.0;
        private const double FewestBurstingFarChasers = 139.0;
        private const int FewestDenseAreas = 79;
        private const int FewestDenseSecondSpins = 29;
        private const int FewestDenseSecondStrikes = 12;
        // Of the crowd with two swords, about half of the 167 counted.
        private const int FewestSecondBlows = 80;
        // Of the same crowd that parries, about half of the 386 and the 37 counted. Rats that live longer bring no more blows.
        private const int FewestParries = 190;
        private const int FewestCounters = 18;
        // The bursting crowd of many tanks whose auto-attack is off.
        private const int FewestHeldBackBursts = 2550;
        private const int FewestHeldBackHitsBeyondOne = 970;
        private const double FewestHeldBackArrows = 27.0;
        private const double FewestHeldBackFarChasers = 61.0;
        // The enemies the areas hit beyond one each, half of the count too. Not a floor on the enemies an area hits on
        // average: in the spread crowd that is 1.43, whose half a skill that hits a single enemy passes. Beyond one each such
        // a skill counts nothing, so half of the count still tells the two apart.
        private const int FewestHitsBeyondOne = 190;
        private const int FewestBurstHitsBeyondOne = 610;
        private const int FewestDenseHitsBeyondOne = 198;
        // What makes the crowd of mages the case it is, about half of what was counted.
        private const int FewestSpikes = 6000;
        private const int FewestMageAreas = 1600;
        private const int FewestBurns = 1300;
        // What makes the crowds with shields the cases they are, about half of the blocks counted: 188, then 3608 with 2263 arrows among them.
        private const int FewestBlocks = 94;
        private const int FewestBlocksOfTheShotAt = 1800;
        private const int FewestBlockedArrows = 1130;
        // Of the crowd of one clan, about half of the 520 counted.
        private const int FewestToldRats = 260;
        // Two of the three effects on each of the 480 rats of the wounded crowd.
        private const int FewestWounds = 960;
        private const int FewestForceWaves = 116;
        private const int FewestPushes = 1440;
        // About half of what the first measurement counted (measurements.md, 2026-12-24).
        private const int FewestCharges = 57;
        private const int FewestChargeBlows = 51;
        // About half of the 4011 started and the 3980 landed in the 600 measured ticks of the provoked rats (2026-12-31).
        private const int FewestEnemyCharges = 2000;
        private const int FewestEnemyChargeBlows = 1990;
        // About half of the 4981 started and the 4913 landed (2027-01-02).
        private const int FewestFarthestLeaps = 2400;
        private const int FewestFarthestLeapBlows = 2400;
        // As the warriors' above.
        private const int FewestGroupCharges = 180;
        private const int FewestGroupChargeBlows = 112;
        // About half of the gain the test prints (1820 on 2026-12-24).
        private const long FewestGroupExperience = 910;
        // What makes the group of Clerics the case it is, about half of what was counted (2027-01-01).
        private const int FewestGifts = 24;
        private const int FewestGroupHeals = 25;
        private const int FewestHealsOverTime = 52;
        private const int FewestWarBlessings = 87;
        private const int FewestGuardBlessings = 71;
        // Member ticks of a whole stage.
        private const int FewestReadyGivers = 2400;
        private const int FewestReadyHealers = 1700;
        // Single heals on the one wounded.
        private const int FewestSingleHeals = 41;
        private const int FewestHealsAtOnce = 380;
        // Cells on a side of the location the chargers fight in: its 192 rats stand 3.8 apart, farther than the charge's minimum.
        private const int ChargeFieldSize = 60;

        // The raisers (Plan 06 M7): 20 tanks a location in groups of 8, 8 and 4 keep 2, 2 and 1 bodies lying.
        private const int BodiesPerGroup = 2;
        private const int RaiserLocations = 12;
        private const int OneGroupMembers = 50;
        private const int OneGroupBodies = 10;
        // What makes the raisers' and the taunters' crowds the cases they are, about half of what was counted (2026-12-23).
        private const int FewestNearRises = 380;
        private const int FewestFarRises = 100;
        private const double FewestWaitingRaisers = 12.0;
        private const double FewestFarWalkers = 9.0;
        // Of the 36 groups, after every measured tick: 33 at the least when counted.
        private const int FewestGroupsWithBodies = 30;
        private const double FewestTaunted = 160.0;
        private const double FewestWalkingToTaunter = 125.0;
        private const double FewestWalkingAfterWalker = 9.0;
        private const int FewestTakenOver = 8900;
        private const int FewestLongWayTaunted = 1800;
        private const int FewestLongWayRaisers = 900;
        private const string IdleRaisers = "raisers whose raising slots are not looped (no more deaths and rises either: the difference is the whole cycle; the search for a body is in CharacterDecisionSystem, split by system)";
        private const string IdleTaunters = "the same crowd that never taunts";
        // More cells in one path request than a walled crowd location has: a way around the camp.
        private const int LongWayCells = 900;
        /// <summary>
        /// What a rat's search round the stream closes on average at least, of 152 to 214 cells by calculation, and the share of a round's rats
        /// that must be across at its end: the last may still wait behind the others.
        /// </summary>
        private const int StreamWayCells = 150;
        private const float LeastArrivedShare = 0.5f;

        private readonly int2 _locationSize = new int2(30, 30);
        private readonly EquipmentLayout _layout = default;
        // Of the view syncs (ElapsedMs); a crowd of ticks keeps its own.
        private readonly MeasuredTime _measured = new MeasuredTime();

        [TearDown]
        public void TearDown()
        {
            _measured.Dispose();
        }

        [OneTimeSetUp]
        public void RequireSynchronousBurstAndWarmUp()
        {
            new SynchronousBurst().Require();

            // One small run first, so no test's spawn tick measures the cold start (first Burst call, first world).
            new CrowdRun(1, 8, 1, _locationSize).Measure();
        }

        [Test]
        public void ManyLocations_500Units_TickUnderCeiling()
        {
            var run = new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize);

            double millisecondsPerTick = run.Measure();

            Print("12 locations", run, millisecondsPerTick);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            run.AssertTanksFoughtThroughout();
        }

        [Test]
        public void WalledLocations_500Units_TickUnderCeiling()
        {
            var run = new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize, walled: true);

            double millisecondsPerTick = run.Measure();

            Print("12 walled locations", run, millisecondsPerTick);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The walled crowd shooting: a bow in every tank's hand and in every second rat's (its basic attack is the bow's
        /// shot), rats that survive many arrows and see a player only <see cref="CrowdRun.ArcherAggroRange"/> away. Lines
        /// open and close along the serpentine, and every rat is hurt from afar again and again, so nearly the whole location
        /// chases its attackers from far beyond its aggro range (a worse crowd than the fights make by themselves).
        /// Under the same ceilings, which hold the average and the spawn tick: its p99 is over a rendered frame and has no
        /// ceiling. Prints the path requests with their closed cells and reasons, how often the rats' lines opened and
        /// closed, the slowest ticks with their requests, the arrows in the air and the chasers.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_WithBows_TickUnderCeiling()
        {
            var run = new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize, walled: true, provoked: true, arms: Bows());

            double millisecondsPerTick = run.Measure();

            Print("12 walled locations with bows", run, millisecondsPerTick);
            PrintRequests(run);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.Flying.Average(), Is.GreaterThan(FewestCrowdArrows), "arrows in the air");
            Assert.That(run.FarChasers.Average(), Is.GreaterThan(FewestFarChasers), "enemies walking after an attacker beyond their aggro range");
            Assert.That(run.Reasons.Sum(tick => tick.IntervalProgressing), Is.Zero, "searches of units that got on toward a standing target");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// A walled crowd of many fighters in melee and with bows, then the crowd of
        /// <see cref="WalledLocations_500Units_WithBows_TickUnderCeiling"/>, each run system by system: where the average tick's time
        /// goes, that of the slowest ticks (<see cref="SlowestTicks"/>), and what the systems that shots add work to take. Only
        /// the first two are the same crowd.
        /// </summary>
        [Test]
        public void WalledLocations_ArchersAgainstMelee_BySystem_Printed()
        {
            var runs = new[]
            {
                (Name: "melee", Run: new CrowdRun(12, EnemiesPerArcherLocation, ArchersPerLocation, _locationSize, walled: true), Archers: false),
                (Name: "with bows", Run: new CrowdRun(12, EnemiesPerArcherLocation, ArchersPerLocation, _locationSize, walled: true, arms: Bows()), Archers: true),
                (Name: "with bows, few archers and every rat provoked", Run: new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize, walled: true, provoked: true, arms: Bows()), Archers: true),
            };
            foreach (var (name, run, archers) in runs)
            {
                var splits = new List<Dictionary<string, double>>();

                double millisecondsPerTick = run.Measure(splits);
                var average = Sum(splits);
                int[] slowest = run.SlowestFirst.Take(SlowestTicks).ToArray();
                var slow = Sum(slowest.Select(tick => splits[tick]));

                Print($"12 walled locations by system, {name} (jobs completed after each system, so slower than a plain tick)", run, millisecondsPerTick);
                PrintRequests(run);
                TestContext.WriteLine($"[Stress]   average ms per tick: {Split(average, MeasuredTicks)}; of it {Shooting(average, MeasuredTicks)}");
                TestContext.WriteLine($"[Stress]   average ms per slow tick (the {slowest.Length} slowest): {Split(slow, slowest.Length)}; of it {Shooting(slow, slowest.Length)}");
                Assert.That(run.Flying.Max(), archers ? Is.GreaterThan(0) : Is.Zero, "arrows fly only with bows");
                run.AssertTanksFoughtThroughout();
            }
        }

        /// <summary>
        /// The first two crowds of <see cref="WalledLocations_ArchersAgainstMelee_BySystem_Printed"/> on autobattle and under manual
        /// control with the auto-attack on, and the one with bows holding its place: what characters without autobattle cost beside
        /// those with it.
        /// </summary>
        [Test]
        public void AutoAttackCrowds_BySystem_Printed()
        {
            var rows = new[]
            {
                (Name: "melee, autobattle", Arms: new CrowdArms()),
                (Name: "melee, auto-attack", Arms: new CrowdArms { IsManual = true }),
                (Name: "bows, autobattle", Arms: Bows()),
                (Name: "bows, auto-attack", Arms: Bows(isManual: true)),
                (Name: "bows, auto-attack holding the place", Arms: Bows(isManual: true, isHoldingPlace: true)),
            };
            foreach (var (name, arms) in rows)
            {
                var run = new CrowdRun(12, EnemiesPerArcherLocation, ArchersPerLocation, _locationSize, walled: true, arms: arms);
                var splits = new List<Dictionary<string, double>>();

                double millisecondsPerTick = run.Measure(splits);
                int[] slowest = run.SlowestFirst.Take(SlowestTicks).ToArray();
                var slow = Sum(slowest.Select(tick => splits[tick]));

                Print($"12 walled locations by system, {name} (jobs completed after each system, so slower than a plain tick)", run, millisecondsPerTick);
                PrintRequests(run);
                TestContext.WriteLine($"[Stress]   {run.DescribeAutoAttacks()}");
                TestContext.WriteLine($"[Stress]   average ms per tick: {Split(Sum(splits), MeasuredTicks)}");
                TestContext.WriteLine($"[Stress]   average ms per slow tick (the {slowest.Length} slowest): {Split(slow, slowest.Length)}");
                Assert.That(run.Flying.Max(), arms.IsShooting ? Is.GreaterThan(0) : Is.Zero, "arrows fly only with bows");
                if (!arms.IsManual)
                {
                    run.AssertTanksFoughtThroughout();
                    continue;
                }

                run.AssertTanksSurvived();
                run.AssertManual();
                Assert.That(run.BasicAttacks, Is.Positive, "tanks attacked by themselves");
                if (!arms.IsHoldingPlace)
                {
                    Assert.That(run.AutoTargets.Average(), Is.GreaterThan(12 * ArchersPerLocation / 2), "tanks with a target of their own");
                }
            }
        }

        /// <summary>
        /// The walled crowd with the shipped area skills, every tank looping Blade storm, which spins twice: half of them use Cleave
        /// with an axe, the others Double strike with a sword, skipping the Cleave on their bar, among rats that outlive several
        /// blows. Prints what landed and the slowest ticks with their damage requests.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_AreaSkills_TickUnderCeiling()
        {
            var run = AreaCrowd();

            double millisecondsPerTick = run.Measure();

            Print("12 walled locations with area skills", run, millisecondsPerTick);
            PrintAreaHits(run);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(FewestAreas), "areas landed");
            Assert.That(run.AreaHits.HitsBeyondOne, Is.GreaterThan(FewestHitsBeyondOne), "enemies hit by the areas beyond one each");
            Assert.That(run.SecondSpins, Is.GreaterThan(FewestSecondSpins), "second spins hit somebody");
            Assert.That(run.SecondStrikes, Is.GreaterThan(FewestSecondStrikes), "second blows of Double strike landed");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The walled crowd with bleeding, poison and burning on every rat, which are renewed or refused again and again, both
        /// asserted in every tick. All damage over time hits on the same ticks, so those are printed apart: they carry the hits
        /// of the whole crowd. Printed once more system by system, the ticks with hits and the others.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_DamageOverTime_TickUnderCeiling()
        {
            var run = WoundedCrowd();

            double millisecondsPerTick = run.Measure();

            Print("12 walled locations with three damages over time on every rat", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.Wounds.Describe(run.TickMs)}");
            PrintRequests(run);
            var bySystem = WoundedCrowd();
            var splits = new List<Dictionary<string, double>>();
            Print("by system (jobs completed after each system, so slower than a plain tick)", bySystem, bySystem.Measure(splits));
            foreach (var ticks in splits.Select((split, tick) => (Split: split, HasHits: bySystem.Wounds.Hits[tick] > 0)).GroupBy(entry => entry.HasHits, entry => entry.Split))
            {
                TestContext.WriteLine($"[Stress]   average ms per tick {(ticks.Key ? "with" : "without")} hits of damage over time: {Split(Sum(ticks), ticks.Count())}");
            }

            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.Wounds.Held.Average(), Is.GreaterThan(FewestWounds), "effects held after a tick");
            Assert.That(run.Wounds.Hits.Max(), Is.GreaterThan(FewestWounds), "hits in one tick");
            Assert.That(run.Wounds.Refused.Min(), Is.GreaterThan(0), "applications refused in a tick");
            Assert.That(run.Wounds.Replacing.Min(), Is.GreaterThan(0), "applications that replaced one in a tick");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The bursting crowd with as many units, nearly half of them tanks, whose auto-attack is off (Plan 07 M2
        /// Task 1): each of their decisions also looks for the reach they wait at, and with bows for a clear line. Few tanks
        /// would hide that cost behind the rats'.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_BurstingShotsHeldBack_TickUnderCeiling()
        {
            var run = BurstingCrowd(ArchersPerLocation, isAutoAttackOff: true, EnemiesPerArcherLocation);

            double millisecondsPerTick = run.Measure();

            Print($"12 walled locations with bursting shots, {ArchersPerLocation} tanks each, auto-attack off", run, millisecondsPerTick);
            PrintAreaHits(run);
            PrintRequests(run);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.BasicAttacks, Is.Zero, "no tank shot its basic attack");
            Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(FewestHeldBackBursts), "shots burst");
            Assert.That(run.AreaHits.HitsBeyondOne, Is.GreaterThan(FewestHeldBackHitsBeyondOne), "enemies hit by the bursts beyond one each");
            Assert.That(run.Flying.Average(), Is.GreaterThan(FewestHeldBackArrows), "arrows in the air");
            Assert.That(run.FarChasers.Average(), Is.GreaterThan(FewestHeldBackFarChasers), "enemies walking after an attacker beyond their aggro range");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The walled crowd with spear and shield in every tank's hands, in Bulwark, every second one looping Shield wall. It measures
        /// a crowd with a toggle and that buff: less than one hit a tick lands on a tank, so the roll for a block is loaded by
        /// <see cref="WalledLocations_500Units_ShieldsAgainstBows_TickUnderCeiling"/>. Prints the hits, the rolls and the blocks, then the
        /// crowd system by system beside one without shields, in Bulwark too. The two are different fights, since a block changes who
        /// lives and what is drawn from the random: their difference is not the cost of a block.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_Shields_TickUnderCeiling()
        {
            MeasureShields("12 walled locations with shields", isShotAt: false, FewestBlocks);
        }

        /// <summary>
        /// The crowd of <see cref="WalledLocations_500Units_Shields_TickUnderCeiling"/> shot at as in
        /// <see cref="WalledLocations_500Units_WithBows_TickUnderCeiling"/>: every rat provoked, every second one with a bow, so
        /// arrows are blocked too. Of the two this is the one that loads the roll for a block, with many hits in every tick.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_ShieldsAgainstBows_TickUnderCeiling()
        {
            var run = MeasureShields("12 walled locations with shields against bows", isShotAt: true, FewestBlocksOfTheShotAt);

            Assert.That(run.Blocks.BlockedShots.Sum(), Is.GreaterThan(FewestBlockedArrows), "arrows blocked");
        }

        /// <summary>
        /// What the auto-attack off costs, system by system, with <see cref="ManyTanks"/> tanks a location: the swords
        /// and the bursting bows, whose reach needs a line to check, each with the setting on and off.
        /// </summary>
        [Test]
        public void HeldBackCrowds_BySystem_Printed()
        {
            foreach (bool isAutoAttackOff in new[] { false, true })
            {
                foreach (var (name, run) in new[] { ("area skills", AreaCrowd(ManyTanks, isAutoAttackOff)), ("bursting shots", BurstingCrowd(ManyTanks, isAutoAttackOff)) })
                {
                    var splits = new List<Dictionary<string, double>>();

                    double millisecondsPerTick = run.Measure(splits);
                    var average = Sum(splits);

                    Print($"by system: 12 walled locations, {ManyTanks} tanks each, {name}, auto-attack {(isAutoAttackOff ? "off" : "on")} (jobs completed after each system, so slower than a plain tick)", run, millisecondsPerTick);
                    TestContext.WriteLine($"[Stress]   {run.BasicAttacks} basic attacks; average ms per tick: {Split(average, MeasuredTicks)}; of it {Striking(average, MeasuredTicks)}");
                    Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(0), "areas landed");
                    Assert.That(run.BasicAttacks > 0, Is.EqualTo(!isAutoAttackOff), name);
                }
            }
        }

        /// <summary>
        /// Many mages (Plan 07 M2): with a two-handed staff every tank loops Ice spikes, Ring of frost and the long casts,
        /// Fireball that sets on fire and Meteor, each as soon as it can, so spikes fly and areas land all the time.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_Mages_TickUnderCeiling()
        {
            var run = MageCrowd();

            double millisecondsPerTick = run.Measure();

            Print($"12 walled locations of mages, {ManyTanks} each", run, millisecondsPerTick);
            PrintAreaHits(run);
            TestContext.WriteLine($"[Stress]   {run.Spikes} ice spikes launched, {run.Burns} hits of burning, projectiles in the air {run.Flying.Average():F2} (most {run.Flying.Max()})");
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.Spikes, Is.GreaterThan(FewestSpikes), "ice spikes launched");
            Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(FewestMageAreas), "areas landed");
            Assert.That(run.Burns, Is.GreaterThan(FewestBurns), "Fireball set enemies on fire");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>The same crowd system by system: what the mages' skills cost.</summary>
        [Test]
        public void MageCrowd_BySystem_Printed()
        {
            var run = MageCrowd();
            var splits = new List<Dictionary<string, double>>();

            double millisecondsPerTick = run.Measure(splits);

            Print($"by system: 12 walled locations of mages, {ManyTanks} each (jobs completed after each system, so slower than a plain tick)", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   average ms per tick: {Split(Sum(splits), MeasuredTicks)}; of it {TimesOf(new[] { nameof(EffectLaunchSystem), nameof(ProjectileFlightSystem), nameof(SkillImpactSystem) }, Sum(splits), MeasuredTicks)}");
            Assert.That(run.Spikes, Is.GreaterThan(0), "ice spikes launched");
        }

        /// <summary>
        /// The crowd of <see cref="WalledLocations_500Units_WithBows_TickUnderCeiling"/> whose tanks also loop Power shot with
        /// Bursting shot known, so shots burst among the rats that chase them; the rats are tougher, so that as many
        /// still chase. Prints the bursts, their hits and the slowest ticks with their damage requests (the provoked rats'
        /// scratches among them).
        /// </summary>
        [Test]
        public void WalledLocations_500Units_BurstingShots_TickUnderCeiling()
        {
            var run = BurstingCrowd();

            double millisecondsPerTick = run.Measure();

            Print("12 walled locations with bursting shots", run, millisecondsPerTick);
            PrintAreaHits(run);
            PrintRequests(run);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(FewestBursts), "shots burst");
            Assert.That(run.AreaHits.HitsBeyondOne, Is.GreaterThan(FewestBurstHitsBeyondOne), "enemies hit by the bursts beyond one each");
            Assert.That(run.Flying.Average(), Is.GreaterThan(FewestBurstingCrowdArrows), "arrows in the air");
            Assert.That(run.FarChasers.Average(), Is.GreaterThan(FewestBurstingFarChasers), "enemies walking after an attacker beyond their aggro range");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>The three area crowds system by system: where the average tick's time goes and that of the slowest ticks.</summary>
        [Test]
        public void AreaSkillCrowds_BySystem_Printed()
        {
            foreach (var (name, run) in new[] { ("12 walled locations, area skills", AreaCrowd()), ("12 walled locations, bursting shots", BurstingCrowd()), ("1 crowded location, area skills", DenseAreaCrowd()) })
            {
                var splits = new List<Dictionary<string, double>>();

                double millisecondsPerTick = run.Measure(splits);
                var average = Sum(splits);
                int[] slowest = run.SlowestFirst.Take(SlowestTicks).ToArray();
                var slow = Sum(slowest.Select(tick => splits[tick]));

                Print($"by system: {name} (jobs completed after each system, so slower than a plain tick)", run, millisecondsPerTick);
                PrintAreaHits(run);
                TestContext.WriteLine($"[Stress]   average ms per tick: {Split(average, MeasuredTicks)}; of it {Striking(average, MeasuredTicks)}");
                TestContext.WriteLine($"[Stress]   average ms per slow tick (the {slowest.Length} slowest): {Split(slow, slowest.Length)}; of it {Striking(slow, slowest.Length)}");
                Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(0), "areas landed");
                run.AssertTanksFoughtThroughout();
            }
        }

        /// <summary>
        /// The walled crowd of many tanks that all raise their dead, with the skill and with the scroll, while one or two of
        /// every group lie dead most of the time (<see cref="CrowdFalls"/>): in half of the locations in the middle of the fight, in
        /// the other half behind a wall with no rat near, so that the raisers walk there. Every decision of a ready raiser asks
        /// for each member's body and who raises it already. Prints then the same crowd with nobody raising, in which nobody dies or
        /// rises any more, so the difference is the whole cycle of deaths and raising, not the search alone; and one group of 50 with 10 bodies that loops the healer's heal too, the longest such searches (members by
        /// bodies by raisers); no ceiling holds these two.
        /// </summary>
        [Test]
        public void WalledLocations_500Units_Raisers_TickUnderCeiling()
        {
            var run = RaiserCrowd();

            double millisecondsPerTick = run.Measure();

            Print($"{RaiserLocations} walled locations of raisers", run, millisecondsPerTick);
            PrintFalls(run);

            var idle = RaiserCrowd(loopsRaising: false);
            Print($"{RaiserLocations} walled locations of {IdleRaisers}", idle, idle.Measure());
            PrintFalls(idle);

            var one = OneGroupOfRaisers();
            Print($"1 walled location, one group of {OneGroupMembers} raisers and healers with {OneGroupBodies} bodies", one, one.Measure());
            PrintFalls(one);

            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            AssertRaised(run);
            Assert.That(run.Falls.NearRises.Sum(), Is.GreaterThan(FewestNearRises), "members raised in the fight");
            Assert.That(run.Falls.FarRises.Sum(), Is.GreaterThan(FewestFarRises), "members raised behind the wall");
            Assert.That(run.Falls.FarWalkers.Average(), Is.GreaterThan(FewestFarWalkers), "raisers walking to a body behind the wall");
            Assert.That(run.Falls.Waiting.Average(), Is.GreaterThan(FewestWaitingRaisers), "raisers waiting while another raises");
            Assert.That(run.Falls.GroupsWithBodies.Min(), Is.AtLeast(FewestGroupsWithBodies), "groups with a body lying, in every tick");
            for (int location = 0; location < RaiserLocations; location++)
            {
                Assert.That(run.ExperienceGainedIn(location), run.Falls.IsFar(location) ? Is.Zero : Is.GreaterThan(0L), $"experience gained in location {location}");
            }

            AssertNobodyRaised(idle);
            AssertRaised(one);
            Assert.That(one.Falls.Lying.Max(), Is.EqualTo(OneGroupBodies), "bodies lying in the one group at once");
            Assert.That(one.Falls.Heals.Sum(), Is.GreaterThan(0), "members healed in the one group");
        }

        /// <summary>
        /// The provoked walled crowd whose tanks loop the taunt so often that they take the rats over from each other: all the
        /// rats of a location press on its tanks, and many turn around at once, each asking a new path in the
        /// tick after the taunt. In the first location two of the tanks walk up and down and taunt by hand
        /// (<see cref="WalkingTaunters"/>). The first measured ticks are the rats' approach, whose long searches make the p99 and the
        /// worst tick; so the settled ticks (<see cref="CrowdRun.SettledTicks"/>) are printed by themselves too, and so is the same
        /// crowd that never taunts, to compare with. Prints also the taunted, the path requests, the tick in which the most
        /// turned, and the tick in which the most taunts landed at once with the next, in which several waves of taunts overlap
        /// (<see cref="BigField_LongWaysRound_Printed"/> shows one alone).
        /// </summary>
        [Test]
        public void WalledLocations_500Units_Taunters_TickUnderCeiling()
        {
            var run = TauntingCrowd();

            double millisecondsPerTick = run.Measure();

            Print("12 walled locations of taunters (p99 and worst: approach included)", run, millisecondsPerTick);
            PrintSettled(run);
            PrintTaunts(run);
            PrintRequests(run);

            var idle = TauntingCrowd(loopsTaunt: false);
            Print($"12 walled locations, {IdleTaunters} (p99 and worst: approach included)", idle, idle.Measure());
            PrintSettled(idle);
            PrintRequests(idle);

            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.Taunts.Taunted.Average(), Is.GreaterThan(FewestTaunted), "enemies taunted at a time");
            Assert.That(run.Taunts.Walking.Average(), Is.GreaterThan(FewestWalkingToTaunter), "taunted enemies walking to their taunter");
            Assert.That(run.Taunts.WalkingAfterWalker.Average(), Is.GreaterThan(FewestWalkingAfterWalker), "taunted enemies walking after a taunter that walks");
            Assert.That(run.Taunts.TakenOver.Sum(), Is.GreaterThan(FewestTakenOver), "enemies one taunter took over from another");
            run.AssertTanksFoughtThroughout();
            Assert.That(idle.Taunts.Landed.Sum(), Is.Zero, "nobody taunts in the crowd to compare with");
            idle.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The raisers', the same crowd's with nobody raising, the one large group's, the taunters' and the same
        /// crowd's that never taunts, system by system: the average tick, the slowest ones (of the last two only settled ones, since
        /// the slowest of all are the approach's) and, for the taunters, the one in which the most enemies turned.
        /// </summary>
        [Test]
        public void RaisersAndTaunters_BySystem_Printed()
        {
            int taunted = 0;
            foreach (var (name, run) in new[] { ("raisers", RaiserCrowd()), (IdleRaisers, RaiserCrowd(loopsRaising: false)), ($"one group of {OneGroupMembers} raisers and healers", OneGroupOfRaisers()), ("taunters", TauntingCrowd()), (IdleTaunters, TauntingCrowd(loopsTaunt: false)) })
            {
                var splits = new List<Dictionary<string, double>>();

                double millisecondsPerTick = run.Measure(splits);
                var average = Sum(splits);
                bool isSettled = run.Taunts.Taunted.Count > 0;
                int[] slowest = (isSettled ? run.SettledSlowestFirst : run.SlowestFirst).Take(SlowestTicks).ToArray();
                var slow = Sum(slowest.Select(tick => splits[tick]));

                Print($"by system: walled locations, {name} (jobs completed after each system, so slower than a plain tick{(isSettled ? "; p99 and worst: approach included" : string.Empty)})", run, millisecondsPerTick);
                TestContext.WriteLine($"[Stress]   average ms per tick: {Split(average, MeasuredTicks)}; of it {Raising(average, MeasuredTicks)}");
                TestContext.WriteLine($"[Stress]   average ms per slow tick (the {slowest.Length} slowest{(isSettled ? $" of the settled last {CrowdRun.SettledTicks}" : string.Empty)}): {Split(slow, slowest.Length)}; of it {Raising(slow, slowest.Length)}");
                if (!isSettled)
                {
                    PrintFalls(run);
                    Assert.That(run.Falls.Lying.Sum(), Is.GreaterThan(0), "bodies lay");
                    continue;
                }

                PrintSettled(run);
                if (run.Taunts.Landed.Sum() == 0)
                {
                    continue;
                }

                PrintTaunts(run);
                int turned = run.Taunts.MostTurnedTick;
                TestContext.WriteLine($"[Stress]   the tick in which the most turned by system: {Split(splits[turned], 1)}; of it {Raising(splits[turned], 1)}");
                taunted += run.Taunts.Walking.Sum();
            }

            Assert.That(taunted, Is.GreaterThan(0), "taunted enemies walked to their taunter");
        }

        [Test]
        public void OneCrowdedLocation_200Units_TickUnderCeiling()
        {
            var run = new CrowdRun(1, enemiesPerLocation: 192, tanksPerLocation: 8, _locationSize);

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location", run, millisecondsPerTick);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The same crowd with a sword in each hand of every tank, so each basic attack is two blows, and rats that outlive the first.
        /// Then once more with tanks that parry nearly every blow and nearly always strike back.
        /// </summary>
        [Test]
        public void OneCrowdedLocation_200Units_TwoSwords_TickUnderCeiling()
        {
            var run = new CrowdRun(1, enemiesPerLocation: 192, tanksPerLocation: 8, _locationSize, arms: new CrowdArms { Weapon = "iron_sword", IsPair = true, RatMaxHp = 100 });

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location with two swords", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.BasicAttacks} blows begun, {run.SecondBlows} second ones landed");
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SecondBlows, Is.GreaterThan(FewestSecondBlows), "second blows of the pairs landed");
            Assert.That(run.Parries.Parries.Sum(), Is.Zero, "nobody knows Parry");
            run.AssertTanksFoughtThroughout();

            var parrying = new CrowdRun(1, enemiesPerLocation: 192, tanksPerLocation: 8, _locationSize, arms: new CrowdArms { Weapon = "iron_sword", IsPair = true, IsParrying = true, RatMaxHp = 100 });

            millisecondsPerTick = parrying.Measure();

            Print("1 crowded location with two swords that parry", parrying, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {parrying.Parries.Describe()}; {parrying.BasicAttacks} blows begun, {parrying.SecondBlows} second ones landed");
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(parrying.Parries.Parries.Sum(), Is.GreaterThan(math.max(FewestParries, parrying.Parries.Expected / 2)), "blows parried");
            Assert.That(parrying.Parries.Counters.Sum(), Is.GreaterThan(FewestCounters), "counters struck");
            parrying.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The one crowded location with the tanks of the area crowd: the most enemies around each of them, so the most damage
        /// requests an area.
        /// </summary>
        [Test]
        public void OneCrowdedLocation_200Units_AreaSkills_TickUnderCeiling()
        {
            var run = DenseAreaCrowd();

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location with area skills", run, millisecondsPerTick);
            PrintAreaHits(run);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(FewestDenseAreas), "areas landed");
            Assert.That(run.AreaHits.HitsBeyondOne, Is.GreaterThan(FewestDenseHitsBeyondOne), "enemies hit by the areas beyond one each");
            Assert.That(run.SecondSpins, Is.GreaterThan(FewestDenseSecondSpins), "second spins hit somebody");
            Assert.That(run.SecondStrikes, Is.GreaterThan(FewestDenseSecondStrikes), "second blows of Double strike landed");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The same crowd with all its rats in one clan: every blow calls those near its target that have no other
        /// attacker (<see cref="CrowdRun.ClanCalls"/>). Printed once more system by system, with what the calls themselves take
        /// (<see cref="CallForHelpSystem"/>).
        /// </summary>
        [Test]
        public void OneCrowdedLocation_200Units_OneClan_TickUnderCeiling()
        {
            var run = DenseAreaCrowd(areRatsOneClan: true);

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location of one clan with area skills", run, millisecondsPerTick);
            PrintAreaHits(run);
            TestContext.WriteLine($"[Stress]   {run.ClanCalls.Describe()}");
            var bySystem = DenseAreaCrowd(areRatsOneClan: true);
            var splits = new List<Dictionary<string, double>>();
            Print("by system (jobs completed after each system, so slower than a plain tick)", bySystem, bySystem.Measure(splits));
            double[] calls = splits.Select(split => split.Single(entry => entry.Key.Split('.').Last() == nameof(CallForHelpSystem)).Value).ToArray();
            TestContext.WriteLine($"[Stress]   average ms per tick: {Split(Sum(splits), MeasuredTicks)}; {nameof(CallForHelpSystem)} {calls.Average():F4}, at most {calls.Max():F4}");
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.AreaHits.HitsBeyondOne, Is.GreaterThan(FewestDenseHitsBeyondOne), "enemies hit by the areas beyond one each");
            Assert.That(run.ClanCalls.Told.Sum(), Is.GreaterThan(FewestToldRats), "rats told of an attack on another");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The same crowded location with staffs, every tank looping the force wave: the crowd around each is thrown back again
        /// and again, into the others, and walks up anew.
        /// </summary>
        [Test]
        public void OneCrowdedLocation_200Units_ForceWaves()
        {
            var run = new CrowdRun(1, enemiesPerLocation: 192, tanksPerLocation: 8, _locationSize, arms: Staffs());

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location with force waves", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   waves {run.AreaHits.Areas.Sum()}; {run.Pushes.Describe()}");
            // Whoever a wave threw back searches a way again, many in one tick.
            PrintRequests(run);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.AreaHits.Areas.Sum(), Is.GreaterThan(FewestForceWaves), "waves landed");
            Assert.That(run.Pushes.Started.Sum(), Is.GreaterThan(FewestPushes), "pushes started");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// One location with as many units, wide enough that the next enemy mostly stands farther off than the charge's minimum:
        /// warriors that run at one after another, through whoever is in between.
        /// </summary>
        [Test]
        public void OneCrowdedLocation_200Units_Charges()
        {
            var run = new CrowdRun(1, enemiesPerLocation: 192, tanksPerLocation: 8, new int2(ChargeFieldSize, ChargeFieldSize), arms: Chargers());

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location with charges", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.Charges.Describe()}");
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.Charges.Started.Sum(), Is.GreaterThan(FewestCharges), "charges started");
            Assert.That(run.Charges.Landed.Sum(), Is.GreaterThan(FewestChargeBlows), "their blows landed");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The same location whose rats, all provoked, charge at the warriors: whoever can't reach one through the others starts
        /// another charge as soon as it is ready. Then the same crowd system by system.
        /// </summary>
        [Test]
        public void OneCrowdedLocation_200Units_EnemiesCharge()
        {
            var run = EnemyChargers();

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location whose enemies charge", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.Charges.Describe()}");
            var bySystem = EnemyChargers();
            var splits = new List<Dictionary<string, double>>();
            Print("by system (jobs completed after each system, so slower than a plain tick)", bySystem, bySystem.Measure(splits));
            var average = Sum(splits);
            TestContext.WriteLine($"[Stress]   average ms per tick: {Split(average, MeasuredTicks)}; of it {Charging(average, MeasuredTicks)}");
            Assert.That(millisecondsPerTick, Is.LessThan(EnemyChargeTickCeilingMs));
            Assert.That(run.Charges.Started.Sum(), Is.GreaterThan(FewestEnemyCharges), "charges started");
            Assert.That(run.Charges.Landed.Sum(), Is.GreaterThan(FewestEnemyChargeBlows), "their blows landed");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// The same charging rats, each at the farthest tank it covers. In the open field the first sweep finds its way clear, so this
        /// measures the query, the sort and one sweep a choice, not a search past tanks behind walls.
        /// </summary>
        [Test]
        public void OneCrowdedLocation_200Units_EnemiesLeapAtTheFarthest()
        {
            var run = EnemyChargers(areAtTheFarthest: true);

            double millisecondsPerTick = run.Measure();

            Print("1 crowded location whose enemies leap at the farthest", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.Charges.Describe()}");
            Assert.That(millisecondsPerTick, Is.LessThan(FarthestLeapTickCeilingMs));
            Assert.That(run.Charges.Started.Sum(), Is.GreaterThan(FewestFarthestLeaps), "leaps started");
            Assert.That(run.Charges.Landed.Sum(), Is.GreaterThan(FewestFarthestLeapBlows), "their blows landed");
            run.AssertTanksFoughtThroughout();
        }

        /// <summary>
        /// One walled location where a single large group charges, the most charges at a time among walls and one another: the
        /// tick under the ceiling, then the same crowd system by system. Whether each tank fought can't be told by its experience,
        /// as in the other crowds: a rat's is less than one point for each of the 50, so all of it goes to the first. The test
        /// asks that every tank survived and that the group kept killing.
        /// </summary>
        [Test]
        public void WalledLocation_OneGroupOf50Chargers_TickUnderCeiling()
        {
            var run = OneGroupOfChargers();

            double millisecondsPerTick = run.Measure();

            Print($"1 walled location, one group of {OneGroupMembers} chargers", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.Charges.Describe()}");

            var bySystem = OneGroupOfChargers();
            var splits = new List<Dictionary<string, double>>();
            double slowerMillisecondsPerTick = bySystem.Measure(splits);
            var average = Sum(splits);
            int[] slowest = bySystem.SlowestFirst.Take(SlowestTicks).ToArray();
            var slow = Sum(slowest.Select(tick => splits[tick]));
            Print($"by system: 1 walled location, one group of {OneGroupMembers} chargers (jobs completed after each system, so slower than a plain tick)", bySystem, slowerMillisecondsPerTick);
            TestContext.WriteLine($"[Stress]   average ms per tick: {Split(average, MeasuredTicks)}; of it {Charging(average, MeasuredTicks)}");
            TestContext.WriteLine($"[Stress]   average ms per slow tick (the {slowest.Length} slowest): {Split(slow, slowest.Length)}; of it {Charging(slow, slowest.Length)}");
            TestContext.WriteLine($"[Stress]   experience gained by the group: {run.ExperienceGainedIn(0)}, in the run split by system {bySystem.ExperienceGainedIn(0)}");

            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.Charges.Started.Sum(), Is.GreaterThan(FewestGroupCharges), "charges started");
            Assert.That(run.Charges.Landed.Sum(), Is.GreaterThan(FewestGroupChargeBlows), "their blows landed");
            foreach (var crowd in new[] { run, bySystem })
            {
                crowd.AssertTanksSurvived();
                Assert.That(crowd.ExperienceGainedIn(0), Is.GreaterThan(FewestGroupExperience), "the group kept killing");
            }
        }

        /// <summary>
        /// One walled location whose 50 tanks are one group of Clerics, the most members by casters: each loops Group heal,
        /// Renewal before Heal, Mana transfer and both blessings, while the group is short of mana and then of health
        /// (<see cref="CrowdCare"/>). The tick under the ceiling; then the same crowd system by system, each stage apart. A rat's
        /// experience is too little for 50, as in <see cref="WalledLocation_OneGroupOf50Chargers_TickUnderCeiling"/>.
        /// </summary>
        [Test]
        public void WalledLocation_OneGroupOf50Clerics_TickUnderCeiling()
        {
            var run = OneGroupOfClerics();

            double millisecondsPerTick = run.Measure();

            Print($"1 walled location, one group of {OneGroupMembers} Clerics", run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.Care.Describe()}");

            var bySystem = OneGroupOfClerics();
            var splits = new List<Dictionary<string, double>>();
            double slowerMillisecondsPerTick = bySystem.Measure(splits);
            var average = Sum(splits);
            Print($"by system: 1 walled location, one group of {OneGroupMembers} Clerics (jobs completed after each system, so slower than a plain tick)", bySystem, slowerMillisecondsPerTick);
            TestContext.WriteLine($"[Stress]   average ms per tick: {Split(average, MeasuredTicks)}; of it {Caring(average, MeasuredTicks)}");
            foreach (CrowdCare.Stage stage in Enum.GetValues(typeof(CrowdCare.Stage)))
            {
                int[] ticks = run.Care.TicksOf(stage);
                int worst = ticks.OrderByDescending(tick => bySystem.TickMs[tick]).First();
                TestContext.WriteLine($"[Stress]   {run.Care.DescribeStage(stage, run.TickMs)}");
                TestContext.WriteLine($"[Stress]     by system: {Caring(Sum(ticks.Select(tick => splits[tick])), ticks.Length)}; its slowest tick there, {worst}, {bySystem.TickMs[worst]:F3} ms: {Split(splits[worst], 1)}; of it {Caring(splits[worst], 1)}");
            }

            int mostHeals = bySystem.Care.Heals.IndexOf(bySystem.Care.Heals.Max());
            TestContext.WriteLine($"[Stress]   the tick with the most heals by system, {mostHeals} with {bySystem.Care.Heals[mostHeals]}: {Caring(splits[mostHeals], 1)}");

            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            foreach (var crowd in new[] { run, bySystem })
            {
                AssertCared(crowd);
            }
        }

        [Test]
        public void Scaling_Printed()
        {
            foreach (int locationCount in new[] { 3, 6, 12 })
            {
                var run = new CrowdRun(locationCount, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize);

                double millisecondsPerTick = run.Measure();

                Print($"{locationCount} locations (scaling)", run, millisecondsPerTick);
                run.AssertTanksFoughtThroughout();
            }
        }

        /// <summary>
        /// The shipped field (Large maps Task 10) with the shipped config: every zone full, four groups of four sturdy warriors
        /// fighting in a rat zone, two wolf zones and a bandit zone, and four walkers ordered across the map every 50 ticks
        /// (long paths, partial paths).
        /// </summary>
        [Test]
        public void BigField_FourGroups_TickUnderCeiling()
        {
            // The measured ticks start on a walk order tick (WarmUpTicks is a multiple of OrderIntervalTicks).
            Assert.That(WarmUpTicks % BigFieldRun.OrderIntervalTicks, Is.Zero, "the measured ticks start on a walk order tick");
            using var run = new BigFieldRun();
            run.Run(WarmUpTicks);
            run.RememberExperience();

            var ticks = run.Measure(MeasuredTicks);

            TestContext.WriteLine($"[Stress] big field ({run.Describe()}): {ticks.Describe()}, spawn tick {run.SpawnTickMs:F3} ms; living enemies in the field during the measured ticks: fewest {ticks.LivingEnemies.Min()}, average {ticks.LivingEnemies.Average():F1}; {run.DescribeShots()}");
            TestContext.WriteLine($"[Stress]   {ticks.DescribeSearches(SlowestTicks)}; {ticks.DescribeMostCells()}; {run.Memory.Describe()}");
            Assert.That(ticks.AverageMs, Is.LessThan(TickCeilingMs));
            Assert.That(ticks.WorstMs, Is.LessThan(BigFieldWorstTickCeilingMs), "the worst tick");
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.SpawnedEnemies, Is.EqualTo(run.ZoneEnemies), "every zone filled on the first tick");
            Assert.That(ticks.Searches.Sum(tick => tick.Searches), Is.GreaterThan(0), "units searched paths");
            run.AssertFightersFoughtThroughout();
        }

        /// <summary>
        /// The big field of <see cref="BigField_FourGroups_TickUnderCeiling"/> with every character's skill bar full of looped
        /// slots (M2 Task 2): holy_bolt, bound here to spears, which nobody holds, then battle_cry, second_wind,
        /// rage_potion (none drops in the field, so none is held) and heal_potion (bandits may drop it, so a fighter may pick
        /// some up), over and over, so most decisions ask SkillUsability of every slot. The shipped costs and regeneration
        /// shares make mana move in it (M4 Task 3): the fighters spend and regain some while it is measured, and every
        /// second one starts the measured ticks almost out of it, the usual state of looped skills in long play. Under the same
        /// ceilings; at the end of the run no fighter's last attempt was a slot refused for its requirements or its mana.
        /// </summary>
        [Test]
        public void BigField_FullLoopedBars_TickUnderCeiling()
        {
            Assert.That(WarmUpTicks % BigFieldRun.OrderIntervalTicks, Is.Zero, "the measured ticks start on a walk order tick");
            using var run = new BigFieldRun(fullLoopedBars: true);
            run.Run(WarmUpTicks);
            run.DrainHalfOfTheFighters();
            run.RememberExperience();

            var ticks = run.Measure(MeasuredTicks);

            TestContext.WriteLine($"[Stress] big field, full looped bars ({run.Describe()}): {ticks.Describe()}; the fighters spent {run.ManaSpent:F2} mana and regained {run.ManaRegained:F2}, and were short of mana for a ready skill in {run.ShortOfManaTicks} fighter ticks, and have at least {run.FewestCooldowns} cooldowns each; {run.DescribeShots()}");
            Assert.That(ticks.AverageMs, Is.LessThan(TickCeilingMs));
            Assert.That(ticks.WorstMs, Is.LessThan(BigFieldWorstTickCeilingMs), "the worst tick");
            Assert.That(run.FewestCooldowns, Is.GreaterThan(4), "precondition: more cooldowns than lie in the chunk");
            Assert.That(run.ManaSpent, Is.GreaterThan(0.0), "looped skills with a cost were used");
            Assert.That(run.ManaRegained, Is.GreaterThan(0.0), "mana came back");
            Assert.That(run.ShortOfManaTicks, Is.GreaterThan(0), "some fighter had a skill ready but too little mana for it");
            run.AssertFightersFoughtThroughout();
            run.AssertNoLoopedSlotRefused();
        }

        /// <summary>
        /// The field of <see cref="BigField_FullLoopedBars_TickUnderCeiling"/> with a bow in every hand (M5 Task 5), so the
        /// fighters' basic attack is the bow's shot, asked for its line in every decision, and arrows are in the air. Under
        /// the same ceilings. Prints the path requests by reason too.
        /// </summary>
        [Test]
        public void BigField_Archers_TickUnderCeiling()
        {
            Assert.That(WarmUpTicks % BigFieldRun.OrderIntervalTicks, Is.Zero, "the measured ticks start on a walk order tick");
            using var run = new BigFieldRun(fullLoopedBars: true, archers: true);
            run.Run(WarmUpTicks);
            run.DrainHalfOfTheFighters();
            run.RememberExperience();

            var ticks = run.Measure(MeasuredTicks);

            TestContext.WriteLine($"[Stress] big field, a bow in every hand and full looped bars ({run.Describe()}): {ticks.Describe()}; path requests {ticks.Searches.Sum(tick => tick.Searches)} closing {ticks.Searches.Sum(tick => (long)tick.ClosedCells)} cells in all; arrows in the air after a tick {run.Flying.Average():F2} on average, most {run.Flying.Max()}, some after {run.Flying.Count(flying => flying > 0)} of {MeasuredTicks} ticks; {run.DescribeShots()}");
            TestContext.WriteLine($"[Stress]   path requests by reason, {run.Reasons.Aggregate((sum, tick) => sum.Plus(tick)).DescribeShares()}");
            TestContext.WriteLine($"[Stress]   {ticks.DescribeSearches(SlowestTicks)}");
            TestContext.WriteLine($"[Stress]   {run.Stands.Describe()}");
            Assert.That(ticks.AverageMs, Is.LessThan(TickCeilingMs));
            Assert.That(ticks.WorstMs, Is.LessThan(BigFieldWorstTickCeilingMs), "the worst tick");
            Assert.That(run.Flying.Count(flying => flying > 0), Is.GreaterThan(MeasuredTicks / 10), "arrows were in the air");
            run.AssertFightersFoughtThroughout();
            run.AssertNoLoopedSlotRefused();
        }

        /// <summary>
        /// The big field of <see cref="BigField_FourGroups_TickUnderCeiling"/> with every character in a stance (M4 Task 5):
        /// Berserker and Guard in turn, switched on in the hub at their highest level, so ToggleUpkeepSystem works all 20 every
        /// tick. Every second fighter starts the measured ticks almost out of mana, so its stance falls asleep, and the shipped
        /// regeneration doesn't bring enough back in them to wake it: working and sleeping stances are both measured. Under
        /// the same ceilings.
        /// </summary>
        [Test]
        public void BigField_EveryoneInAStance_TickUnderCeiling()
        {
            Assert.That(WarmUpTicks % BigFieldRun.OrderIntervalTicks, Is.Zero, "the measured ticks start on a walk order tick");
            using var run = new BigFieldRun(everyoneInAStance: true);
            run.Run(WarmUpTicks);
            run.DrainHalfOfTheFighters();
            run.RememberExperience();

            var ticks = run.Measure(MeasuredTicks);

            TestContext.WriteLine($"[Stress] big field, everyone in a stance ({run.Describe()}): {ticks.Describe()}; the fighters' stances worked in {run.StanceAwakeTicks} fighter ticks and slept in {run.StanceAsleepTicks}, the fighters spent {run.ManaSpent:F2} mana and regained {run.ManaRegained:F2}; {run.DescribeShots()}");
            Assert.That(ticks.AverageMs, Is.LessThan(TickCeilingMs));
            Assert.That(ticks.WorstMs, Is.LessThan(BigFieldWorstTickCeilingMs), "the worst tick");
            Assert.That(run.StanceAwakeTicks + run.StanceAsleepTicks, Is.EqualTo(run.FighterCount * MeasuredTicks), "every fighter's stance stayed switched on");
            Assert.That(run.StanceAwakeTicks, Is.GreaterThan(0), "stances worked");
            Assert.That(run.StanceAsleepTicks, Is.GreaterThan(0), "a stance ran out of mana and slept");
            Assert.That(run.ManaSpent, Is.GreaterThan(0.0), "stances drained mana");
            run.AssertFightersFoughtThroughout();
        }

        /// <summary>
        /// The big field with the walled bandit camp between those who want to get at each other
        /// (<see cref="LongWaysRound"/>): bandits taunted from outside the camp, and three free raisers outside with their dead
        /// member inside, all on ways around that close many times the cells of a walled crowd location's. The other three groups
        /// fight on as in <see cref="BigField_FourGroups_TickUnderCeiling"/>; the walkers are the taunters. Printed only, with the
        /// path requests, their closed cells, the slowest ticks and the tick of one taunt with the next, a wave no other one overlaps; that the
        /// ways were long and walked and that the three groups fought on is asserted.
        /// </summary>
        [Test]
        public void BigField_LongWaysRound_Printed()
        {
            using var run = new BigFieldRun(longWaysRound: true);
            run.Run(WarmUpTicks);
            run.RememberExperience();

            var ticks = run.Measure(MeasuredTicks);

            var ways = run.LongWays!;
            TestContext.WriteLine($"[Stress] big field, long ways round the walled bandit camp ({run.SpawnedEnemies} enemies spawned): {ticks.Describe(ways.DescribeTick(ticks.SlowestFirst[0]))}; path requests {ticks.Searches.Sum(tick => tick.Searches)} closing {ticks.Searches.Sum(tick => (long)tick.ClosedCells)} cells in all, most cells in a tick {ticks.Searches.Max(tick => tick.ClosedCells)}, partial paths {ticks.Searches.Sum(tick => tick.PartialPaths)}; {ways.Describe()}");
            TestContext.WriteLine($"[Stress]   {ticks.DescribeSearches(SlowestTicks)}");
            TestContext.WriteLine($"[Stress]   in these ticks: {string.Join("; ", ticks.SlowestFirst.Take(SlowestTicks).Select(tick => $"{tick}: {ways.DescribeTick(tick)}"))}");
            TestContext.WriteLine($"[Stress]   {run.Memory.Describe()}");
            TestContext.WriteLine($"[Stress]   one wave of a taunt, {ways.DescribeWave(ticks.Ms, ticks.Searches)}");
            Assert.That(ticks.Searches.Max(tick => tick.MostClosedCells), Is.GreaterThan(LongWayCells), "a path request around the camp's wall");
            Assert.That(ways.WalkingTaunted, Is.GreaterThan(FewestLongWayTaunted), "taunted bandits on their way");
            Assert.That(ways.WalkingRaisers, Is.GreaterThan(FewestLongWayRaisers), "raisers on their way to the body");
            run.AssertFightersFoughtThroughout();
        }

        /// <summary>
        /// The big field with a full rat zone provoked from the far shore of its stream (<see cref="ZoneRoundTheStream"/>): all 14
        /// rats search the way round in one tick (asserted) and crowd over the bridge, every round again; the four groups fight on.
        /// Under the same ceilings, with the path requests, the slowest ticks and one wave printed. Not the big field's worst tick:
        /// the walkers of <see cref="BigField_FourGroups_TickUnderCeiling"/> close several times as many cells in one. Then a round,
        /// only printed, whose shooter walks along its shore, so the rats search anew each time it is off by RetargetDistance.
        /// </summary>
        [Test]
        public void BigField_ZoneRoundTheStream_TickUnderCeiling()
        {
            using var run = new BigFieldRun(zoneRoundTheStream: true);
            run.Run(WarmUpTicks);
            run.RememberExperience();

            var ticks = run.Measure(MeasuredTicks);

            var zone = run.RoundTheStream!;
            TestContext.WriteLine($"[Stress] big field, a zone provoked from across the stream ({run.SpawnedEnemies} enemies spawned): {ticks.Describe(zone.DescribeTick(ticks.SlowestFirst[0]))}; path requests {ticks.Searches.Sum(tick => tick.Searches)} closing {ticks.Searches.Sum(tick => (long)tick.ClosedCells)} cells in all; {zone.Describe()}");
            TestContext.WriteLine($"[Stress]   {ticks.DescribeSearches(SlowestTicks)}");
            TestContext.WriteLine($"[Stress]   in these ticks: {string.Join("; ", ticks.SlowestFirst.Take(SlowestTicks).Select(tick => $"{tick}: {zone.DescribeTick(tick)}"))}");
            TestContext.WriteLine($"[Stress]   {run.Memory.Describe()}");
            TestContext.WriteLine($"[Stress]   one wave, {zone.DescribeWave(ticks.Ms, ticks.Searches)}");
            Assert.That(ticks.AverageMs, Is.LessThan(TickCeilingMs));
            Assert.That(ticks.WorstMs, Is.LessThan(BigFieldWorstTickCeilingMs), "the worst tick");
            foreach (int wave in zone.Waves)
            {
                Assert.That(ticks.Searches[wave].Searches, Is.GreaterThanOrEqualTo(zone.RatCount), $"all rats search in tick {wave}");
                Assert.That(ticks.Searches[wave].ClosedCells, Is.GreaterThan(zone.RatCount * StreamWayCells), $"their ways round the stream in tick {wave}");
            }

            Assert.That(zone.Walking, Is.GreaterThan(zone.RatCount * MeasuredTicks / 4), "rats on their way");
            Assert.That(zone.FewestArrived, Is.GreaterThan(zone.RatCount * LeastArrivedShare), "rats that got round it");
            run.AssertFightersFoughtThroughout();

            zone.BeginWalkingRound();
            var walking = run.Measure(ZoneRoundTheStream.RoundTicks);
            TestContext.WriteLine($"[Stress]   a round with a shooter that walks along the shore: {walking.Describe(zone.DescribeTick(walking.SlowestFirst[0]))}; {walking.DescribeSearches(SlowestTicks)}; {zone.Describe()}; {run.Memory.Describe(MeasuredTicks)}");
        }

        /// <summary>
        /// The big field with all four groups on autobattle setting out in one tick after targets across the pond and the bandit camp's
        /// wall (<see cref="GroupsRoundObstacles"/>), in every mode; where the way leads out of their search distance they follow by
        /// memory alone: in some ticks a whole group, in defend and focus mostly the leader. With bows they go to a place to shoot from
        /// on their own side instead, and lose it when their target walks away. The walkers stand. Under the same ceilings.
        /// Prints who follows by memory, the path requests by reason, those of members that keep to a walking leader and, from a round
        /// more, measured system by system, where the time goes.
        /// </summary>
        [Test]
        public void BigField_GroupsRoundObstacles_TickUnderCeiling([Values] bool areTargetsWalking, [Values] bool withBows)
        {
            using var run = new BigFieldRun(archers: withBows, groupsRoundObstacles: true, areTargetsWalking: areTargetsWalking);
            run.Run(WarmUpTicks);

            var ticks = run.Measure(MeasuredTicks);

            var groups = run.GroupsRound!;
            TestContext.WriteLine($"[Stress] big field, four groups {(withBows ? "with bows " : "")}on autobattle after {(areTargetsWalking ? "walking" : "standing")} targets across the pond and the camp's wall ({run.SpawnedEnemies} enemies spawned): {ticks.Describe(groups.DescribeTick(ticks.SlowestFirst[0]))}; path requests {ticks.Searches.Sum(tick => tick.Searches)} closing {ticks.Searches.Sum(tick => (long)tick.ClosedCells)} cells in all, partial paths {ticks.Searches.Sum(tick => tick.PartialPaths)}, failed {ticks.Searches.Sum(tick => tick.FailedPaths)}; {ticks.DescribeMostCells()}");
            TestContext.WriteLine($"[Stress]   {groups.Describe()}; everyone {run.Memory.Describe()}");
            TestContext.WriteLine($"[Stress]   path requests by reason, {run.Reasons.Aggregate((sum, tick) => sum.Plus(tick)).DescribeShares()}");
            TestContext.WriteLine($"[Stress]   {ticks.DescribeSearches(SlowestTicks)}");
            TestContext.WriteLine($"[Stress]   in these ticks: {string.Join("; ", ticks.SlowestFirst.Take(SlowestTicks).Select(tick => $"{tick}: {groups.DescribeTick(tick)}"))}");
            TestContext.WriteLine($"[Stress]   {run.Stands.Describe()}");
            TestContext.WriteLine($"[Stress]   all set out: {groups.DescribeWaves(ticks.Ms, ticks.Searches)}");
            TestContext.WriteLine($"[Stress]   {groups.DescribeKeepingToLeader(ticks.Ms, ticks.Searches)}");
            Assert.That(ticks.AverageMs, Is.LessThan(TickCeilingMs));
            Assert.That(ticks.WorstMs, Is.LessThan(BigFieldWorstTickCeilingMs), "the worst tick");
            Assert.That(groups.SettingOut, Is.Not.Empty.And.All.GreaterThanOrEqualTo(withBows ? groups.MemberCount - 1 : groups.MemberCount), "all members search in one tick, or, with bows, all but one that has another target already");
            if (withBows)
            {
                Assert.That(run.Stands.Characters.Sum(tick => tick.Searches), Is.GreaterThan(groups.MemberCount), "members searched for a stand");
            }
            else
            {
                Assert.That(groups.ByMemoryInMode, Has.All.GreaterThan(MeasuredTicks / 2), "member ticks by memory alone in each mode");
                Assert.That(groups.WholeGroupsInMode, Has.All.Positive, "in each mode, ticks in which a whole group follows by memory alone");
            }

            foreach (var mode in withBows ? Array.Empty<GroupTargetMode>() : new[] { GroupTargetMode.Defend, GroupTargetMode.Focus })
            {
                Assert.That(groups.LeadersByMemoryInMode[(int)mode] * 2, Is.GreaterThan(groups.ByMemoryInMode[(int)mode]), $"{mode}: mostly the leader follows by memory");
            }

            var splits = new List<Dictionary<string, double>>();
            run.Measure(GroupsRoundObstacles.RoundTicks, splits);
            string decisions = nameof(CharacterDecisionSystem);
            double[] decisionMs = splits.Select(split => split.Single(entry => entry.Key.Split('.').Last() == decisions).Value).ToArray();
            TestContext.WriteLine($"[Stress]   a round more, system by system (ms per tick): {Split(Sum(splits), splits.Count)}; {decisions} {decisionMs.Average():F4}, at most {decisionMs.Max():F4}");
        }

        /// <summary>
        /// The big field's heaviest tick by design (<see cref="ZonesRoundObstacles"/>): the walkers' long searches, two zones and two
        /// packs of archers that go round something, and the characters' and the enemies' searches for a stand, one of them for an order
        /// with no way, in one tick. Under the same ceilings, with the cells of each part.
        /// </summary>
        [Test]
        public void BigField_ZonesRoundObstacles_TickUnderCeiling()
        {
            Assert.That(WarmUpTicks % ZonesRoundObstacles.RoundTicks, Is.Zero, "the measured ticks start with a round");
            using var run = new BigFieldRun(zonesRoundObstacles: true);
            run.Run(WarmUpTicks);

            var ticks = run.Measure(MeasuredTicks);

            var waves = Enumerable.Range(0, MeasuredTicks).Where(run.ZonesRound!.IsWave).ToArray();
            string Parts(int tick) => $"{ticks.Ms[tick]:F3} ms: {ticks.Searches[tick].Searches} path requests closing {ticks.Searches[tick].ClosedCells} cells, {run.Stands.DescribeTick(tick)}";
            TestContext.WriteLine($"[Stress] big field, everybody searches in one tick ({run.SpawnedEnemies} enemies spawned): {ticks.Describe()}; that tick {Parts(ticks.SlowestFirst[0])}");
            TestContext.WriteLine($"[Stress]   the ticks everything falls on: {string.Join("; ", waves.Select(tick => $"{tick}: {Parts(tick)}"))}");
            TestContext.WriteLine($"[Stress]   the ticks after the first of them: {string.Join("; ", Enumerable.Range(waves[0] + 1, 3).Select(tick => $"T+{tick - waves[0]} {Parts(tick)}"))}");
            TestContext.WriteLine($"[Stress]   {run.Stands.Describe()}");
            TestContext.WriteLine($"[Stress]   {ticks.DescribeSearches(SlowestTicks)}");
            var characters = run.Stands.Characters;
            var enemies = run.Stands.Enemies;
            Assert.That(waves.Select(tick => run.ZonesRound.IdleEnemies[tick]), Has.All.Zero, "precondition: every enemy on every side goes after somebody");
            Assert.That(waves.Select(tick => ticks.Searches[tick].ClosedCells), Has.All.GreaterThan(FewestWaveCells), "precondition: the cells of all the ways");
            Assert.That(waves.Select(tick => characters[tick].ClosedCells), Has.All.GreaterThan(run.MaxSearchNodes / 2), "precondition: the order with no way searches in the tick everything falls on");
            Assert.That(waves.Select(tick => enemies[tick].Searches), Has.All.Positive, "precondition: so do the enemies for a stand");
            Assert.That(waves.Select(tick => ticks.Searches[tick].Searches), Has.All.GreaterThan(run.Walkers.Count + ZonesRoundObstacles.MeleeCount), "precondition: and the walkers and the zones for their ways");
            Assert.That(ticks.AverageMs, Is.LessThan(TickCeilingMs));
            Assert.That(ticks.WorstMs, Is.LessThan(BigFieldWorstTickCeilingMs), "the worst tick");
        }

        /// <summary>
        /// The same field, measured system by system: the path searches per tick (searches, closed cells, partial and failed
        /// paths; average and most), where the tick's time goes (average and the worst tick), and what partial paths do to a
        /// long order: each walker put on one of the walkers' cells by the field's corners and ordered once to the one
        /// farthest from it, then ticked until every order ended or <see cref="BigFieldRun.LongOrderTicks"/> passed. Every
        /// walker must arrive within that limit: a walker left short fails the test instead of only being printed.
        /// </summary>
        [Test]
        public void BigField_PathSearchesPerTick_Printed()
        {
            Assert.That(WarmUpTicks % BigFieldRun.OrderIntervalTicks, Is.Zero, "the measured ticks start on a walk order tick");
            using var run = new BigFieldRun(splitSpawnTick: true);
            TestContext.WriteLine($"[Stress] big field spawn tick by system (the world's first tick: bootstrap and every zone filled; jobs completed after each system): {run.SpawnTickMs:F3} ms, of it {run.SpawnTickSplit.Values.Sum():F3} ms in the systems (the rest is the split's own work); {Split(run.SpawnTickSplit, 1)}; {run.DescribeWalls()}");
            run.Run(WarmUpTicks);

            var splits = new List<Dictionary<string, double>>();
            var ticks = run.Measure(MeasuredTicks, splits);

            var searches = ticks.Searches;
            int searchCount = searches.Sum(tick => tick.Searches);
            long closedCells = searches.Sum(tick => (long)tick.ClosedCells);
            TestContext.WriteLine($"[Stress] big field path requests per tick over {MeasuredTicks} ticks ({run.Describe()}; MaxSearchNodes {run.MaxSearchNodes}, RepathIntervalTicks {run.RepathIntervalTicks}): " +
                $"path requests {searches.Average(tick => tick.Searches):F2} (most {searches.Max(tick => tick.Searches)}; a request answered without a search counts too, with 0 cells), " +
                $"closed cells {searches.Average(tick => tick.ClosedCells):F0} (most {searches.Max(tick => tick.ClosedCells)}; most in one request {searches.Max(tick => tick.MostClosedCells)}; {(searchCount > 0 ? closedCells / (double)searchCount : 0.0):F0} per request), " +
                $"partial paths {searches.Average(tick => tick.PartialPaths):F2} (most {searches.Max(tick => tick.PartialPaths)}, {searches.Sum(tick => tick.PartialPaths)} in all), " +
                $"failed paths {searches.Sum(tick => tick.FailedPaths)} in all; ticks with a request closing more than half the budget: {searches.Count(tick => tick.MostClosedCells > run.MaxSearchNodes / 2)}");
            TestContext.WriteLine($"[Stress] big field tick by system (jobs completed after each system, so slower than a plain tick): {ticks.AverageMs:F3} ms per tick (average), worst {ticks.WorstMs:F3} ms; average ms per tick: {Split(Sum(splits), MeasuredTicks)}; worst tick: {Split(splits[ticks.SlowestFirst[0]], 1)}");

            var orders = run.OrderCornerToCorner(BigFieldRun.LongOrderTicks).ToArray();
            foreach (var order in orders)
            {
                TestContext.WriteLine($"[Stress] big field long order: {order.Description}");
            }

            Assert.That(searchCount, Is.GreaterThan(0), "units searched paths");
            for (int i = 0; i < orders.Length; i++)
            {
                Assert.That(orders[i].Arrived, Is.True, $"walker {i} arrives within {BigFieldRun.LongOrderTicks} ticks: {orders[i].Description}");
            }
        }

        /// <summary>
        /// The plain field and the field with everyone in a stance (<see cref="BigField_EveryoneInAStance_TickUnderCeiling"/>),
        /// each run system by system: where the average tick's time goes, and where that of the slowest hundredth goes (the
        /// ticks from the p99 up), with their path requests. The systems a stance adds work to are printed by name in both,
        /// since they are too cheap for the list of the most expensive ones.
        /// </summary>
        [Test]
        public void BigField_StanceAgainstPlain_BySystem_Printed()
        {
            Assert.That(WarmUpTicks % BigFieldRun.OrderIntervalTicks, Is.Zero, "the measured ticks start on a walk order tick");
            foreach (bool everyoneInAStance in new[] { false, true })
            {
                using var run = new BigFieldRun(everyoneInAStance: everyoneInAStance);
                run.Run(WarmUpTicks);
                if (everyoneInAStance)
                {
                    run.DrainHalfOfTheFighters();
                }

                run.RememberExperience();
                var splits = new List<Dictionary<string, double>>();
                var ticks = run.Measure(MeasuredTicks, splits);

                int[] slowest = ticks.SlowestFirst.Take(SlowestTicks).ToArray();
                var average = Sum(splits);
                var slow = Sum(slowest.Select(tick => splits[tick]));
                TestContext.WriteLine($"[Stress] big field by system, {(everyoneInAStance ? "everyone in a stance" : "plain")} (jobs completed after each system, so slower than a plain tick): {ticks.Describe()}; " +
                    $"path requests {ticks.Searches.Sum(tick => tick.Searches)} closing {ticks.Searches.Sum(tick => (long)tick.ClosedCells)} cells in all; " +
                    $"average ms per tick: {Split(average, MeasuredTicks)}; of it {Named(average, MeasuredTicks)}");
                TestContext.WriteLine($"[Stress]   its {slowest.Length} slowest ticks (tick: ms, of it in the systems, closed cells): {string.Join("; ", slowest.Select(tick => $"{tick}: {ticks.Ms[tick]:F3}, {splits[tick].Values.Sum():F3}, {ticks.Searches[tick].ClosedCells}"))}; " +
                    $"average ms per slow tick: {Split(slow, slowest.Length)}; of it {Named(slow, slowest.Length)}");
                Assert.That(ticks.Searches.Sum(tick => tick.Searches), Is.GreaterThan(0), "units searched paths");
                Assert.That(run.StanceAwakeTicks + run.StanceAsleepTicks, Is.EqualTo(everyoneInAStance ? run.FighterCount * MeasuredTicks : 0), "every fighter's stance stayed switched on in the stance field, and none was on in the plain one");
                if (everyoneInAStance)
                {
                    Assert.That(run.ManaSpent, Is.GreaterThan(0.0), "the fighters spent mana, on skills or stances");
                    Assert.That(run.StanceAwakeTicks, Is.GreaterThan(0), "stances worked");
                    Assert.That(run.StanceAsleepTicks, Is.GreaterThan(0), "a stance ran out of mana and slept");
                }

                run.AssertFightersFoughtThroughout();
            }
        }

        [Test]
        public void SyncViews_250_WithLayersAndAnimation_UnderCeiling()
        {
            const int characterCount = 250;
            const int otherEnemyCount = 249;
            const int mageCount = 50;
            var content = new CrowdedContent().Create(2, otherEnemyCount, _locationSize);
            var shipped = new ShippedContent().Create();
            var spikes = shipped.Effects.Find(effect => effect.Key == MageContent.IceSpikesEffect);
            content.Effects.Add(spikes);
            content.Skills.Add(shipped.Skills.Find(skill => skill.Key == spikes.LaunchedSkill));
            // crowd0 holds only the measured characters; crowd1 keeps its rats for the location switch.
            content.Locations.Find(location => location.Key == "crowd0").SpawnZones.Clear();
            using var sim = new SimTestWorld(content);
            using var rig = new PresentationRig();
            sim.Tick();
            sim.ActiveCharacterLimit = characterCount + 1;
            sim.CharacterLimit = characterCount + 1;
            var characters = HireGeared(sim, characterCount);
            var group = sim.CreateGroup(characters);
            sim.SendGroup(group, "crowd0");
            // A second watched group stands among the rats of crowd1, so the watched location can switch.
            var otherGroup = sim.CreateGroup(sim.Hire("other", "warrior"));
            sim.SendGroup(otherGroup, "crowd1");
            sim.Observe(group);
            TickUntilUnitCount(sim, "crowd0", characterCount);
            TickUntilUnitCount(sim, "crowd1", otherEnemyCount + 1);

            // With the AI off nobody fights, so all 250 stay visible. Everyone is ordered left and right at the same ticks (see
            // OrderShuttle; their positions move together, their animation phases differ), in 8 columns 3 cells apart, so nobody is in anyone's way.
            sim.DisableDecisions();
            for (int i = 0; i < characters.Length; i++)
            {
                sim.Teleport(characters[i], new float2(2.5f + 3f * (i % 8), 2f + 0.8f * (i / 8)));
            }

            var units = UnitsIn(sim, "crowd0");
            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;

            // No MapView: the crowd locations are not in the shipped catalog, so it would draw nothing and only warn.
            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            var projection = new IsoProjection(rig.Scene);
            // One object for the views (the bars) and the looks (the helmets).
            var settings = rig.Settings;
            // Nobody is wounded, so without this no frame would draw a bar.
            settings.HealthBars = HealthBarDisplay.Always;
            using var views = CreateViews(sim, rig, watched, clock, projection, out var bodies);
            using var ownedBodies = bodies;

            // The game's cadence: 60 rendered frames a second, so several frames per tick (the first of them sees the new
            // tick, the others only interpolate and animate). The first frame creates the pooled views; the measured
            // frames only move them. Every frame is measured.
            const int warmUpTicks = 10;
            const int measuredTicks = 50;
            const int legTicks = 10;
            float frameSeconds = 1f / FramesPerSecond;
            var frameMs = new List<double>();
            double firstFrameMs = -1.0;
            double worstMs = -1.0;
            int worstTick = -1;
            bool isWorstFirstOfTick = false;
            var positions = units.Select(sim.LocalPosition).ToArray();
            int movedViews = 0;
            int tick = 0;
            int frame = 0;
            float now = 0f;
            for (; tick < warmUpTicks + measuredTicks; tick++)
            {
                if (tick % legTicks == 0)
                {
                    OrderShuttle(sim, units, tick / legTicks % 2 == 0 ? 1f : -1f);
                }

                sim.Tick();
                if (tick >= warmUpTicks)
                {
                    movedViews += CountMoved(sim, units, positions);
                }

                // The frames until the next tick is due (whole numbers, so every tick gets the same frames).
                bool isFirstOfTick = true;
                for (; frame * ticksPerSecond < (tick + 1) * FramesPerSecond; frame++)
                {
                    now = frame * frameSeconds;
                    double ms = SyncAt(watched, clock, views, now);
                    if (firstFrameMs < 0.0)
                    {
                        firstFrameMs = ms;
                    }
                    else if (tick >= warmUpTicks)
                    {
                        if (ms > worstMs)
                        {
                            worstMs = ms;
                            worstTick = tick;
                            isWorstFirstOfTick = isFirstOfTick;
                        }

                        frameMs.Add(ms);
                    }

                    isFirstOfTick = false;
                }
            }

            double millisecondsPerSync = frameMs.Average();
            double movedShare = (double)movedViews / (measuredTicks * characterCount);
            int visibleCount = views.Visible.Count;
            var drawn = DrawnAsGearedWarriors(views, rig, characters);
            int bearded = CountShown(views, characters, UnitLayer.Beard);
            int barsMeasured = CountHealthBars(views, characters);

            // One frame hides every bar at once, the next shows them all again, as a press of Alt does with the setting On Alt.
            settings.HealthBars = HealthBarDisplay.Wounded;
            double hideBarsMs = SyncAt(watched, clock, views, frame++ * frameSeconds);
            int barsLeft = CountHealthBars(views, characters);
            settings.HealthBars = HealthBarDisplay.Always;
            double showBarsMs = SyncAt(watched, clock, views, frame++ * frameSeconds);
            int barsShown = CountHealthBars(views, characters);

            // The helmet setting restyles every character in one frame: off, then on again.
            int helmetsWorn = CountShown(views, characters, UnitLayer.Helmet);
            settings.ShowHelmets = false;
            double hideHelmetsMs = SyncAt(watched, clock, views, frame++ * frameSeconds);
            var bareheaded = (CountShown(views, characters, UnitLayer.Helmet), CountShown(views, characters, UnitLayer.Hair));
            settings.ShowHelmets = true;
            double showHelmetsMs = SyncAt(watched, clock, views, frame++ * frameSeconds);
            int helmetsBack = CountShown(views, characters, UnitLayer.Helmet);

            // The watched location switches to crowd1: every view goes back to the pool and crowd1's units take them.
            sim.Observe(otherGroup);
            sim.Tick();
            now = frame * frameSeconds;
            double switchMs = SyncAt(watched, clock, views, now);
            int switchedCount = views.Visible.Count;

            // A second view set's first frame creates its views again, with the code already compiled (the first frame
            // above also pays the JIT of the view code).
            sim.Observe(group);
            sim.Tick();
            using var freshViews = CreateViews(sim, rig, watched, clock, projection, out var freshBodies);
            using var ownedFreshBodies = freshBodies;
            watched.Refresh();
            double freshMs = MeasureMs(() => freshViews.Sync(now + frameSeconds));

            // Ice spikes land on many in one tick: its first frame makes and draws everything that waits over their heads.
            var mages = characters.Take(mageCount).ToArray();
            foreach (var mage in mages)
            {
                sim.Queue(new ApplyEffectRequest { Target = mage, EffectId = new ContentId(MageContent.IceSpikesEffect), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            }

            sim.Tick();
            double spikesMs = SyncAt(watched, clock, freshViews, now + 2f * frameSeconds);
            int waiting = mages.Sum(mage => freshViews.TryGetView(mage, out var view) ? view.OverheadShots.Count(shot => shot.Renderer.enabled) : 0);

            // The shuttle turns everyone on a leg's first tick (tick % legTicks == 0): walking -x after +x mirrors every view at
            // once. Since units are drawn from the front only (New look Task 6) a turn only mirrors and writes no sprites.
            TestContext.WriteLine($"[Stress] {visibleCount} visible geared warrior views (body + {LayersPerCharacter} layers each: weapon, armor, boots, and a helmet or (every other one) the hair, plus the beard on the {bearded} bearded, and {barsMeasured} health bars; walking; {movedShare:P0} moved per tick, {FramesPerSecond} frames per second, {frameMs.Count} frames): {millisecondsPerSync:F3} ms per view sync (average), worst {worstMs:F3} ms (tick {worstTick % legTicks} of a {legTicks}-tick shuttle leg, {(isWorstFirstOfTick ? "the tick's first frame" : "a later frame of the tick")}), first frame (creates the views) {firstFrameMs:F3} ms, first frame after a location switch ({switchedCount} views) {switchMs:F3} ms, first frame of a second view set (creates the views, compiled) {freshMs:F3} ms, a frame that hides every health bar {hideBarsMs:F3} ms, one that shows them again {showBarsMs:F3} ms, a frame that takes off the {helmetsWorn} helmets {hideHelmetsMs:F3} ms, one that puts them on again {showHelmetsMs:F3} ms, a frame that first draws {waiting} waiting ice spikes {spikesMs:F3} ms");
            Assert.That(barsMeasured, Is.EqualTo(characterCount), "the measured frames draw every health bar");
            Assert.That((barsLeft, barsShown), Is.EqualTo((0, characterCount)), "every health bar hidden, then shown again");
            Assert.That(helmetsWorn, Is.GreaterThan(0), "the crowd wears helmets");
            Assert.That(bareheaded, Is.EqualTo((0, characterCount)), "no helmet drawn, everyone's hair");
            Assert.That(helmetsBack, Is.EqualTo(helmetsWorn), "every helmet drawn again");
            Assert.That(visibleCount, Is.EqualTo(characterCount), "every character stayed visible");
            Assert.That(drawn, Is.EqualTo(characterCount), "every view draws the warrior's look with its four layers (the helmet or the hair)");
            Assert.That(bearded, Is.GreaterThan(0), "the crowd draws beards too");
            Assert.That(switchedCount, Is.EqualTo(otherEnemyCount + 1), "the other location's units are drawn after the switch");
            Assert.That(movedShare, Is.GreaterThan(0.95), "the views moved during the measured ticks");
            Assert.That(millisecondsPerSync, Is.LessThan(ViewSyncCeilingMs));
            Assert.That(worstMs, Is.LessThan(ViewSyncWorstCeilingMs), "the worst measured frame");
            Assert.That(hideBarsMs, Is.LessThan(ViewSyncWorstCeilingMs), "the frame that hides every health bar");
            Assert.That(showBarsMs, Is.LessThan(ViewSyncWorstCeilingMs), "the frame that shows them again");
            Assert.That(hideHelmetsMs, Is.LessThan(ViewSyncWorstCeilingMs), "the frame that takes the helmets off");
            Assert.That(showHelmetsMs, Is.LessThan(ViewSyncWorstCeilingMs), "the frame that puts them on again");
            Assert.That(waiting, Is.EqualTo(3 * mageCount), "every mage's three spikes drawn");
            Assert.That(spikesMs, Is.LessThan(ViewSyncWorstCeilingMs), "the frame that first draws the waiting spikes");
        }

        /// <summary>
        /// The 250 geared characters of <see cref="SyncViews_250_WithLayersAndAnimation_UnderCeiling"/>, 50 of them with spear and
        /// shield in Bulwark: every second of these walks at a fifth of the speed, which scales the steps and the clip of its view,
        /// the others stand. The rest walk at the full speed. Every frame is measured, every health bar drawn.
        /// </summary>
        [Test]
        public void SyncViews_250_With50InBulwark_UnderCeiling()
        {
            const int characterCount = 250;
            const int guardianCount = 50;
            const int warmUpTicks = 10;
            const int measuredTicks = 50;
            const int legTicks = 10;
            var content = new CrowdedContent().Create(1, 1, _locationSize);
            content.Locations.Find(location => location.Key == "crowd0").SpawnZones.Clear();
            var shipped = new ShippedContent().Create();
            content.Items.Add(shipped.Items.Find(item => item.Key == GuardianContent.OldSpear));
            content.Skills.Add(shipped.Skills.Find(skill => skill.Key == GuardianContent.SpearJab));
            content.Skills.Add(shipped.Skills.Find(skill => skill.Key == TestContent.SpearAndShield));
            var bulwark = shipped.Skills.Find(skill => skill.Key == GuardianContent.Bulwark);
            content.Skills.Add(bulwark);
            content.Effects.Add(shipped.Effects.Find(effect => effect.Key == bulwark.Effect));
            // Enough that the stance's drain never puts it to sleep.
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxMana = 100_000;
            // Off from the start: one tick of the AI would send those far from their leader back to it, also after the teleport.
            using var sim = new SimTestWorld(content, decisions: false);
            using var rig = new PresentationRig();
            sim.Tick();
            sim.ActiveCharacterLimit = characterCount;
            sim.CharacterLimit = characterCount;
            var characters = HireGeared(sim, characterCount);
            var guardians = characters.Take(guardianCount).ToArray();
            foreach (var guardian in guardians)
            {
                sim.Equip(guardian, GuardianContent.OldSpear, _layout.SlotOf(EquipmentSlotKind.MainHand));
                sim.Equip(guardian, GuardianContent.WoodenShield, _layout.SlotOf(EquipmentSlotKind.OffHand));
                sim.SetKnownLevel(guardian, TestContent.SpearAndShield, 1);
                sim.SetKnownLevel(guardian, GuardianContent.Bulwark, 1);
                // Only a toggle on the bar can be switched on.
                sim.PutOnBar(guardian, 1, GuardianContent.Bulwark);
                sim.SwitchToggle(guardian, GuardianContent.Bulwark, true);
            }

            var group = sim.CreateGroup(characters);
            sim.SendGroup(group, "crowd0");
            sim.Observe(group);
            TickUntilUnitCount(sim, "crowd0", characterCount);

            // In columns and rows where nobody is in anyone's way.
            for (int i = 0; i < characters.Length; i++)
            {
                sim.Teleport(characters[i], new float2(2.5f + 3f * (i % 8), 2f + 0.8f * (i / 8)));
            }

            var slowWalkers = guardians.Where((_, i) => i % 2 == 0).ToArray();
            var standing = guardians.Except(slowWalkers).ToArray();
            var walkers = characters.Except(standing).ToArray();
            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            rig.Settings.HealthBars = HealthBarDisplay.Always;
            using var views = CreateViews(sim, rig, watched, clock, new IsoProjection(rig.Scene), out var bodies);
            using var ownedBodies = bodies;

            var frameMs = new List<double>();
            var positions = walkers.Select(sim.LocalPosition).ToArray();
            int movedViews = 0;
            int slowWalks = 0;
            int standingWalks = 0;
            int frame = 0;
            for (int tick = 0; tick < warmUpTicks + measuredTicks; tick++)
            {
                if (tick % legTicks == 0)
                {
                    OrderShuttle(sim, walkers, tick / legTicks % 2 == 0 ? 1f : -1f);
                }

                sim.Tick();
                int moved = CountMoved(sim, walkers, positions);
                movedViews += tick >= warmUpTicks ? moved : 0;
                for (; frame * ticksPerSecond < (tick + 1) * FramesPerSecond; frame++)
                {
                    double ms = SyncAt(watched, clock, views, (float)frame / FramesPerSecond);
                    if (tick >= warmUpTicks)
                    {
                        frameMs.Add(ms);
                        slowWalks += slowWalkers.Count(unit => IsWalking(views, unit));
                        standingWalks += standing.Count(unit => IsWalking(views, unit));
                    }
                }
            }

            double millisecondsPerSync = frameMs.Average();
            double movedShare = (double)movedViews / (measuredTicks * walkers.Length);
            double slowWalkShare = (double)slowWalks / (frameMs.Count * slowWalkers.Length);
            TestContext.WriteLine($"[Stress] {views.Visible.Count} visible geared views, {guardianCount} of them with spear and shield in Bulwark ({slowWalkers.Length} walking at a fifth of the speed, {standing.Length} standing; {movedShare:P0} of the walkers moved per tick, {slowWalkShare:P0} of the slow ones in the walk clip per frame, {FramesPerSecond} frames per second, {frameMs.Count} frames): {millisecondsPerSync:F3} ms per view sync (average), worst {frameMs.Max():F3} ms");
            Assert.That(guardians.Select(guardian => sim.EntityManager.GetComponentData<FinalStats>(guardian).Value.MoveSpeed), Is.All.EqualTo(20), "every one in Bulwark to the end");
            Assert.That(views.Visible.Count, Is.EqualTo(characterCount), "every character stayed visible");
            Assert.That(DrawnAsGearedWarriors(views, rig, characters), Is.EqualTo(characterCount), "every view draws its body with its four layers");
            Assert.That(CountShown(views, guardians, UnitLayer.OffHand), Is.EqualTo(guardianCount), "the shields are drawn");
            Assert.That(CountHealthBars(views, characters), Is.EqualTo(characterCount), "every health bar drawn");
            Assert.That(movedShare, Is.GreaterThan(0.95), "the walkers moved during the measured ticks");
            Assert.That(slowWalkShare, Is.GreaterThan(0.95), "the slow ones are drawn walking");
            Assert.That(standingWalks, Is.Zero, "those without a way stand");
            Assert.That(millisecondsPerSync, Is.LessThan(ViewSyncCeilingMs));
            Assert.That(frameMs.Max(), Is.LessThan(ViewSyncWorstCeilingMs), "the worst measured frame");
        }

        /// <summary>
        /// A fighting crowd with the AI on, so the measured frames play swings, deaths and corpses: 8 sturdy geared warriors
        /// among 242 rats (250 units at the start). Corpses are drawn on top of the living views and are not counted among
        /// the 250; a fallen rat respawns only after its spawn slot's delay, so fewer than 250 live in later frames (the
        /// fewest is printed).
        /// </summary>
        [Test]
        public void SyncViews_FightingCrowd_UnderCeiling()
        {
            SyncFightingCrowd();
        }

        /// <summary>
        /// The same crowd with every living enemy taunted in every measured frame, so a sign over each of their heads
        /// (asserted), under the same ceiling. They are all taunted at once in the middle of the warm-up: the first frame of that
        /// tick makes every view's sign, printed and held under the worst frame's ceiling. To tell why it is slow, a second view set
        /// shows its first signs a tick later, printed only: by then the code is compiled, so a frame as slow as the first is not
        /// the compilation's; both are printed with the garbage collections around them.
        /// </summary>
        [Test]
        public void SyncViews_FightingCrowd_AllTaunted_UnderCeiling()
        {
            SyncFightingCrowd(TauntContent.Taunted, view => view.MarkRenderer != null && view.MarkRenderer.enabled);
        }

        /// <summary>The same with frost on every living enemy, landed on all of them in one tick, so every one of them is drawn in its tint.</summary>
        [Test]
        public void SyncViews_FightingCrowd_AllTinted_UnderCeiling()
        {
            SyncFightingCrowd(MageContent.Chilled, view => view.HolderTint != UnityEngine.Color.white);
        }

        /// <param name="effectKey">The shipped effect every living enemy holds from the middle of the warm-up on; null: none.</param>
        /// <param name="isMarked">Whether a view shows it.</param>
        private void SyncFightingCrowd(string? effectKey = null, Func<UnitView, bool>? isMarked = null)
        {
            bool isHeld = effectKey != null;
            const int characterCount = 8;
            const int enemyCount = 242;
            var content = new CrowdedContent().Create(1, enemyCount, _locationSize);
            content.Classes.Find(characterClass => characterClass.Key == "warrior").BaseStats = content.Classes.Find(characterClass => characterClass.Key == "tank").BaseStats;
            if (isHeld)
            {
                content.Effects.Add(new ShippedContent().Create().Effects.Find(effect => effect.Key == effectKey));
            }

            using var sim = new SimTestWorld(content);
            using var rig = new PresentationRig();
            sim.Tick();
            sim.ActiveCharacterLimit = characterCount;
            var characters = HireGeared(sim, characterCount);
            var group = sim.CreateGroup(characters);
            sim.SendGroup(group, "crowd0");
            sim.Observe(group);
            TickUntilUnitCount(sim, "crowd0", characterCount + enemyCount);
            for (int i = 0; i < characters.Length; i++)
            {
                sim.Teleport(characters[i], new float2(10f + 1.5f * (i % 4), 10f + 1.5f * (i / 4)));
            }

            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            using var views = CreateViews(sim, rig, watched, clock, new IsoProjection(rig.Scene), out var bodies);
            using var ownedBodies = bodies;

            // The warm-up lets the fight start (the rats close in and the first ones fall).
            const int warmUpTicks = 60;
            const int measuredTicks = 100;
            const int firstHeldTick = warmUpTicks / 2;
            float frameSeconds = 1f / FramesPerSecond;
            var frameMs = new List<double>();
            int frame = 0;
            int attackViews = 0;
            int mostCorpses = 0;
            int fewestLiving = int.MaxValue;
            double firstMarksMs = 0.0;
            int firstMarks = 0;
            string marksCost = string.Empty;
            // The second view set's own: a tick is new to a clock only once.
            var secondClock = new TickClock(sim.World);
            // Fresh until its first sync: it has no view yet.
            using var secondViews = CreateViews(sim, rig, watched, secondClock, new IsoProjection(rig.Scene), out var secondBodies);
            using var ownedSecondBodies = secondBodies;
            int fewestMarks = int.MaxValue;
            int mostUnmarked = 0;
            for (int tick = 0; tick < warmUpTicks + measuredTicks; tick++)
            {
                sim.Tick();
                if (isHeld && tick >= firstHeldTick)
                {
                    HoldByEveryEnemy(sim, "crowd0", effectKey!, characters);
                }

                if (tick == firstHeldTick)
                {
                    int collections = GC.CollectionCount(0);
                    firstMarksMs = SyncAt(watched, clock, views, frame++ * frameSeconds);
                    marksCost = $"collections {collections} before and {GC.CollectionCount(0)} after it";
                    firstMarks = CountMarked(views, isMarked);

                    if (isHeld)
                    {
                        // The second set draws everyone unmarked first, so its next frame, too, does nothing more but the marks.
                        ClearEffect(sim, "crowd0", effectKey!);
                        SyncAt(watched, secondClock, secondViews, frame * frameSeconds);
                        Assert.That(CountMarked(secondViews, isMarked), Is.Zero, "precondition: the second view set marks nobody yet");
                        HoldByEveryEnemy(sim, "crowd0", effectKey!, characters);
                    }
                }
                else if (isHeld && tick == firstHeldTick + 1)
                {
                    // The next tick's first frame, before the measured set's own.
                    int collections = GC.CollectionCount(0);
                    double secondMarksMs = SyncAt(watched, secondClock, secondViews, frame * frameSeconds);
                    marksCost += $"; a second view set's, {CountMarked(secondViews, isMarked)} at once, {secondMarksMs:F3} ms, collections {collections} before and {GC.CollectionCount(0)} after it";
                    // Its views gone before the measured frames; disposing it again at the end does nothing.
                    secondViews.Dispose();
                    secondBodies.Dispose();
                }

                for (; frame * ticksPerSecond < (tick + 1) * FramesPerSecond; frame++)
                {
                    double ms = SyncAt(watched, clock, views, frame * frameSeconds);
                    if (tick >= warmUpTicks)
                    {
                        frameMs.Add(ms);
                        attackViews += CountPlaying(views, UnitClip.Swing);
                        mostCorpses = Math.Max(mostCorpses, views.CorpseCount);
                        fewestLiving = Math.Min(fewestLiving, views.Visible.Count);
                        int marks = CountMarked(views, isMarked);
                        fewestMarks = Math.Min(fewestMarks, marks);
                        mostUnmarked = Math.Max(mostUnmarked, views.Visible.Count - characterCount - marks);
                    }
                }
            }

            double millisecondsPerSync = frameMs.Average();
            double worstMs = frameMs.Max();
            double attackShare = (double)attackViews / frameMs.Count;
            TestContext.WriteLine($"[Stress] fighting crowd, {characterCount} geared warriors and {enemyCount} rats, AI on ({FramesPerSecond} frames per second, {frameMs.Count} frames; {fewestLiving}+ living views, up to {mostCorpses} corpses on top, {attackShare:F1} views in the attack clip per frame on average, {fewestMarks}+ marked by a held effect): {millisecondsPerSync:F3} ms per view sync (average), worst {worstMs:F3} ms{(isHeld ? $"; the frame that first showed the marks, {firstMarks} at once, {firstMarksMs:F3} ms (ceiling {ViewSyncWorstCeilingMs} ms), {marksCost}" : string.Empty)}");
            Assert.That(attackShare, Is.GreaterThan(1.0), "swings play in the measured frames");
            Assert.That(mostCorpses, Is.GreaterThan(0), "units die and lie as corpses in the measured frames");
            if (isHeld)
            {
                Assert.That(firstMarks, Is.GreaterThan(enemyCount / 2), "marked in one frame");
                Assert.That(mostUnmarked, Is.Zero, "living enemies drawn without the mark");
                Assert.That(fewestMarks, Is.GreaterThan(enemyCount / 2), "marked in every measured frame");
                Assert.That(firstMarksMs, Is.LessThan(ViewSyncWorstCeilingMs), "the frame that first shows the marks");
            }
            else
            {
                Assert.That(fewestMarks, Is.Zero, "no mark without an effect");
            }

            Assert.That(millisecondsPerSync, Is.LessThan(ViewSyncCeilingMs));
        }

        /// <summary>
        /// Fading props over 250 units standing among the shipped field's walls (each one cell behind a Walls tile, so a tree
        /// or wall covers it), spread over the whole map, the camera over its middle at MaxZoom: most are off the screen, where
        /// nothing fades.
        /// </summary>
        [Test]
        public void PropFade_250UnitsAmongWalls_UnderCeiling()
        {
            var run = MeasurePropFade("among the shipped field's walls", 250, (frame, rig) =>
            {
                PointCamera(frame, rig, 100f);
                return StandingBehindWalls(frame.Map.Instance!.Walls, frame.Watched.Size, 250);
            });

            Assert.That(run.FewestOnScreen, Is.GreaterThan(10), "spread over the field: a few on the screen");
            Assert.That(run.MostOnScreen, Is.LessThan(125), "most of them off it");
            // By the units on the screen: how many of the spread places it shows changes with every wall painted or taken away.
            AssertPropFade(run, faded: 7 * run.FewestOnScreen, writes: 6500);
        }

        /// <summary>
        /// The same with all 250 on one screen at MaxZoom, by the field's low side, in its lowest rows, where the forest past the
        /// edge puts most trees over a unit. They stand cell by cell and walk together, so most trees stay over somebody: the
        /// case for finding the props, not for writing their colors.
        /// </summary>
        [Test]
        public void PropFade_250UnitsOnOneScreenByTheEdge_UnderCeiling()
        {
            // The middle of the screen a little into the map, so the lowest rows run through it from side to side.
            var middle = new float2(100f, 8f);
            var run = MeasurePropFade("on one screen by the field's low side", 250, (frame, rig) =>
            {
                PointCamera(frame, rig, middle);
                return StandingByLowSide(frame.Map.Instance!.Walls, middle.x, 250);
            });

            Assert.That(run.FewestOnScreen, Is.EqualTo(250), "all on the screen");
            Assert.That(run.UnderStrip, Is.GreaterThan(125), "the trees past the edge stand over most of them");
            AssertPropFade(run, faded: 320, writes: 3500);
        }

        /// <summary>
        /// All on one screen at MaxZoom with gaps between them, as many as can behind a wall of their own, on the field's screen
        /// with most trees over such places, so the trees over them change as they walk: 250, and about as many as the whole field holds.
        /// That screen lies by the field's side, so some of them stand under trees past the map too.
        /// </summary>
        [TestCase(250, 540, 9200)]
        [TestCase(120, 540, 9200)]
        public void PropFade_UnitsSpreadOverOneScreen_UnderCeiling(int count, int faded, int writes)
        {
            var run = MeasurePropFade("spread over the field's screen with most trees over the places behind walls", count, (frame, rig) => StandingSpreadOnFullestScreen(frame, rig, count));

            Assert.That(run.FewestOnScreen, Is.EqualTo(count), "all on the screen");
            AssertPropFade(run, faded, writes);
        }

        /// <summary>
        /// All 250 on one screen at MaxZoom by the field's low side, with gaps between them, on the free cells with most props over
        /// a body: many props to find and many of them changing at once. The packed rows have more to find but change fewer; the
        /// screen with most trees over the places behind walls has fewer to find but changes more.
        /// </summary>
        [Test]
        public void PropFade_250UnitsUnderMostPropsByTheEdge_UnderCeiling()
        {
            var run = MeasurePropFade("spread by the field's low side where most props are over them", 250, (frame, rig) =>
            {
                PointCamera(frame, rig, new float2(100f, 8f));
                return StandingUnderMostProps(frame, rig, 250);
            });

            Assert.That(run.FewestOnScreen, Is.EqualTo(250), "all on the screen");
            Assert.That(run.FoundPerFrame, Is.GreaterThan(2100.0), "props found over the units in a frame");
            Assert.That(run.ChangedPerTick, Is.GreaterThan(15.0), "props that came over a unit or left the last one in a tick");
            AssertPropFade(run, faded: 500, writes: 6500);
        }

        /// <summary>
        /// <see cref="PropFade.Sync"/> alone, timed over so many units on the shipped field, its map drawn through MapView, the
        /// camera at MaxZoom; <paramref name="place"/> points it and tells where the units stand. At the game's cadence (60 frames
        /// a second, the unit views synced untimed before it). Idle: nobody moves and every fade has settled, so the frames only
        /// find the covering props and write nothing. Busy: everyone walks 3 cells along x and back (teleported a step per tick),
        /// through the props around them, so cells fade in and out. Finding the props over the units it looks at is timed once
        /// more by itself after each busy frame: the search alone, at least; the rest is the fading and its writes.
        /// </summary>
        private PropFadeRun MeasurePropFade(string setup, int unitCount, Func<PresentationFrame, PresentationRig, float2[]> place)
        {
            const int idleFrames = 300;
            const int busyTicks = 4 * PropFadeLegTicks;
            var content = new TestContent().Create();
            var field = content.Locations.Find(location => location.Key == "field");
            // The shipped field's size, so the units stand inside the location the drawn map covers; no spawns.
            field.Size = new int2(200, 200);
            field.SpawnZones.Clear();
            using var sim = new SimTestWorld(content);
            using var rig = new PresentationRig();
            sim.DisableDecisions();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.Tick();
            using var frame = new PresentationFrame(sim, rig);
            using var fade = new PropFade(frame.Map, frame.Props, frame.Units, frame.Watched, rig.Scene, rig.Config);
            float frameSeconds = 1f / FramesPerSecond;
            int framesPerTick = FramesPerSecond / sim.GetSingleton<SimConfig>().TicksPerSecond;
            float now = 0f;
            frame.Observe(now);
            var standing = place(frame, rig);
            var screen = rig.Scene.ScreenRect();
            float margin = rig.Config.PropFadeScreenMargin;
            // What PropFade looks at: the screen and the margin around it.
            var searched = new UnityEngine.Rect(screen.x - margin, screen.y - margin, screen.width + 2f * margin, screen.height + 2f * margin);
            var units = new Entity[unitCount];
            units[0] = hero;
            sim.Teleport(hero, standing[0]);
            for (int i = 1; i < unitCount; i++)
            {
                units[i] = sim.SpawnEnemy("rat", "field", standing[i]);
            }

            sim.Tick();
            // Settle: views created, every covering prop faded to its alpha.
            for (int i = 0; i < FramesPerSecond; i++)
            {
                now += frameSeconds;
                frame.Observe(now);
                frame.Sync(now);
                fade.Sync(frameSeconds);
            }

            var run = new PropFadeRun
            {
                FadedAtRest = fade.FadedCount,
                FewestOnScreen = CountOnScreen(frame.Units, screen),
                MostOnScreen = CountOnScreen(frame.Units, screen),
                UnderStrip = CountUnderStrip(frame, screen),
            };
            int writesBefore = fade.Writes;
            for (int i = 0; i < idleFrames; i++)
            {
                now += frameSeconds;
                frame.Observe(now);
                frame.Sync(now);
                long start = Stopwatch.GetTimestamp();
                fade.Sync(frameSeconds);
                run.IdleMs.Add(ElapsedMs(start));
            }

            run.IdleWrites = fade.Writes - writesBefore;
            var over = new List<int>();
            int found = 0;
            int changed = 0;
            var covering = new HashSet<int>();
            var lastCovering = new HashSet<int>();
            ReadCovering(frame, searched, over, lastCovering);
            writesBefore = fade.Writes;
            for (int tick = 0; tick < busyTicks; tick++)
            {
                float direction = tick / PropFadeLegTicks % 2 == 0 ? 1f : -1f;
                foreach (var unit in units)
                {
                    sim.Teleport(unit, sim.LocalPosition(unit) + new float2(PropFadeStep * direction, 0f));
                }

                sim.Tick();
                for (int i = 0; i < framesPerTick; i++)
                {
                    now += frameSeconds;
                    frame.Observe(now);
                    frame.Sync(now);
                    long start = Stopwatch.GetTimestamp();
                    fade.Sync(frameSeconds);
                    run.BusyMs.Add(ElapsedMs(start));
                    run.FindMs.Add(MeasureMs(() => found += FindCovering(frame, searched, over)));
                }

                int onScreen = CountOnScreen(frame.Units, screen);
                run.FewestOnScreen = math.min(run.FewestOnScreen, onScreen);
                run.MostOnScreen = math.max(run.MostOnScreen, onScreen);
                ReadCovering(frame, searched, over, covering);
                // Leaves the props over somebody at only one of the two ticks' ends.
                lastCovering.SymmetricExceptWith(covering);
                changed += lastCovering.Count;
                (lastCovering, covering) = (covering, lastCovering);
            }

            run.BusyWrites = fade.Writes - writesBefore;
            run.FoundPerFrame = (double)found / run.FindMs.Count;
            run.ChangedPerTick = (double)changed / busyTicks;
            TestContext.WriteLine($"[Stress] prop fade, {frame.Units.Visible.Count} units {setup}, {run.FewestOnScreen} to {run.MostOnScreen} on the screen, {run.UnderStrip} under the trees past the map ({FramesPerSecond} frames per second): idle {run.IdleMs.Average():F4} ms per sync (average, {run.IdleMs.Count} frames, worst {run.IdleMs.Max():F4} ms, {run.FadedAtRest} cells faded at rest, {run.IdleWrites} writes), busy {run.BusyMs.Average():F4} ms per sync (average, {run.BusyMs.Count} frames, worst {run.BusyMs.Max():F4} ms, {run.BusyWrites} writes; the search for the props alone, at least {run.FindMs.Average():F4} ms, worst {run.FindMs.Max():F4} ms; {run.FoundPerFrame:F0} props found over the units per frame, {run.ChangedPerTick:F1} props per tick came over a unit or left the last one)");
            Assert.That(frame.Units.Visible.Count, Is.EqualTo(unitCount), "every unit drawn");
            return run;
        }

        /// <summary>
        /// The ceiling on both phases, and that the run measured what it says: at least so many cells faded at rest and writes
        /// while walking, a little under what was measured, so a fade that drops units or props can't pass by doing less.
        /// </summary>
        private void AssertPropFade(PropFadeRun run, int faded, int writes)
        {
            Assert.That(run.FadedAtRest, Is.GreaterThan(faded), "cells faded at rest");
            Assert.That(run.IdleWrites, Is.EqualTo(0), "a settled frame writes nothing");
            Assert.That(run.BusyWrites, Is.GreaterThan(writes), "walking units fade props in and out");
            Assert.That(run.IdleMs.Average(), Is.LessThan(PropFadeCeilingMs), "idle");
            Assert.That(run.BusyMs.Average(), Is.LessThan(PropFadeCeilingMs), "busy");
        }

        [Test]
        public void LootViews_NoChange_SkipsWork()
        {
            const int itemCount = 1000;
            const int frames = 100;
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            sim.DisableDecisions();
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.Tick();
            for (int i = 0; i < itemCount; i++)
            {
                sim.DropItem("rat_tail", 1, "field", new float2(2.5f + i % 16, 2.5f + i / 16 % 16));
            }

            var watched = new WatchedLocation(sim.World);
            using var loot = new LootViews(sim.World, watched, new IsoProjection(rig.Scene), new LootViewFactory(rig.Scene, rig.Config), rig.Assets, rig.Destroyer);
            watched.Refresh();
            loot.Sync();

            // Each frame with no loot change follows one where an item fell in another location: nothing to draw changes
            // either way, but only the second kind of frame has a ground item created since the last sync.
            double unchangedMs = 0.0;
            double changedMs = 0.0;
            for (int frame = 0; frame < frames; frame++)
            {
                sim.DropItem("rat_tail", 1, "cellar", new float2(5.5f, 5.5f));
                watched.Refresh();
                changedMs += MeasureMs(loot.Sync);
                watched.Refresh();
                unchangedMs += MeasureMs(loot.Sync);
            }

            unchangedMs /= frames;
            changedMs /= frames;
            TestContext.WriteLine($"[Stress] {itemCount} loot views: {unchangedMs:F4} ms per sync with no loot change, {changedMs:F4} ms per sync after a ground item fell elsewhere");
            Assert.That(rig.Scene.ViewRoot.childCount, Is.EqualTo(itemCount), "every item is drawn and none was released");
            Assert.That(unchangedMs, Is.LessThan(changedMs * 0.25), "a sync with no loot change skips the walk");
        }

        /// <summary>
        /// The names of the loot, Alt held over a field strewn with items, as many names shown as the shipped config allows:
        /// the first sync that shows them (every label built and its text laid out), the frames where nothing changed,
        /// the frames of a moving camera, each of which lays the names out again (some of other items than before), the frames
        /// after an item fell among the named ones, and the sync that shows the names again from their pool.
        /// </summary>
        [Test]
        public void LootLabels_500Items_SyncUnderCeiling()
        {
            const int itemCount = 500;
            const int frames = 200;
            const int legFrames = 50;
            const int drops = 20;
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var frame = new PresentationFrame(sim, rig);
            using var input = new EditModeInput();
            int labelCount = new ShippedPresentation().LoadConfig().LootLabelMax;
            rig.Config.LootLabelMax = labelCount;
            sim.DisableDecisions();
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.Tick();
            for (int i = 0; i < itemCount; i++)
            {
                sim.DropItem(i % 3 == 0 ? "rare_spellbook" : "rat_tail", 1 + i % 5, "field", new float2(2.5f + i % 25 * 0.6f, 2.5f + i / 25 * 0.7f));
            }

            using var loot = new LootViews(sim.World, frame.Watched, frame.Projection, new LootViewFactory(rig.Scene, rig.Config), rig.Assets, rig.Destroyer);
            using var factory = new FieldLabelFactory(rig.Scene, rig.Config, new PixelTextFactory(rig.Config), rig.Destroyer);
            using var labels = new LootLabels(sim.World, frame.Watched, frame.Details, loot, frame.Projection, rig.Scene, rig.Config, rig.Assets, rig.NameColors, factory, rig.Destroyer);
            var camera = rig.Scene.Camera.transform;
            camera.position = rig.Scene.ViewRoot.TransformPoint(frame.Projection.ToView(new float2(9.5f, 9.5f))) + new UnityEngine.Vector3(0f, 0f, -10f);
            frame.Watched.Refresh();
            loot.Sync();
            frame.Controls.Start();
            try
            {
                input.Press(Key.LeftAlt);
                frame.Details.Sync();

                double firstMs = MeasureMs(labels.Sync);
                var steadyMs = new double[frames];
                for (int i = 0; i < frames; i++)
                {
                    steadyMs[i] = MeasureMs(labels.Sync);
                }

                int layouts = labels.Layouts;
                Assert.That(layouts, Is.EqualTo(1), "a steady frame lays nothing out");
                var movingMs = new double[frames];
                for (int i = 0; i < frames; i++)
                {
                    float step = i / legFrames % 2 == 0 ? 0.05f : -0.05f;
                    camera.position += new UnityEngine.Vector3(step, step * 0.5f, 0f);
                    movingMs[i] = MeasureMs(labels.Sync);
                }

                int movingLayouts = labels.Layouts - layouts;

                // Among the named items, so each takes a name, over a pile that grows.
                var dropMs = new double[drops];
                for (int i = 0; i < drops; i++)
                {
                    sim.DropItem("rat_tail", 1 + i % 5, "field", new float2(9.4f + i % 5 * 0.1f, 9.4f + i / 5 * 0.1f));
                    loot.Sync();
                    dropMs[i] = MeasureMs(labels.Sync);
                }

                int dropLayouts = labels.Layouts - layouts - movingLayouts;
                // The labels wait in their pool.
                input.Release();
                frame.Details.Sync();
                labels.Sync();
                Assert.That(labels.Count, Is.Zero, "the names gone with the key");
                input.Press(Key.LeftAlt);
                frame.Details.Sync();
                double warmMs = MeasureMs(labels.Sync);

                TestContext.WriteLine($"[Stress] {labels.Count} names of {itemCount} ground items: first show {firstMs:F3} ms, shown again from the pool {warmMs:F3} ms, steady {steadyMs.Average():F4} ms per sync (worst {steadyMs.Max():F4} ms), camera moving {movingMs.Average():F3} ms per sync (worst {movingMs.Max():F3} ms), after a drop among them {dropMs.Average():F3} ms per sync (worst {dropMs.Max():F3} ms, {drops} drops)");
                Assert.That(labels.Count, Is.EqualTo(labelCount), "every name allowed is shown");
                Assert.That(movingLayouts, Is.EqualTo(frames), "every step of the camera does");
                Assert.That(dropLayouts, Is.EqualTo(drops), "and every drop");
                Assert.That(steadyMs.Average(), Is.LessThan(ViewSyncCeilingMs), "steady");
                Assert.That(movingMs.Average(), Is.LessThan(ViewSyncCeilingMs), "camera moving");
            }
            finally
            {
                // The generated Dispose destroys its asset as in play mode.
                LogAssert.Expect(UnityEngine.LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
                frame.Controls.Dispose();
            }
        }

        [Test]
        public void HitNumbers_150Active_SyncUnderCeiling()
        {
            MeasureHitNumbers("hit numbers", hit => 10 + hit % 90, isBlocked: false);
        }

        /// <summary>
        /// The same with every hit blocked, for two and three digits: the longest texts of a fight, the word with them.
        /// </summary>
        [Test]
        public void HitNumbers_150ActiveBlocked_SyncUnderCeiling()
        {
            // 37 and 900 share no divisor, so every amount comes in turn, small and large ones mixed.
            MeasureHitNumbers("numbers of blocked hits", hit => 10 + hit * 37 % 900, isBlocked: true);
        }

        /// <summary>
        /// 150 numbers on screen, every seventh a crit's, each frame a tick with new ones, after the shipped prewarm, whose meshes
        /// have room for the longest text, as the game's have. Once warm a sync allocates nothing, but
        /// for a new number's text (<see cref="AllocationsPerText"/>).
        /// </summary>
        /// <param name="amountOf">The whole points of each hit, by its number.</param>
        private void MeasureHitNumbers(string label, Func<int, int> amountOf, bool isBlocked)
        {
            const int activeCount = 150;
            const int warmUpFrames = 20;
            const int measuredFrames = 100;
            const int allocationFrames = 10;
            using var stage = new HitNumbersStage();
            var sim = stage.Sim;
            float tickSeconds = 1f / sim.GetSingleton<SimConfig>().TicksPerSecond;
            // A number lives NumberSeconds: this many new hits a tick keep about activeCount numbers on screen.
            int hitsPerTick = (int)math.ceil(activeCount * tickSeconds / stage.Rig.Config.NumberSeconds);
            stage.Rig.Config.HitNumberPrewarm = new ShippedPresentation().LoadConfig().HitNumberPrewarm;
            stage.Numbers.Prewarm();
            // Enough health that the hero outlives every hit below.
            sim.EntityManager.SetHealth(stage.Hero, 10_000_000);

            // One frame per tick, every tick with new hits of varied amounts (so each new number lays out a new text);
            // the warm-up frames fill the pool and reach the steady count.
            var frameMs = new double[measuredFrames];
            int hit = 0;
            int lowestActive = int.MaxValue;
            for (int frame = 0; frame < warmUpFrames + measuredFrames + allocationFrames; frame++)
            {
                for (int i = 0; i < hitsPerTick; i++, hit++)
                {
                    sim.RequestDamage(stage.Hero, amountOf(hit), isCritical: hit % 7 == 0, isBlocked: isBlocked);
                }

                sim.Tick();
                float now = stage.DrawUpToNumbers(tickSeconds);
                if (frame >= warmUpFrames + measuredFrames)
                {
                    Assert.That(AllocationsOf(() => stage.Numbers.Sync(now)), Is.AtMost(AllocationsPerText * hitsPerTick), $"frame {frame}: new numbers cost TextMeshPro's copies of their texts alone");
                    // The same moment: no number's life ends, so the pool doesn't grow.
                    stage.DrawUpToNumbers(0f);
                    Assert.That(stage.Numbers.ActiveCount, Is.GreaterThanOrEqualTo(activeCount), $"frame {frame}");
                    Assert.That(() => stage.Numbers.Sync(now), Is.Not.AllocatingGCMemory(), $"frame {frame} again, without a new tick");
                    continue;
                }

                // The events' read is timed with the numbers it feeds; reading the same tick again gives the same events.
                double ms = MeasureMs(() =>
                {
                    stage.Frame.Events.Sync();
                    stage.Numbers.Sync(now);
                });
                if (frame >= warmUpFrames)
                {
                    frameMs[frame - warmUpFrames] = ms;
                    lowestActive = Math.Min(lowestActive, stage.Numbers.ActiveCount);
                }
            }

            double millisecondsPerSync = frameMs.Sum() / measuredFrames;
            double worstMs = frameMs.Max();
            TestContext.WriteLine($"[Stress] {lowestActive}+ active {label} ({hitsPerTick} new per frame): {millisecondsPerSync:F3} ms per number sync with the events' read, worst {worstMs:F3} ms");
            Assert.That(lowestActive, Is.GreaterThanOrEqualTo(activeCount), "about activeCount numbers were on screen in every measured frame");
            var texts = stage.Texts();
            Assert.That(texts.Count(text => text.StartsWith("Block ")), Is.EqualTo(isBlocked ? texts.Count : 0), "numbers with the word");
            Assert.That(millisecondsPerSync, Is.LessThan(ViewSyncCeilingMs));
        }

        /// <summary>
        /// 100 arrows in the air at the game's cadence (60 frames a second, several per tick). Each flies on its own way, which
        /// turns every tick, so every frame moves every view and every tick turns it; every tick 10 of them land and 10 are
        /// launched, as many as fly 1 second. <see cref="ProjectileViews.Sync"/> alone is timed.
        /// </summary>
        [Test]
        public void ProjectileViews_100Flying_SyncUnderCeiling()
        {
            const int flyingCount = 100;
            const int launchesPerTick = 10;
            const int warmUpTicks = 20;
            const int measuredTicks = 100;
            const float speed = 12f;
            const float turnPerTick = 0.4f;
            using var sim = new SimTestWorld(new BowContent().Create(), decisions: false);
            using var rig = new PresentationRig();
            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            using var arrows = new ProjectileViews(sim.World, watched, new IsoProjection(rig.Scene), clock, rig.Scene, rig.Config, rig.Assets, rig.SortedSpriteMaterial, rig.Destroyer);
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            // The flight would lose the shots without a target; physics moves them on.
            sim.DisableSystem<ProjectileFlightSystem>();
            var shots = new HandMadeShots(sim.EntityManager);
            var location = sim.EntityManager.GetSharedComponent<LocationId>(hero);
            var flying = new Queue<Entity>();
            int launched = 0;
            void Launch()
            {
                var from = new float3(sim.ToWorld("field", new float2(5f + launched % 10, 5f + launched / 10 % 10)), 0f);
                flying.Enqueue(shots.Launch(new Projectile { SkillId = new ContentId(BowContent.Shot), LaunchTick = sim.CurrentTick }, from, location));
                launched++;
            }

            for (int i = 0; i < flyingCount; i++)
            {
                Launch();
            }

            var frameMs = new List<double>();
            float tickSeconds = 1f / sim.GetSingleton<SimConfig>().TicksPerSecond;
            int framesPerTick = FramesPerSecond / sim.GetSingleton<SimConfig>().TicksPerSecond;
            int fewestDrawn = int.MaxValue;
            int movedArrows = 0;
            for (int tick = 0; tick < warmUpTicks + measuredTicks; tick++)
            {
                for (int i = 0; i < launchesPerTick; i++)
                {
                    sim.EntityManager.DestroyEntity(flying.Dequeue());
                    Launch();
                }

                int number = 0;
                foreach (var arrow in flying)
                {
                    math.sincos(turnPerTick * tick + number++, out float sin, out float cos);
                    sim.EntityManager.SetComponentData(arrow, new Unity.Physics.PhysicsVelocity { Linear = new float3(cos, sin, 0f) * speed });
                }

                var inTheAir = flying.ToArray();
                var places = inTheAir.Select(sim.LocalPosition).ToArray();
                sim.Tick();
                movedArrows += tick >= warmUpTicks ? CountMoved(sim, inTheAir, places) : 0;
                for (int frame = 0; frame < framesPerTick; frame++)
                {
                    float now = 100f + (tick + (float)frame / framesPerTick) * tickSeconds;
                    watched.Refresh();
                    clock.Observe(now);
                    double ms = MeasureMs(() => arrows.Sync(now));
                    if (tick >= warmUpTicks)
                    {
                        frameMs.Add(ms);
                        fewestDrawn = Math.Min(fewestDrawn, arrows.Count);
                    }
                }
            }

            double millisecondsPerSync = frameMs.Average();
            TestContext.WriteLine($"[Stress] {fewestDrawn} arrows in the air ({launchesPerTick} landing and {launchesPerTick} launched per tick, {framesPerTick} frames per tick): {millisecondsPerSync:F3} ms per projectile view sync, worst {frameMs.Max():F3} ms; frames with a new tick {frameMs.Where((_, i) => i % framesPerTick == 0).Average():F3} ms, others {frameMs.Where((_, i) => i % framesPerTick != 0).Average():F3} ms");
            Assert.That(fewestDrawn, Is.EqualTo(flyingCount), "every arrow was drawn in every measured frame");
            Assert.That(movedArrows, Is.EqualTo(flyingCount * measuredTicks), "every arrow moved in every measured tick");
            Assert.That(millisecondsPerSync, Is.LessThan(ViewSyncCeilingMs));
            Assert.That(frameMs.Max(), Is.LessThan(ViewSyncWorstCeilingMs), "the worst frame");
        }

        /// <summary>
        /// 50 Meteors cast at once among 250 units that all swing, harder than any fight: the casts are three ticks apart in their
        /// course, so every third tick five land and five begin, their circles all move every frame and rocks always fall. The
        /// swings are written after each tick, for nobody could keep up so many. <see cref="FallingSpells.Sync"/> alone is timed;
        /// once warm it allocates nothing.
        /// </summary>
        [Test]
        public void FallingSpells_50Casting_SyncUnderCeiling()
        {
            const int casterCount = 50;
            const int unitCount = 250;
            const int columns = 25;
            const int castTicks = 30;
            const int warmUpTicks = 2 * castTicks;
            const int measuredTicks = 100;
            const int allocationTicks = 10;
            const float stepLength = 0.25f;
            var content = new CrowdedContent().Create(1, 1, _locationSize);
            content.Locations.Find(location => location.Key == "crowd0").SpawnZones.Clear();
            using var sim = new SimTestWorld(content, decisions: false);
            using var rig = new PresentationRig();
            sim.Tick();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "crowd0");
            sim.Observe(group);
            // It would land the swings.
            sim.DisableSystem<SkillImpactSystem>();
            var units = new Entity[unitCount];
            for (int i = 0; i < unitCount; i++)
            {
                units[i] = sim.SpawnEnemy("rat", "crowd0", PlaceOf(i));
            }

            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            using var spells = new FallingSpells(sim.World, watched, new IsoProjection(rig.Scene), clock, rig.Scene, rig.Config, rig.Assets, rig.SortedSpriteMaterial, new LoadStatus(), rig.Destroyer);
            var meteor = new ContentId(MageContent.Meteor);
            var slash = new ContentId("slash");
            var frameMs = new List<double>();
            float tickSeconds = 1f / sim.GetSingleton<SimConfig>().TicksPerSecond;
            int framesPerTick = FramesPerSecond / sim.GetSingleton<SimConfig>().TicksPerSecond;
            int fewestFalling = int.MaxValue;
            for (int tick = 0; tick < warmUpTicks + measuredTicks + allocationTicks; tick++)
            {
                sim.Tick();
                Cast(tick);
                for (int frame = 0; frame < framesPerTick; frame++)
                {
                    float now = 100f + (tick + (float)frame / framesPerTick) * tickSeconds;
                    watched.Refresh();
                    clock.Observe(now);
                    if (tick >= warmUpTicks + measuredTicks)
                    {
                        Assert.That(() => spells.Sync(now), Is.Not.AllocatingGCMemory(), $"tick {tick}, frame {frame}");
                        continue;
                    }

                    double ms = MeasureMs(() => spells.Sync(now));
                    if (tick >= warmUpTicks)
                    {
                        frameMs.Add(ms);
                        Assert.That(spells.Count, Is.EqualTo(casterCount), $"tick {tick}, frame {frame}");
                        fewestFalling = Math.Min(fewestFalling, CountFalling());
                    }
                }
            }

            double average = frameMs.Average();
            TestContext.WriteLine($"[Stress] {casterCount} meteors cast at once among {unitCount} swinging units (at least {fewestFalling} rocks falling, {framesPerTick} frames per tick): {average:F3} ms per falling spell sync, worst {frameMs.Max():F3} ms; frames with a new tick {frameMs.Where((_, i) => i % framesPerTick == 0).Average():F3} ms");
            Assert.That(fewestFalling, Is.GreaterThan(0), "rocks fall in every measured frame");
            Assert.That(average, Is.LessThan(ViewSyncCeilingMs));
            Assert.That(frameMs.Max(), Is.LessThan(ViewSyncWorstCeilingMs), "the worst frame");

            float2 PlaceOf(int index) => new float2(3f + 0.9f * (index % columns), 3f + 1.5f * (index / columns));

            void Cast(int tick)
            {
                uint current = sim.CurrentTick;
                for (int i = 0; i < unitCount; i++)
                {
                    bool isCaster = i < casterCount;
                    uint passed = (uint)((tick + 3 * i) % castTicks);
                    var place = sim.ToWorld("crowd0", PlaceOf(i) + new float2(tick % 2 == 0 ? stepLength : 0f, 2f));
                    sim.EntityManager.SetComponentData(units[i], new Swing { SkillId = isCaster ? meteor : slash, Level = 1, StartTick = current - passed, ImpactTick = current - passed + castTicks, Aim = new SkillAim { Place = place } });
                    sim.EntityManager.SetComponentEnabled<Swing>(units[i], true);
                }
            }

            int CountFalling()
            {
                int count = 0;
                for (int i = 0; i < casterCount; i++)
                {
                    count += spells.TryGetView(units[i], out var view) && view.Fall.enabled ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>
        /// The effects of 50 units in one brawl, harder than any fight: 25 geared warriors and 25 rats, each hitting and hit in
        /// every tick (a shipped swing takes ten), every seventh hit a crit, with a poison tick and a heal, every second one over time, and in every tick
        /// one of the rats dies of it and another takes its place. <see cref="HitEffects.Sync"/> alone is timed
        /// (<see cref="EffectStage"/>); the most effects allowed are on screen.
        /// </summary>
        [Test]
        public void HitEffects_50Fighting_SyncUnderCeiling()
        {
            MeasureBrawl();
        }

        /// <summary>
        /// The same brawl with a shield in every warrior's off hand that blocks every hit on them: sparks instead of stars and blood.
        /// <see cref="BlockMoves.Sync"/>, which then moves all their shields anew in every tick, is timed apart.
        /// </summary>
        [Test]
        public void HitEffects_50FightingWithShields_SyncUnderCeiling()
        {
            MeasureBrawl(GuardianContent.WoodenShield);
        }

        /// <summary>
        /// The same brawl with a second sword in every warrior's other hand that parries every hit on them, while every fifth of
        /// them cracks the ground under its rat, each in its turn: in every tick new sparks and two moving swords a warrior, and new
        /// cracks for a fifth of them. The limits are raised as in <see cref="HitEffects_50Areas_SyncUnderCeiling"/>, so that none
        /// is left out.
        /// </summary>
        [Test]
        public void HitEffects_50FightingWithParriesAndStruckGround_SyncUnderCeiling()
        {
            MeasureBrawl("iron_sword", limit: 1000);
        }

        /// <param name="offHand">What every warrior holds in the other hand: a shield that blocks every hit, a sword that parries every one, or nothing.</param>
        /// <param name="limit">As <see cref="EffectStage"/>'s; one that the brawl may not reach.</param>
        private void MeasureBrawl(string offHand = "", int? limit = null)
        {
            bool hasShields = offHand == GuardianContent.WoodenShield;
            bool isParrying = offHand.Length > 0 && !hasShields;
            const int pairCount = 25;
            const int critEvery = 7;
            const int cracksEvery = 5;
            const int sturdyHealth = 10_000_000;
            using var stage = new EffectStage(this, pairCount, PlaceOf, sturdyHealth, limit: limit, offHand: offHand);
            var sim = stage.Sim;
            var rats = new Entity[pairCount];
            for (int i = 0; i < pairCount; i++)
            {
                rats[i] = SpawnRat(i);
            }

            // Both clips leave their first frame before the next tick, so on a tick's frame whatever shows it has just started.
            var parryStarts = new HashSet<UnityEngine.Sprite> { stage.Rig.Config.HitEffects.ParrySparks.Frames[0] };
            var struckSkill = isParrying ? new ContentId("whirlwind") : default;
            var groundStarts = new HashSet<UnityEngine.Sprite>();
            if (isParrying)
            {
                var struckGround = stage.Rig.Assets.StruckClip(struckSkill);
                Assert.That(struckGround, Is.Not.Null, "precondition: the skill cracks the ground");
                groundStarts.Add(struckGround!.Ground[0]);
            }

            int hit = 0;
            int fewestHits = int.MaxValue;
            int fewestSparks = int.MaxValue;
            int deaths = 0;
            var times = stage.Run(isReadTimed: false, Brawl, _ => { }, (_, isTickFrame) =>
            {
                if (hasShields)
                {
                    // It looks at every renderer, so the brawl without shields is spared it.
                    fewestSparks = Math.Min(fewestSparks, stage.CountSparks());
                }

                if (isTickFrame)
                {
                    fewestHits = Math.Min(fewestHits, stage.Events.Hits.Count);
                    Assert.That(stage.Events.Hits.Count(one => one.IsBlocked), Is.EqualTo(hasShields ? pairCount : 0), "blocked hits");
                    if (isParrying)
                    {
                        Assert.That(stage.CountDrawn(parryStarts), Is.EqualTo(pairCount), "sparks of a parry that start in every tick");
                        Assert.That(stage.CountDrawn(groundStarts), Is.EqualTo(pairCount / cracksEvery), "cracks that start in every tick");
                        Assert.That(stage.CountBlockMoves(), Is.EqualTo(pairCount), "every warrior's swords move");
                    }

                    deaths += stage.Views.CorpseCount > 0 ? 1 : 0;
                }
            });

            TestContext.WriteLine($"[Stress] hit effects of {2 * pairCount} units{(hasShields ? $", {pairCount} of them with shields," : isParrying ? $", {pairCount} of them parrying and {pairCount / cracksEvery} a tick cracking the ground," : string.Empty)} hitting and hit in every tick ({fewestHits}+ hits a tick, {times.FewestActive} to {times.MostActive} effects on screen, one death a tick), {times.Describe()}");
            Assert.That(fewestHits, Is.GreaterThanOrEqualTo(2 * pairCount), "everyone is hit in every tick");
            Assert.That(deaths, Is.EqualTo(EffectStage.MeasuredTicks), "corpses lie in every measured tick");
            Assert.That(times.MostActive, limit is { } unreached ? Is.LessThan(unreached) : Is.EqualTo(stage.Rig.Config.HitEffectMax), "the most effects allowed, or with a raised limit none left out");
            Assert.That(times.FewestActive, Is.GreaterThanOrEqualTo(2 * pairCount));
            times.AssertUnderCeilings();
            if (hasShields)
            {
                TestContext.WriteLine($"[Stress]   shields moving {stage.BlockTimes.FewestActive} to {stage.BlockTimes.MostActive}, sparks on screen {fewestSparks}+, {stage.BlockTimes.Describe()}");
                Assert.That(fewestSparks, Is.GreaterThanOrEqualTo(pairCount), "sparks in every measured frame");
                Assert.That(stage.BlockTimes.FewestActive, Is.EqualTo(pairCount), "every shield moves in every measured frame");
                stage.BlockTimes.AssertUnderCeilings();
            }
            else if (isParrying)
            {
                TestContext.WriteLine($"[Stress]   pairs of swords moving {stage.BlockTimes.FewestActive} to {stage.BlockTimes.MostActive}, {stage.BlockTimes.Describe()}");
                stage.BlockTimes.AssertUnderCeilings();
            }

            float2 PlaceOf(int pair) => new float2(4f + 4f * (pair % 5), 4f + 4f * (pair / 5));

            Entity SpawnRat(int pair)
            {
                var rat = sim.SpawnEnemy("rat", EffectStage.LocationKey, PlaceOf(pair) + new float2(1f, 0f));
                sim.EntityManager.SetHealth(rat, sturdyHealth);
                return rat;
            }

            // The rat that died in the tick before has its place taken, and the next one's turn comes.
            void Brawl(int tick)
            {
                for (int i = 0; i < pairCount; i++)
                {
                    if (!sim.EntityManager.Exists(rats[i]) || sim.EntityManager.IsComponentEnabled<Dead>(rats[i]))
                    {
                        rats[i] = SpawnRat(i);
                    }

                    sim.RequestDamage(stage.Warriors[i], isParrying ? 0 : 1, hit++ % critEvery == 0, rats[i], isBlocked: hasShields, isParried: isParrying);
                    sim.RequestDamage(rats[i], i == tick % pairCount ? 2 * sturdyHealth : 1, hit++ % critEvery == 0, stage.Warriors[i], skillId: (i + tick) % cracksEvery == 0 ? struckSkill : default);
                }

                sim.RequestDamage(stage.Warriors[tick % pairCount], 1, effectId: new ContentId("poison"));
                sim.RequestHeal(stage.Warriors[(tick + 1) % pairCount], 1, tick % 2 == 0 ? new ContentId("renewal_fx") : default);
            }
        }

        /// <summary>
        /// 50 areas landing in every tick, harder than any fight: 25 geared warriors, each with a shipped ring or a cone, the
        /// cones turning through every way, and a burst, among hits that would leave trails. The rig's limits are
        /// raised over the shipped ones, which a few ticks of this would fill, so every area and star really starts in every
        /// tick; the shipped limit filled is <see cref="HitEffects_50Fighting_SyncUnderCeiling"/>'s.
        /// <see cref="CombatEvents.Sync"/> and <see cref="HitEffects.Sync"/> are timed together (<see cref="EffectStage"/>).
        /// </summary>
        [Test]
        public void HitEffects_50Areas_SyncUnderCeiling()
        {
            const int warriorCount = 25;
            const int areasPerTick = 2 * warriorCount;
            const int sturdyHealth = 10_000_000;
            const float turnPerArea = 0.4f;
            // Eight ticks of 50 areas and a star, blood and dust for each of 25 hits: more than any clip lasts.
            const int unreachedMax = 1000;
            using var stage = new EffectStage(this, warriorCount, i => new float2(4f + 4f * (i % 5), 4f + 4f * (i / 5)), sturdyHealth, limit: unreachedMax);
            var rig = stage.Rig;
            int landed = 0;
            // These clips leave their first frame within half a tick, so on a tick's frame whatever shows it has just started.
            var areaStarts = Enumerable.Range(0, SkillAsset.DrawnConeWays).Select(way => StartOf(rig.Assets.ConeClip(new ContentId("cleave"), way)!)).ToHashSet();
            areaStarts.Add(StartOf(rig.Assets.AreaClip(new ContentId("blade_storm"))!));
            areaStarts.Add(StartOf(rig.Assets.AreaClip(new ContentId("power_shot"))!));
            var starStarts = new HashSet<UnityEngine.Sprite> { rig.Config.HitEffects.Impact.Frames[0] };
            var times = stage.Run(isReadTimed: true, Hit, Land, (tick, isTickFrame) =>
            {
                if (isTickFrame)
                {
                    Assert.That(stage.CountDrawn(areaStarts), Is.EqualTo(areasPerTick), $"areas started in tick {tick}");
                    Assert.That(stage.CountDrawn(starStarts), Is.EqualTo(warriorCount), $"stars started in tick {tick}");
                }
            });

            TestContext.WriteLine($"[Stress] hit effects of {areasPerTick} areas and {warriorCount} stars started every tick (up to {times.MostActive} effects on screen), {times.Describe()}");
            Assert.That(times.MostActive, Is.LessThan(unreachedMax), "no effect was left out");
            times.AssertUnderCeilings();

            void Hit(int tick)
            {
                for (int i = 0; i < warriorCount; i++)
                {
                    stage.Sim.RequestDamage(stage.Warriors[i], 1, source: stage.Warriors[(i + 1) % warriorCount]);
                }
            }

            void Land(int tick)
            {
                for (int i = 0; i < warriorCount; i++)
                {
                    bool isCone = (i + tick) % 2 != 0;
                    math.sincos(turnPerArea * landed++, out float y, out float x);
                    stage.Land(stage.Warriors[i], stage.Warriors[i], isCone ? "cleave" : "blade_storm", isCone ? new float2(x, y) : float2.zero);
                    stage.Land(stage.Warriors[i], stage.Warriors[i], "power_shot", isShot: true);
                }
            }

            // One part's first sprite; the empty one, which strips show again and again, is no sign of a start.
            UnityEngine.Sprite StartOf(AreaClip clip)
            {
                var frames = clip.Strips.SelectMany(strip => strip.Frames).ToList();
                return clip.Strips.Select(strip => strip.Frames[0]).First(start => frames.Count(sprite => sprite == start) == 1);
            }
        }

        /// <summary>
        /// 50 bursts landing in every tick among 250 units: the rain of arrows, the fireball, the arcane burst, the ring of
        /// frost and the meteor in turns at 25 warriors and as many rats, each drawn in six to ten parts among the crowd, and a shot's hit on
        /// each of the 50. The limits and the prewarm are the shipped ones; the limit is filled, asserted, though rains alone
        /// would fill it with more parts, eight each. Timed as <see cref="HitEffects_50Areas_SyncUnderCeiling"/>; the first
        /// frame that needs more objects than the prewarm made is printed.
        /// </summary>
        [Test]
        public void HitEffects_BurstsInACrowd_SyncUnderCeiling()
        {
            const int warriorCount = 25;
            const int ratCount = 225;
            const int sturdyHealth = 100_000;
            const int columns = 25;
            string[] bursts = { "rain_of_arrows", "fireball", "bursting_arrow", "ring_of_frost", "meteor" };
            // Not only their health: healing cuts it to the maximum, and an enemy led out of its territory heals.
            using var stage = new EffectStage(this, warriorCount, PlaceOf, sturdyHealth, ratMaxHp: sturdyHealth);
            var sim = stage.Sim;
            var units = new List<Entity>(stage.Warriors);
            for (int i = 0; i < ratCount; i++)
            {
                units.Add(sim.SpawnEnemy("rat", EffectStage.LocationKey, PlaceOf(warriorCount + i)));
            }

            int shippedPrewarm = UnityEditor.AssetDatabase.LoadAssetAtPath<PresentationConfig>(ShippedPresentation.ConfigPath).HitEffectPrewarm;
            stage.Rig.Config.HitEffectPrewarm = shippedPrewarm;
            stage.Effects.Prewarm();
            int mostParts = 0;
            var times = stage.Run(isReadTimed: true, Shoot, Land, (_, isTickFrame) => mostParts = isTickFrame ? Math.Max(mostParts, CountParts()) : mostParts);

            TestContext.WriteLine($"[Stress] hit effects of {2 * warriorCount} bursts and as many shots' hits every tick among {units.Count} units (up to {times.MostActive} effects, {mostParts} parts of areas on screen), {times.Describe()}; the first frame past the {shippedPrewarm} objects of the prewarm made {times.MadeInFirstGrowth} in {times.FirstGrowthMs:F3} ms");
            Assert.That(times.MostActive, Is.EqualTo(stage.Rig.Config.HitEffectMax), "the shipped limit is filled");
            Assert.That(mostParts, Is.GreaterThan(3 * stage.Rig.Config.HitEffectMax), "with bursts in parts");
            Assert.That(times.MadeInFirstGrowth, Is.GreaterThan(0), "more than the prewarm made");
            times.AssertUnderCeilings();

            float2 PlaceOf(int index) => new float2(3f + 0.9f * (index % columns), 3f + 1.5f * (index / columns));

            void Shoot(int tick)
            {
                for (int i = 0; i < 2 * warriorCount; i++)
                {
                    sim.RequestDamage(units[i], 1, source: stage.Warriors[i % warriorCount], shotWay: new float2(1f, 0f), skillId: new ContentId("spark"));
                }
            }

            void Land(int tick)
            {
                for (int i = 0; i < 2 * warriorCount; i++)
                {
                    string burst = bursts[(i + tick) % bursts.Length];
                    stage.Land(units[i], stage.Warriors[i % warriorCount], burst, isShot: burst is not ("ring_of_frost" or "meteor"));
                }
            }

            int CountParts()
            {
                int count = 0;
                foreach (UnityEngine.Transform child in stage.Rig.Scene.ViewRoot)
                {
                    // Of the objects right under the root only an effect's has a sprite; those of a hit lie on the overlay.
                    count += child.gameObject.activeSelf && child.TryGetComponent<UnityEngine.SpriteRenderer>(out var renderer) && renderer.sortingLayerName != stage.Rig.Config.OverlayLayer ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>
        /// 50 rats pushed and 50 geared warriors charging in every tick, harder than any fight: their states are written after each
        /// tick as it would have left them, and each unit is moved most of a tile to and fro, so every one leaves a trail in every
        /// tick. The rig's limits are raised over the shipped ones, so none is left out. At the game's cadence
        /// <see cref="UnitViews.Sync"/> and <see cref="MoveTrails.Sync"/> are timed together, nothing else. Once warm neither
        /// allocates.
        /// </summary>
        [Test]
        public void MoveTrails_50PushedAnd50Charging_SyncUnderCeiling()
        {
            const int pairCount = 50;
            const int columns = 10;
            const int warmUpTicks = 30;
            const int measuredTicks = 100;
            const int allocationTicks = 10;
            const float stepLength = 0.8f;
            // Ten ticks of 100 trails: more than any clip lasts.
            const int unreachedMax = 1000;
            var content = new CrowdedContent().Create(1, 1, _locationSize);
            content.Locations.Find(location => location.Key == "crowd0").SpawnZones.Clear();
            using var sim = new SimTestWorld(content, decisions: false);
            using var rig = new PresentationRig();
            rig.Config.HitEffectMax = unreachedMax;
            rig.Config.HitDebrisMax = unreachedMax;
            sim.Tick();
            sim.ActiveCharacterLimit = pairCount;
            var warriors = HireGeared(sim, pairCount);
            var group = sim.CreateGroup(warriors);
            sim.SendGroup(group, "crowd0");
            sim.Observe(group);
            TickUntilUnitCount(sim, "crowd0", pairCount);
            var rats = new Entity[pairCount];
            for (int i = 0; i < pairCount; i++)
            {
                rats[i] = sim.SpawnEnemy("rat", "crowd0", PlaceOf(i, isRat: true));
            }

            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            using var charging = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Charge>());
            using var pushed = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Push>());
            // No MapView: the crowd locations are not in the shipped catalog.
            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            var events = new CombatEvents(sim.World, watched, clock);
            var projection = new IsoProjection(rig.Scene);
            using var views = CreateViews(sim, rig, watched, clock, projection, out var bodies);
            using var ownedBodies = bodies;
            using var effects = new HitEffects(events, watched, views, new HitWays(views, projection), rig.Looks, rig.Assets, projection, rig.Waters, rig.Scene, rig.Config, rig.SortedSpriteMaterial, rig.Destroyer);
            var trails = new MoveTrails(sim.World, watched, clock, views, projection, effects, rig.Waters, rig.Config);

            var frameMs = new List<double>();
            var tickFrameMs = new List<double>();
            double firstFrameMs = 0d;
            int frame = 0;
            int mostActive = 0;
            // These clips leave their first frame within a tick, so on a tick's frame whatever shows it has just started.
            var starts = rig.Config.HitEffects.ChargeStreaks.Append(rig.Config.HitEffects.PushDust).Select(clip => clip.Frames[0]).ToHashSet();
            for (int tick = 0; tick < warmUpTicks + measuredTicks + allocationTicks; tick++)
            {
                bool isMeasured = tick >= warmUpTicks && tick < warmUpTicks + measuredTicks;
                bool isAllocationChecked = tick >= warmUpTicks + measuredTicks;
                sim.Tick();
                Shove(tick);
                bool isTickFrame = true;
                for (; frame * ticksPerSecond < (tick + 1) * FramesPerSecond; frame++, isTickFrame = false)
                {
                    float now = (float)frame / FramesPerSecond;
                    watched.Refresh();
                    clock.Observe(now);
                    events.Sync();
                    if (isAllocationChecked)
                    {
                        Assert.That(() => views.Sync(now), Is.Not.AllocatingGCMemory(), $"the views, tick {tick}, frame {frame}");
                        effects.Sync(now);
                        Assert.That(() => trails.Sync(now), Is.Not.AllocatingGCMemory(), $"the trails, tick {tick}, frame {frame}");
                        continue;
                    }

                    double ms = MeasureMs(() => views.Sync(now));
                    effects.Sync(now);
                    ms += MeasureMs(() => trails.Sync(now));
                    if (frame == 0)
                    {
                        firstFrameMs = ms;
                    }

                    if (isMeasured)
                    {
                        frameMs.Add(ms);
                        mostActive = Math.Max(mostActive, effects.ActiveCount);
                        if (isTickFrame)
                        {
                            tickFrameMs.Add(ms);
                            Assert.That((charging.CalculateEntityCount(), pushed.CalculateEntityCount()), Is.EqualTo((pairCount, pairCount)), $"charging and pushed in tick {tick}");
                            Assert.That(CountStarted(), Is.EqualTo(2 * pairCount), $"trails started in tick {tick}");
                        }
                    }
                }
            }

            double average = frameMs.Average();
            TestContext.WriteLine($"[Stress] views and trails of {pairCount} pushed and {pairCount} charging units (up to {mostActive} effects on screen), {frameMs.Count} frames at {FramesPerSecond} a second: {average:F3} ms per sync of both, worst {frameMs.Max():F3} ms; the {tickFrameMs.Count} frames with a new tick: {tickFrameMs.Average():F3} ms; the first frame (creates the views) {firstFrameMs:F3} ms");
            Assert.That(mostActive, Is.LessThan(unreachedMax), "no trail was left out");
            Assert.That(average, Is.LessThan(ViewSyncCeilingMs));
            // Only about one frame in six has a new tick, so the average alone could hide what those cost.
            Assert.That(frameMs.Max(), Is.LessThan(ViewSyncWorstCeilingMs), "the worst frame");

            // Rows of warriors and of rats in turn, clear of each other to and fro.
            float2 PlaceOf(int pair, bool isRat) => new float2(2.5f + 2.5f * (pair % columns), 2.5f + 5f * (pair / columns) + (isRat ? 2.5f : 0f));

            void Shove(int tick)
            {
                var shift = new float2(tick % 2 == 0 ? stepLength : 0f, 0f);
                for (int i = 0; i < pairCount; i++)
                {
                    sim.Teleport(warriors[i], PlaceOf(i, isRat: false) + shift);
                    sim.Teleport(rats[i], PlaceOf(i, isRat: true) + shift);
                    // Of no skill, so the tick ends it and moves nobody.
                    sim.EntityManager.SetComponentData(warriors[i], new Charge { Target = rats[i], EndTick = uint.MaxValue });
                    sim.EntityManager.SetComponentEnabled<Charge>(warriors[i], true);
                    sim.EntityManager.SetComponentData(rats[i], new Push { EndTick = uint.MaxValue });
                    sim.EntityManager.SetComponentEnabled<Push>(rats[i], true);
                }
            }

            int CountStarted()
            {
                return rig.Scene.ViewRoot.GetComponentsInChildren<UnityEngine.SpriteRenderer>().Count(renderer => starts.Contains(renderer.sprite));
            }
        }

        /// <summary>
        /// The path lines of 50 walkers on long paths (All): each has 20 waypoints, about 100 cells of path in four legs up and
        /// down a 30×30 location, and walks toward its first one every tick (the simulation's movement off, so the path stays
        /// as written), so its drawn feet move in every frame and only the segment from the feet is laid again. At the game's
        /// cadence (60 frames a second, several per tick), <see cref="PathLines.Sync"/> alone is timed, its average held under
        /// <see cref="PathLinesCeilingMs"/>, and no measured frame lays a line whole.
        /// </summary>
        [Test]
        public void PathLines_50LongPaths_SyncUnderCeiling()
        {
            var run = RunPathLines(isGoalMoved: false);

            double average = run.FrameMs.Average();
            TestContext.WriteLine($"[Stress] path lines of {PathWalkers} walkers with {PathWaypoints} waypoints each (about 100 cells of path), {run.Vertices} vertices drawn, {run.FrameMs.Count} frames at {FramesPerSecond} a second: {average:F3} ms per PathLines.Sync, worst {run.FrameMs.Max():F3} ms, {run.Rebuilds} rebuilds, {run.FullRebuilds} whole ({run.WholeBeforeMeasured} before the measured frames)");
            Assert.That(run.FullRebuilds, Is.EqualTo(run.WholeBeforeMeasured), "no measured frame laid a line whole");
            Assert.That(average, Is.LessThan(PathLinesCeilingMs));
        }

        /// <summary>
        /// The same 50 walkers, but every walker's goal moves in every tick (a new order for each at once), so the first frame
        /// after each tick lays all 50 lines whole: those frames are timed apart, their average held under
        /// <see cref="PathLinesWholeCeilingMs"/> and their worst printed.
        /// </summary>
        [Test]
        public void PathLines_50LongPaths_AllLaidWholeInOneFrame_UnderCeiling()
        {
            var run = RunPathLines(isGoalMoved: true);

            double average = run.WholeFrameMs.Average();
            TestContext.WriteLine($"[Stress] path lines of {PathWalkers} walkers, every goal moved each tick, {run.Vertices} vertices drawn: {run.WholeFrameMs.Count} frames laying every line whole, {average:F3} ms per PathLines.Sync, worst {run.WholeFrameMs.Max():F3} ms; the other {run.OtherFrameMs.Count} frames {run.OtherFrameMs.Average():F3} ms; {run.FullRebuilds - run.WholeBeforeMeasured} whole builds in the measured frames");
            Assert.That(run.FullRebuilds - run.WholeBeforeMeasured, Is.EqualTo(PathWalkers * run.WholeFrameMs.Count), "the first frame after each tick laid every line whole");
            Assert.That(average, Is.LessThan(PathLinesWholeCeilingMs));
        }

        /// <summary>
        /// The aimed skill's shape at its dearest: the shipped Fireball on the shipped field (<see cref="BigFieldRun"/>), its user
        /// walking up and down beside a wall, so its drawn feet move in every frame, and the cursor before the wall in one frame
        /// and on the open side in the next, so every frame casts a ray and lays the whole mesh again, half of them blocked. At
        /// the game's cadence <see cref="AimShape.Sync"/> alone is timed, its average held under <see cref="ViewSyncCeilingMs"/>.
        /// </summary>
        [Test]
        public void AimShape_ShotWhileWalking_SyncUnderCeiling()
        {
            const string shot = "fireball";
            const int warmUpTicks = 5;
            const int measuredTicks = 40;
            // Half a walk up or down: so many ticks, this many cells each.
            const int legTicks = 6;
            const float step = 0.05f;
            const float cursorDistance = 4f;
            using var run = new BigFieldRun();
            var sim = run.Sim;
            var user = run.Walkers[0];
            sim.SetKnownLevel(user, shot, 1);
            sim.PutOnBar(user, 0, shot);
            sim.DisableDecisions();
            using var rig = new PresentationRig();
            rig.Config.AimSegments = new ShippedPresentation().LoadConfig().AimSegments;
            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            var projection = new IsoProjection(rig.Scene);
            using var views = CreateViews(sim, rig, watched, clock, projection, out var bodies);
            using var ownedBodies = bodies;
            var selection = new Selection(sim.World, watched, new CharacterPlace(sim.World), new CharacterHealth(sim.World));
            var pointer = new WorldPointer(rig.Scene, projection, watched, views);
            var aiming = new Aiming(sim.World, watched, selection, new CharacterOrders(sim.World, new RecordingCommandSender(), watched), new Controls(), pointer, rig.Config);
            var reader = new AimedPlaceReader(sim.World, watched, views, projection, pointer, aiming);
            using var shape = new AimShape(reader, projection, rig.Scene, rig.Config, rig.Destroyer);
            float frameSeconds = 1f / FramesPerSecond;
            int framesPerTick = FramesPerSecond / sim.GetSingleton<SimConfig>().TicksPerSecond;
            var frameMs = new List<double>();
            int blocked = 0;
            int rebuildsBefore = 0;
            float now = 100f;
            for (int tick = 0; tick < warmUpTicks + measuredTicks; tick++)
            {
                if (tick == warmUpTicks)
                {
                    rebuildsBefore = shape.Rebuilds;
                }

                int leg = tick % (2 * legTicks);
                float along = step * (leg < legTicks ? leg : (2 * legTicks) - leg);
                var place = run.BesideWall + new float2(0f, along - (0.5f * step * legTicks));
                sim.Teleport(user, place);
                sim.Tick();
                for (int frame = 0; frame < framesPerTick; frame++, now += frameSeconds)
                {
                    watched.Refresh();
                    clock.Observe(now);
                    views.Sync(now);
                    selection.Sync();
                    if (!aiming.IsOn)
                    {
                        Assert.That(selection.TrySelect(user), Is.True, "precondition: the walker can be selected");
                        aiming.Begin(user, 0, sim.EntityManager.GetBuffer<SkillBarSlot>(user, true)[0]);
                    }

                    aiming.Sync();
                    PointAt(place, isWall: frame % 2 == 0);
                    double ms = MeasureMs(() => shape.Sync());
                    Assert.That(reader.TryRead(out var aimed), Is.True, "the shot is aimed in every frame");
                    if (tick >= warmUpTicks)
                    {
                        frameMs.Add(ms);
                        blocked += aimed.IsBlocked ? 1 : 0;
                    }
                }
            }

            int rebuilds = shape.Rebuilds - rebuildsBefore;
            double average = frameMs.Average();
            TestContext.WriteLine($"[Stress] an aimed {shot} on the shipped field, its user and the cursor moving, {shape.Mesh!.vertexCount} vertices: {frameMs.Count} frames at {FramesPerSecond} a second, {blocked} blocked: {average:F3} ms per AimShape.Sync, worst {frameMs.Max():F3} ms, {rebuilds} rebuilds");
            Assert.That(rebuilds, Is.EqualTo(frameMs.Count), "every frame laid the shape again");
            Assert.That(blocked, Is.EqualTo(frameMs.Count / 2), "blocked before the wall, clear on the open side");
            Assert.That(average, Is.LessThan(ViewSyncCeilingMs));
            foreach (bool isWall in new[] { true, false })
            {
                PointAt(run.BesideWall, isWall);
                Assert.That(() => shape.Sync(), Is.Not.AllocatingGCMemory(), isWall ? "blocked" : "clear");
            }

            void PointAt(float2 from, bool isWall)
            {
                var target = from + new float2(isWall ? cursorDistance : -cursorDistance, 0f);
                aiming.Point(rig.ToScreen(projection.ToView(target)), isOverUi: false);
            }
        }

        /// <summary>
        /// Aiming at a unit at its dearest: the shipped field (<see cref="BigFieldRun"/>) with at least 500 drawn units, all of which
        /// the pick looks at, and the cursor on another target in every frame and on nobody in every fifth, so the outline moves to
        /// another view, goes and comes back. It writes only a layer whose sprite differs, so no two targets that follow each other
        /// share one: enemies of other kinds; members of another body, one with something in every slot that is drawn, the other two
        /// with other weapons, armor and headwear and nothing in the slots the content has one item for (hiding a layer costs what
        /// showing it does); their bodies, whose name, one of them long, is written anew too.
        /// <see cref="AimedUnitHighlight.Sync"/> alone is timed, its average and its worst frame held under
        /// <see cref="ViewSyncCeilingMs"/>.
        /// </summary>
        /// <param name="mostLayers">
        /// The shown layers of the target with the most: an enemy's body; a member's body, both hands, headwear, armor, gloves, boots,
        /// the cloak's two and the beard, the same on a lying one.
        /// </param>
        [TestCase("holy_bolt", SkillTarget.Enemy, 1)]
        [TestCase("heal", SkillTarget.Ally, 10)]
        [TestCase("resurrection", SkillTarget.FallenAlly, 10)]
        public void AimedUnitHighlight_AnotherTargetEveryFrame_SyncUnderCeiling(string skill, SkillTarget kind, int mostLayers)
        {
            const int unitCount = 500;
            // Longer than a body falls.
            const int warmUpTicks = 15;
            const int measuredTicks = 40;
            // Drawn beyond the least, for units that leave the picture while it runs.
            const int spareUnits = 10;
            const int lethal = 10_000_000;
            // The first target every other time; -1 is nobody.
            int[] round = { 0, 1, 0, 2, -1 };
            string[] enemies = { "bandit", "wolf", "rat" };
            using var run = new BigFieldRun();
            var sim = run.Sim;
            var user = run.Walkers[0];
            sim.SetKnownLevel(user, skill, 1);
            sim.PutOnBar(user, 0, skill);
            sim.DisableDecisions();
            sim.Teleport(user, run.BesideWall);
            var targets = new List<Entity>();
            // In a row on the open side of the wall, clear of each other's drawn bodies.
            for (int i = 0; i < enemies.Length; i++)
            {
                var place = run.BesideWall + new float2(-1.5f * (i + 1), 0f);
                if (kind == SkillTarget.Enemy)
                {
                    targets.Add(sim.SpawnEnemy(enemies[i], "field", place));
                    continue;
                }

                var member = run.Walkers[i + 1];
                Dress(member, i);
                sim.Teleport(member, place);
                if (kind == SkillTarget.FallenAlly)
                {
                    sim.RequestDamage(member, lethal);
                }

                targets.Add(member);
            }

            using var rig = new PresentationRig();
            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            var projection = new IsoProjection(rig.Scene);
            using var views = CreateViews(sim, rig, watched, clock, projection, out var bodies);
            using var ownedBodies = bodies;
            var selection = new Selection(sim.World, watched, new CharacterPlace(sim.World), new CharacterHealth(sim.World));
            var pointer = new WorldPointer(rig.Scene, projection, watched, views);
            var aiming = new Aiming(sim.World, watched, selection, new CharacterOrders(sim.World, new RecordingCommandSender(), watched), new Controls(), pointer, rig.Config);
            var reader = new AimedUnitReader(sim.World, watched, pointer, aiming);
            using var outline = new UnitOutline(rig.Scene, rig.Config, rig.Destroyer);
            var labels = new FieldLabelFactory(rig.Scene, rig.Config, new PixelTextFactory(rig.Config), rig.Destroyer);
            using var ownedLabels = labels;
            using var highlight = new AimedUnitHighlight(sim.World, reader, views, bodies, new SpriteFigures(), outline, labels, rig.Scene, rig.Config, rig.NameColors, rig.Destroyer);
            float frameSeconds = 1f / FramesPerSecond;
            int framesPerTick = FramesPerSecond / sim.GetSingleton<SimConfig>().TicksPerSecond;
            var frameMs = new List<double>();
            float now = 100f;
            sim.Tick();
            watched.Refresh();
            clock.Observe(now);
            views.Sync(now);
            // The rest of the crowd stands farther off on the open side, drawn too.
            for (int missing = unitCount + spareUnits - views.Visible.Count; missing > 0; missing--)
            {
                sim.SpawnEnemy("rat", "field", run.BesideWall + new float2(-7f - (missing % 20) * 0.7f, (missing / 20) * 0.7f));
            }

            int onTarget = 0;
            int fewWrites = 0;
            int mostWrites = 0;
            int mostShown = 0;
            int fewestDrawn = int.MaxValue;
            int shownFrames = 0;
            var nobodyThere = rig.ToScreen(projection.ToView(run.BesideWall + new float2(1000f, 1000f)));
            for (int tick = 0; tick < warmUpTicks + measuredTicks; tick++)
            {
                sim.Tick();
                for (int frame = 0; frame < framesPerTick; frame++, now += frameSeconds)
                {
                    watched.Refresh();
                    clock.Observe(now);
                    views.Sync(now);
                    selection.Sync();
                    if (!aiming.IsOn)
                    {
                        Assert.That(selection.TrySelect(user), Is.True, "precondition: the walker can be selected");
                        aiming.Begin(user, 0, sim.EntityManager.GetBuffer<SkillBarSlot>(user, true)[0]);
                    }

                    aiming.Sync();
                    var target = PointAtNext();
                    int shownLayers = target == Entity.Null ? 0 : ShownLayersOf(target);
                    int writesBefore = outline.Writes;
                    double ms = MeasureMs(() => highlight.Sync());
                    int writes = outline.Writes - writesBefore;
                    if (tick >= warmUpTicks)
                    {
                        frameMs.Add(ms);
                        onTarget += highlight.Shown == target ? 1 : 0;
                        fewWrites += writes < shownLayers ? 1 : 0;
                        mostWrites = Math.Max(mostWrites, writes);
                        mostShown = Math.Max(mostShown, shownLayers);
                        fewestDrawn = Math.Min(fewestDrawn, views.Visible.Count);
                    }
                }
            }

            double average = frameMs.Average();
            TestContext.WriteLine($"[Stress] {skill} aimed at another target in every frame among {fewestDrawn} drawn units on the shipped field: {frameMs.Count} frames at {FramesPerSecond} a second: {average:F3} ms per AimedUnitHighlight.Sync, worst {frameMs.Max():F3} ms, at most {mostWrites} layers written in one");
            Assert.That(fewestDrawn, Is.GreaterThanOrEqualTo(unitCount), "the crowd is drawn");
            Assert.That(onTarget, Is.EqualTo(frameMs.Count), "the one under the cursor, or nobody, is outlined in every frame");
            Assert.That(mostShown, Is.EqualTo(mostLayers), "the layers of the target with the most");
            Assert.That(fewWrites, Is.Zero, "frames that wrote fewer layers than their target shows");

            Assert.That(average, Is.LessThan(ViewSyncCeilingMs));
            Assert.That(frameMs.Max(), Is.LessThan(ViewSyncCeilingMs), "the worst frame");
            // Another body's name is a new string.
            if (kind != SkillTarget.FallenAlly)
            {
                foreach (int _ in round)
                {
                    PointAtNext();
                    Assert.That(() => highlight.Sync(), Is.Not.AllocatingGCMemory());
                }
            }

            Entity PointAtNext()
            {
                int next = round[shownFrames++ % round.Length];
                if (next < 0)
                {
                    aiming.Point(nobodyThere, isOverUi: false);
                    return Entity.Null;
                }

                var target = targets[next];
                aiming.Point(rig.ToScreen(kind == SkillTarget.FallenAlly ? rig.FigureMiddle(ViewOf(target)) : PickMiddleOf(target)), isOverUi: false);
                return target;
            }

            void Dress(Entity member, int number)
            {
                bool isFull = number == 0;
                sim.EntityManager.SetComponentData(member, new Appearance
                {
                    Body = isFull ? BodyType.Male : BodyType.Female,
                    Hair = new ContentId(isFull ? "hair_short" : "hair_long"),
                    Beard = isFull ? new ContentId("beard_full") : default,
                    Skin = new ContentId("skin_light"),
                });
                Wear(member, EquipmentSlotKind.MainHand, "rusty_sword", "iron_sword", "long_sword");
                Wear(member, EquipmentSlotKind.Helmet, "leather_cap", "iron_helmet", "cloth_hood");
                Wear(member, EquipmentSlotKind.Armor, "cloth_armor", "iron_armor", "leather_armor");
                if (isFull)
                {
                    sim.EntityManager.SetComponentData(member, new CharacterName { Value = "Bartholomew Featherstonehaugh of the Northern Marches" });
                    Wear(member, EquipmentSlotKind.OffHand, "wooden_shield");
                    Wear(member, EquipmentSlotKind.Gloves, "cloth_gloves");
                    Wear(member, EquipmentSlotKind.Boots, "cloth_boots");
                    Wear(member, EquipmentSlotKind.Cloak, "cloth_cloak");
                }

                void Wear(Entity wearer, EquipmentSlotKind slot, params string[] items)
                {
                    sim.Equip(wearer, items[number], _layout.SlotOf(slot));
                }
            }

            int ShownLayersOf(Entity unit)
            {
                int count = 0;
                foreach (var layer in ViewOf(unit).Renderers)
                {
                    count += layer.enabled ? 1 : 0;
                }

                return count;
            }

            UnitView ViewOf(Entity unit)
            {
                UnitView? view;
                Assert.That(kind == SkillTarget.FallenAlly ? bodies.TryGetViewOf(unit, out view) : views.TryGetView(unit, out view), Is.True, "precondition: the target is drawn");
                return view!;
            }

            UnityEngine.Vector2 PickMiddleOf(Entity unit)
            {
                // No LINQ: its garbage in every frame would disturb the timing.
                foreach (var visible in views.Visible)
                {
                    if (visible.Entity == unit)
                    {
                        return visible.PickBounds.center;
                    }
                }

                Assert.Fail("precondition: the target is drawn");
                return default;
            }
        }

        /// <summary>Times <see cref="PathLines.Sync"/> for <see cref="PathWalkers"/> walkers on long paths, every frame, and apart the first frame after each tick.</summary>
        /// <param name="isGoalMoved">Moves every walker's last waypoint before each tick, so its line is laid whole.</param>
        private PathLinesRun RunPathLines(bool isGoalMoved)
        {
            const int warmUpTicks = 5;
            const int measuredTicks = 40;
            const float step = 0.2f;
            const float goalShift = 0.25f;
            var content = new CrowdedContent().Create(1, 1, _locationSize);
            content.Locations.Find(location => location.Key == "crowd0").SpawnZones.Clear();
            using var sim = new SimTestWorld(content);
            using var rig = new PresentationRig();
            sim.Tick();
            sim.ActiveCharacterLimit = PathWalkers + 1;
            var characters = new Entity[PathWalkers];
            for (int i = 0; i < PathWalkers; i++)
            {
                characters[i] = sim.Hire($"walker{i}", "warrior");
            }

            var group = sim.CreateGroup(characters);
            sim.SendGroup(group, "crowd0");
            sim.Observe(group);
            TickUntilUnitCount(sim, "crowd0", PathWalkers);
            sim.DisableDecisions();
            sim.DisableSystem<UnitMovementSystem>();
            var origin = sim.ToWorld("crowd0", float2.zero);
            var entityManager = sim.EntityManager;
            for (int i = 0; i < PathWalkers; i++)
            {
                var start = new float2(1.5f + 0.5f * i, 2f);
                sim.Teleport(characters[i], start);
                var waypoints = entityManager.GetBuffer<PathWaypoint>(characters[i]);
                waypoints.Clear();
                for (int w = 0; w < PathWaypoints; w++)
                {
                    // Four legs of five waypoints, up to y = 27 and back down, a little to the right each leg; the first leg
                    // starts at y = 9.5, so its first waypoint (y = 13) stays well ahead of the feet, which walk 9 cells in the
                    // run (a feet segment shorter than PathFeetClear is laid whole).
                    int leg = w / 5;
                    float along = (w % 5 + 1) / 5f;
                    float y = leg % 2 == 0 ? math.lerp(leg == 0 ? 9.5f : 2f, 27f, along) : math.lerp(27f, 2f, along);
                    waypoints.Add(new PathWaypoint { Position = origin + new float2(start.x + 0.25f * (leg + (along >= 1f ? 1 : 0)), y) });
                }

                var goal = waypoints[PathWaypoints - 1].Position;
                entityManager.SetComponentData(characters[i], new MoveIntent { TargetPosition = goal });
                // The movement went off in the middle of their battle cries and would leave them held (PathState.IsHeld) for good.
                entityManager.SetComponentData(characters[i], new PathState { PlannedTarget = goal });
                entityManager.SetComponentEnabled<MoveIntent>(characters[i], true);
            }

            var watched = new WatchedLocation(sim.World);
            var clock = new TickClock(sim.World);
            var projection = new IsoProjection(rig.Scene);
            using var views = CreateViews(sim, rig, watched, clock, projection, out var bodies);
            using var ownedBodies = bodies;
            var selection = new Selection(sim.World, watched, new CharacterPlace(sim.World), new CharacterHealth(sim.World));
            var settings = TestSettings.Make();
            settings.Paths = PathDisplay.All;
            using var lines = new PathLines(sim.World, watched, views, selection, settings, projection, rig.Scene, rig.Config, rig.Destroyer);
            float frameSeconds = 1f / FramesPerSecond;
            float tickSeconds = 1f / sim.GetSingleton<SimConfig>().TicksPerSecond;
            int framesPerTick = (int)math.round(tickSeconds / frameSeconds);
            var run = new PathLinesRun();
            float now = 100f;
            for (int tick = 0; tick < warmUpTicks + measuredTicks; tick++)
            {
                if (tick == warmUpTicks)
                {
                    run.WholeBeforeMeasured = lines.FullRebuilds;
                }

                foreach (var character in characters)
                {
                    sim.Teleport(character, sim.LocalPosition(character) + new float2(0f, step));
                    if (isGoalMoved)
                    {
                        var waypoints = entityManager.GetBuffer<PathWaypoint>(character);
                        var goal = waypoints[PathWaypoints - 1];
                        goal.Position.x += tick % 2 == 0 ? goalShift : -goalShift;
                        waypoints[PathWaypoints - 1] = goal;
                    }
                }

                sim.Tick();
                for (int frame = 0; frame < framesPerTick; frame++, now += frameSeconds)
                {
                    watched.Refresh();
                    clock.Observe(now);
                    views.Sync(now);
                    selection.Sync();
                    double ms = MeasureMs(lines.Sync);
                    if (tick >= warmUpTicks)
                    {
                        run.FrameMs.Add(ms);
                        (frame == 0 && isGoalMoved ? run.WholeFrameMs : run.OtherFrameMs).Add(ms);
                    }
                }
            }

            foreach (var character in characters)
            {
                Assert.That(lines.TryGet(character, out var line), Is.True, "every walker's line is drawn");
                run.Vertices += line!.VertexCount;
            }

            run.Rebuilds = lines.Rebuilds;
            run.FullRebuilds = lines.FullRebuilds;
            return run;
        }

        /// <summary>
        /// Hires warriors (the shipped warrior's look) named geared0.., each wearing a shipped weapon, armor and boots with
        /// looks; every even one also a helmet, so every odd one is bareheaded and draws its hair (the crowd draws both the
        /// helmet and the hair layer).
        /// </summary>
        private Entity[] HireGeared(SimTestWorld sim, int count)
        {
            var characters = new Entity[count];
            for (int i = 0; i < count; i++)
            {
                characters[i] = sim.Hire($"geared{i}", "warrior");
                sim.Equip(characters[i], "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
                if (i % 2 == 0)
                {
                    sim.Equip(characters[i], "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
                }

                sim.Equip(characters[i], "cloth_armor", _layout.SlotOf(EquipmentSlotKind.Armor));
                sim.Equip(characters[i], "cloth_boots", _layout.SlotOf(EquipmentSlotKind.Boots));
            }

            Assert.That(characters, Has.None.EqualTo(Entity.Null), "precondition: every hire was accepted");
            return characters;
        }

        private UnitViews CreateViews(SimTestWorld sim, PresentationRig rig, WatchedLocation watched, TickClock clock, IsoProjection projection, out Bodies bodies)
        {
            return rig.CreateUnitViews(sim, watched, clock, projection, out bodies);
        }

        private int CountHealthBars(UnitViews views, Entity[] characters)
        {
            return characters.Count(character => views.TryGetView(character, out var view) && view.HealthBar.gameObject.activeSelf);
        }

        /// <summary>
        /// How many of the characters' views draw a shipped appearance body (the warrior's rig) with their four layers over it
        /// shown: weapon, armor, boots, and the helmet or (bareheaded) the hair.
        /// </summary>
        private int DrawnAsGearedWarriors(UnitViews views, PresentationRig rig, Entity[] characters)
        {
            var appearance = rig.Assets.Appearance;
            Assert.That(appearance, Is.Not.Null, "the shipped appearance");
            int drawn = 0;
            foreach (var character in characters)
            {
                if (views.TryGetView(character, out var view) && (IsOf(appearance!.MaleBody, view.Look) || IsOf(appearance.FemaleBody, view.Look))
                    && view.Renderers[(int)UnitLayer.MainHand].enabled
                    && view.Renderers[(int)UnitLayer.Helmet].enabled != view.Renderers[(int)UnitLayer.Hair].enabled
                    && view.Renderers[(int)UnitLayer.Armor].enabled && view.Renderers[(int)UnitLayer.Boots].enabled)
                {
                    drawn++;
                }
            }

            return drawn;
        }

        private bool IsOf(BodySets body, BodyLook? look) => body.Sets.Exists(entry => entry.Look == look);

        /// <summary>How many of the characters' views show a layer.</summary>
        private int CountShown(UnitViews views, Entity[] characters, UnitLayer layer)
        {
            int count = 0;
            foreach (var character in characters)
            {
                if (views.TryGetView(character, out var view) && view.Renderers[(int)layer].enabled)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Every living enemy of a location holds the effect with its full time, each of one of the <paramref name="sources"/>:
        /// the effect alone, put there by hand after a tick, so that the next frame shows it on all of them.
        /// </summary>
        private void HoldByEveryEnemy(SimTestWorld sim, string locationKey, string effectKey, Entity[] sources)
        {
            var id = new ContentId(effectKey);
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            int ticks = content.Effects[content.FindEffect(id)].DurationTicks;
            foreach (var unit in UnitsIn(sim, locationKey))
            {
                if (!sim.EntityManager.HasComponent<EnemyUnit>(unit) || sim.EntityManager.IsComponentEnabled<Dead>(unit))
                {
                    continue;
                }

                // Not the entity's index, which differs from run to run.
                var source = sources[(int)(sim.EntityManager.GetComponentData<PersistentId>(unit).Value % (ulong)sources.Length)];
                var effects = sim.EntityManager.GetBuffer<ActiveEffect>(unit);
                Remove(effects, id);
                effects.Add(new ActiveEffect { EffectId = id, Source = source, RemainingTicks = ticks, Level = 1, PowerPercent = 100, AppliedTick = sim.CurrentTick });
            }
        }

        /// <summary>Takes the effect off everyone in the location.</summary>
        private void ClearEffect(SimTestWorld sim, string locationKey, string effectKey)
        {
            foreach (var unit in UnitsIn(sim, locationKey))
            {
                Remove(sim.EntityManager.GetBuffer<ActiveEffect>(unit), new ContentId(effectKey));
            }
        }

        private void Remove(DynamicBuffer<ActiveEffect> effects, ContentId id)
        {
            for (int i = effects.Length - 1; i >= 0; i--)
            {
                if (effects[i].EffectId == id)
                {
                    effects.RemoveAt(i);
                }
            }
        }

        /// <summary>The units whose view shows the held effect; without a check, any mark counts.</summary>
        private int CountMarked(UnitViews views, Func<UnitView, bool>? isMarked)
        {
            isMarked ??= view => view.HolderTint != UnityEngine.Color.white || (view.MarkRenderer != null && view.MarkRenderer.enabled);
            int count = 0;
            foreach (var unit in views.Visible)
            {
                if (views.TryGetView(unit.Entity, out var view) && isMarked(view))
                {
                    count++;
                }
            }

            return count;
        }

        private bool IsWalking(UnitViews views, Entity unit) => views.TryGetView(unit, out var view) && view.Clip == UnitClip.Walk;

        private int CountPlaying(UnitViews views, UnitClip clip)
        {
            int count = 0;
            foreach (var unit in views.Visible)
            {
                if (views.TryGetView(unit.Entity, out var view) && view.Clip == clip)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Where <paramref name="count"/> units stand one cell behind (x + 1, y + 1) a Walls tile whose own cell there is free,
        /// spread evenly over such tiles of the field of this size, in cell order; cell centers, in local positions. Only within the
        /// field's outline: the drawn walls go on past it, where no unit stands.
        /// </summary>
        private float2[] StandingBehindWalls(Tilemap walls, int2 size, int count)
        {
            var free = PlacesBehindWalls(walls, size);
            Assert.That(free.Count, Is.GreaterThanOrEqualTo(count), "precondition: enough walls to stand behind");
            return SpreadOver(free, count);
        }

        /// <summary>Every place of <see cref="StandingBehindWalls"/>, in cell order.</summary>
        private List<float2> PlacesBehindWalls(Tilemap walls, int2 size)
        {
            var bounds = walls.cellBounds;
            var end = bounds.max - Vector3Int.one;
            int tileCount = walls.GetTilesRangeCount(bounds.min, end);
            var cells = new Vector3Int[tileCount];
            var tiles = new TileBase[tileCount];
            tileCount = walls.GetTilesRangeNonAlloc(bounds.min, end, cells, tiles);
            var outline = FieldOutline(size);
            var lowCells = FieldLowCells();
            var free = new List<float2>();
            for (int i = 0; i < tileCount; i++)
            {
                var behind = cells[i] + new Vector3Int(1, 1, 0);
                var wall = new float2(cells[i].x + 0.5f, cells[i].y + 0.5f);
                if (outline.Distance(wall) < 0f && outline.Distance(wall + 1f) < 0f && !walls.HasTile(behind) && !lowCells.Contains(new int2(behind.x, behind.y)))
                {
                    free.Add(wall + 1f);
                }
            }

            return free;
        }

        /// <summary>So many of the places, evenly spread over their order.</summary>
        private float2[] SpreadOver(List<float2> places, int count)
        {
            var spread = new float2[count];
            for (int i = 0; i < count; i++)
            {
                spread[i] = places[i * places.Count / count];
            }

            return spread;
        }

        /// <summary>
        /// Points the camera at the screen of the field with most props over the places behind walls, each prop once; the places lie
        /// two cells or more apart, where a unit stays on the screen through its walk (of the screens over every tenth cell). Gives
        /// <paramref name="count"/> of them. If it has fewer, the rest stand on its other free cells, as far apart.
        /// </summary>
        private float2[] StandingSpreadOnFullestScreen(PresentationFrame frame, PresentationRig rig, int count)
        {
            const int stride = 10;
            var walls = frame.Map.Instance!.Walls;
            var size = frame.Watched.Size;
            var behindWalls = PlacesBehindWalls(walls, size);
            var fullest = new List<float2>();
            var middle = float2.zero;
            var over = new List<int>();
            var covering = new HashSet<int>();
            int mostProps = 0;
            for (int y = stride; y < size.y; y += stride)
            {
                for (int x = stride; x < size.x; x += stride)
                {
                    PointCamera(frame, rig, new float2(x, y));
                    var places = new List<float2>();
                    AddApart(places, behindWalls, frame, rig.Scene.ScreenRect());
                    covering.Clear();
                    foreach (var place in places)
                    {
                        FindPropsOverRat(frame, rig, place, over);
                        covering.UnionWith(over);
                    }

                    if (covering.Count > mostProps)
                    {
                        mostProps = covering.Count;
                        fullest = places;
                        middle = new float2(x, y);
                    }
                }
            }

            PointCamera(frame, rig, middle);
            int ownWalls = math.min(fullest.Count, count);
            if (fullest.Count < count)
            {
                var all = new List<float2>(fullest);
                AddApart(all, FreePlaces(walls, size), frame, rig.Scene.ScreenRect());
                Assert.That(all.Count, Is.GreaterThanOrEqualTo(count), "precondition: enough free cells apart on the screen");
                var rest = SpreadOver(all.GetRange(fullest.Count, all.Count - fullest.Count), count - fullest.Count);
                fullest.AddRange(rest);
            }

            TestContext.WriteLine($"[Stress] prop fade, the fullest screen is over {middle}: {ownWalls} of {count} units behind a wall of their own, {mostProps} props over those places");
            return SpreadOver(fullest, count);
        }

        /// <summary>
        /// <paramref name="count"/> places on the camera's screen, two cells or more apart, taken from the field's free cells in
        /// the order of how many props are over a rat standing there, the most first; cell order among equals.
        /// </summary>
        private float2[] StandingUnderMostProps(PresentationFrame frame, PresentationRig rig, int count)
        {
            var over = new List<int>();
            var ranked = FreePlaces(frame.Map.Instance!.Walls, frame.Watched.Size).OrderByDescending(PropsOver).ToList();
            var places = new List<float2>();
            AddApart(places, ranked, frame, rig.Scene.ScreenRect());
            Assert.That(places.Count, Is.GreaterThanOrEqualTo(count), "precondition: enough free cells apart on the screen");
            return places.GetRange(0, count).ToArray();

            int PropsOver(float2 place)
            {
                FindPropsOverRat(frame, rig, place, over);
                return over.Count;
            }
        }

        /// <summary>Puts into <paramref name="over"/> the props over a rat standing at <paramref name="place"/>.</summary>
        private void FindPropsOverRat(PresentationFrame frame, PresentationRig rig, float2 place, List<int> over)
        {
            var body = rig.Looks.PickBoundsOf(rig.Looks.ForEnemy(new ContentId("rat"), 0));
            UnityEngine.Vector2 feet = frame.Projection.ToView(place);
            over.Clear();
            frame.Props.FindCovering(new UnityEngine.Rect(feet + body.position, body.size), feet, over);
        }

        /// <summary>The field's cells within its outline with no Walls tile and nothing low, by row; cell centers, in local positions.</summary>
        private List<float2> FreePlaces(Tilemap walls, int2 size)
        {
            var outline = FieldOutline(size);
            var lowCells = FieldLowCells();
            var free = new List<float2>();
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    var place = new float2(x + 0.5f, y + 0.5f);
                    if (outline.Distance(place) < 0f && !walls.HasTile(new Vector3Int(x, y, 0)) && !lowCells.Contains(new int2(x, y)))
                    {
                        free.Add(place);
                    }
                }
            }

            return free;
        }

        /// <summary>Adds the places on the screen through a whole walk, with a body's width to spare, each two cells or more from every one before it.</summary>
        private void AddApart(List<float2> places, List<float2> candidates, PresentationFrame frame, UnityEngine.Rect screen)
        {
            const float apart = 2f;
            const float bodySpare = 1f;
            screen.min += new UnityEngine.Vector2(bodySpare, bodySpare);
            screen.max -= new UnityEngine.Vector2(bodySpare, bodySpare);
            var walk = new float2(PropFadeLegTicks * PropFadeStep, 0f);
            foreach (var place in candidates)
            {
                if (screen.Contains(frame.Projection.ToView(place)) && screen.Contains(frame.Projection.ToView(place + walk))
                    && !places.Exists(other => math.cmax(math.abs(other - place)) < apart))
                {
                    places.Add(place);
                }
            }
        }

        /// <summary>The camera at MaxZoom over a place of the drawn location.</summary>
        private void PointCamera(PresentationFrame frame, PresentationRig rig, float2 middle)
        {
            var place = rig.Scene.ViewRoot.TransformPoint(frame.Projection.ToView(middle));
            rig.Scene.Camera.transform.position = new UnityEngine.Vector3(place.x, place.y, -10f);
            rig.Scene.Camera.orthographicSize = rig.Config.MaxZoom;
        }

        /// <summary>
        /// Finds the props over every unit in <paramref name="searched"/>, as PropFade does: the search alone, at least, since what
        /// PropFade does with each prop it finds is not in it. Returns how many it found, a prop once for each unit under it.
        /// </summary>
        private int FindCovering(PresentationFrame frame, UnityEngine.Rect searched, List<int> over)
        {
            int found = 0;
            foreach (var unit in frame.Units.Visible)
            {
                if (searched.Overlaps(unit.PickBounds))
                {
                    over.Clear();
                    frame.Props.FindCovering(unit.PickBounds, unit.Feet, over);
                    found += over.Count;
                }
            }

            return found;
        }

        /// <summary>Puts into <paramref name="covering"/> the props over any unit in <paramref name="searched"/>, each once.</summary>
        private void ReadCovering(PresentationFrame frame, UnityEngine.Rect searched, List<int> over, HashSet<int> covering)
        {
            covering.Clear();
            foreach (var unit in frame.Units.Visible)
            {
                if (searched.Overlaps(unit.PickBounds))
                {
                    over.Clear();
                    frame.Props.FindCovering(unit.PickBounds, unit.Feet, over);
                    covering.UnionWith(over);
                }
            }
        }

        /// <summary>The units on the screen with a tree of the forest past the map's edge over them.</summary>
        private int CountUnderStrip(PresentationFrame frame, UnityEngine.Rect screen)
        {
            int count = 0;
            var over = new List<int>();
            foreach (var unit in frame.Units.Visible)
            {
                over.Clear();
                frame.Props.FindCovering(unit.PickBounds, unit.Feet, over);
                bool isUnderStrip = over.Exists(prop => frame.Props.CellOf(prop).x < 0 || frame.Props.CellOf(prop).y < 0);
                count += isUnderStrip && screen.Overlaps(unit.PickBounds) ? 1 : 0;
            }

            return count;
        }

        /// <summary>
        /// Where <paramref name="count"/> units stand in the field's lowest rows, the lowest first, on every free cell of the 60
        /// around <paramref name="middle"/> along x; cell centers, in local positions.
        /// </summary>
        private float2[] StandingByLowSide(Tilemap walls, float middle, int count)
        {
            const int reach = 30;
            var lowCells = FieldLowCells();
            var standing = new List<float2>();
            for (int y = 0; standing.Count < count; y++)
            {
                for (int x = (int)middle - reach; x < (int)middle + reach && standing.Count < count; x++)
                {
                    if (!walls.HasTile(new Vector3Int(x, y, 0)) && !lowCells.Contains(new int2(x, y)))
                    {
                        standing.Add(new float2(x + 0.5f, y + 0.5f));
                    }
                }

                Assert.That(y, Is.LessThan(12), "precondition: enough free cells by the side");
            }

            return standing.ToArray();
        }

        /// <summary>The outline of the shipped field, on a map of this size.</summary>
        private MapOutline FieldOutline(int2 size)
        {
            return FieldAsset().Edges.OutlineOf(size);
        }

        /// <summary>The shipped field's low cells, fences and deep water, from the painted map: the drawn one's Ground has lost the water.</summary>
        private HashSet<int2> FieldLowCells()
        {
            var field = FieldAsset();
            return new MapReader().Read(field.Map!, field.name, field.SpawnZones.Select(zone => zone.Tile!).ToArray(), isHub: false).LowCells.ToHashSet();
        }

        private LocationAsset FieldAsset()
        {
            return (LocationAsset)new ShippedContent().LoadCatalog().Assets.Find(asset => asset is LocationAsset && asset.name == "field");
        }

        private int CountOnScreen(UnitViews views, UnityEngine.Rect screen)
        {
            int count = 0;
            foreach (var unit in views.Visible)
            {
                count += screen.Overlaps(unit.PickBounds) ? 1 : 0;
            }

            return count;
        }

        /// <summary>One rendered frame at <paramref name="now"/>: refresh and clock as the loop does, then the timed view sync.</summary>
        private double SyncAt(WatchedLocation watched, TickClock clock, UnitViews views, float now)
        {
            watched.Refresh();
            clock.Observe(now);
            long start = Stopwatch.GetTimestamp();
            views.Sync(now);
            return ElapsedMs(start);
        }

        private double MeasureMs(Action action)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            return ElapsedMs(start);
        }

        /// <summary>How often the action allocates managed memory, counted as Is.AllocatingGCMemory does.</summary>
        private int AllocationsOf(Action action)
        {
            var recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            // It may be on from the start.
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            try
            {
                action();
            }
            finally
            {
                recorder.enabled = false;
                recorder.CollectFromAllThreads();
            }

            return recorder.sampleBlockCount;
        }

        private double ElapsedMs(long start)
        {
            double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            _measured.Add(ms);
            return ms;
        }

        /// <summary>
        /// Orders every unit 3 cells along x in one direction. Ordered every 10 ticks, a unit walks 2.5 cells (2.5 cells per
        /// second) and turns before it arrives, so all keep walking, in step, within 2.5 cells right of where they started.
        /// </summary>
        private void OrderShuttle(SimTestWorld sim, Entity[] units, float direction)
        {
            foreach (var unit in units)
            {
                sim.OrderMove(unit, sim.LocalPosition(unit) + new float2(3f * direction, 0f));
            }
        }

        /// <summary>How many units moved since the last call; stores their new positions.</summary>
        private int CountMoved(SimTestWorld sim, Entity[] units, float2[] positions)
        {
            int moved = 0;
            for (int i = 0; i < units.Length; i++)
            {
                var position = sim.LocalPosition(units[i]);
                moved += math.distance(position, positions[i]) > 0.01f ? 1 : 0;
                positions[i] = position;
            }

            return moved;
        }

        /// <summary>The systems that took the most time, as "name ms" in descending order, divided by <paramref name="ticks"/>.</summary>
        private string Split(Dictionary<string, double> msBySystem, int ticks)
        {
            return default(SystemTimes).Slowest(msBySystem, ticks);
        }

        /// <summary>
        /// The systems that work for stances, mana and effects (Plan 06 M4), then those of the enemies' rules (Plan 08 M1), as
        /// <see cref="Split"/> prints them.
        /// </summary>
        private string Named(Dictionary<string, double> msBySystem, int ticks)
        {
            var systems = new[]
            {
                nameof(ToggleUpkeepSystem), nameof(RegenerationSystem), nameof(ApplyEffectSystem), nameof(EffectTickSystem), nameof(RecalculateStatsSystem),
                nameof(EnemyDecisionSystem), nameof(CallForHelpSystem), nameof(HealLedOutSystem),
            };
            return TimesOf(systems, msBySystem, ticks);
        }

        /// <summary>The systems that decide, walk and shoot (Plan 06 M5), as <see cref="Split"/> prints them.</summary>
        private string Shooting(Dictionary<string, double> msBySystem, int ticks)
        {
            var systems = new[] { nameof(CharacterDecisionSystem), nameof(EnemyDecisionSystem), nameof(UnitMovementSystem), nameof(SkillExecutionSystem), nameof(SkillImpactSystem), nameof(ProjectileFlightSystem) };
            return TimesOf(systems, msBySystem, ticks);
        }

        /// <summary>The systems that start swings and land their hits (Plan 06 M6), as <see cref="Split"/> prints them.</summary>
        private string Striking(Dictionary<string, double> msBySystem, int ticks)
        {
            var systems = new[] { nameof(CharacterDecisionSystem), nameof(CounterSystem), nameof(SkillExecutionSystem), nameof(SkillImpactSystem), nameof(ProjectileFlightSystem), nameof(ApplyDamageSystem) };
            return TimesOf(systems, msBySystem, ticks);
        }

        /// <summary>The systems that land the hits a shield may block, and those the stance and the wall work (Plan 07 M4), as <see cref="Split"/> prints them.</summary>
        private string Blocking(Dictionary<string, double> msBySystem, int ticks)
        {
            var systems = new[] { nameof(SkillImpactSystem), nameof(ProjectileFlightSystem), nameof(ApplyDamageSystem), nameof(CharacterDecisionSystem), nameof(SkillExecutionSystem), nameof(ToggleUpkeepSystem), nameof(ApplyEffectSystem), nameof(EffectTickSystem), nameof(RecalculateStatsSystem) };
            return TimesOf(systems, msBySystem, ticks);
        }

        /// <summary>The systems that raise the dead and taunt (Plan 06 M7), as <see cref="Split"/> prints them.</summary>
        private string Raising(Dictionary<string, double> msBySystem, int ticks)
        {
            var systems = new[] { nameof(CharacterDecisionSystem), nameof(EnemyDecisionSystem), nameof(UnitMovementSystem), nameof(ReviveSystem), nameof(ApplyEffectSystem), nameof(EffectTickSystem), nameof(RecalculateStatsSystem) };
            return TimesOf(systems, msBySystem, ticks);
        }

        /// <summary>The systems that heal, bless and give mana (Plan 07 M3), as <see cref="Split"/> prints them.</summary>
        private string Caring(Dictionary<string, double> msBySystem, int ticks)
        {
            var systems = new[] { nameof(CharacterDecisionSystem), nameof(ApplyDamageSystem), nameof(SkillImpactSystem), nameof(RestoreManaSystem), nameof(ApplyEffectSystem), nameof(EffectTickSystem), nameof(RecalculateStatsSystem) };
            return TimesOf(systems, msBySystem, ticks);
        }

        /// <summary>The systems a charge goes through (Plan 06 M8), as <see cref="Split"/> prints them.</summary>
        private string Charging(Dictionary<string, double> msBySystem, int ticks)
        {
            var systems = new[] { nameof(CharacterDecisionSystem), nameof(EnemyDecisionSystem), nameof(PhysicsSystemGroup), nameof(UnitMovementSystem), nameof(SkillExecutionSystem), nameof(ChargeSystem), nameof(SkillImpactSystem), nameof(ApplyEffectSystem) };
            return TimesOf(systems, msBySystem, ticks);
        }

        /// <summary>The systems of these names, in this order, as "name ms".</summary>
        private string TimesOf(string[] systems, Dictionary<string, double> msBySystem, int ticks)
        {
            return string.Join(", ", systems.Select(system => $"{system} {msBySystem.Single(entry => entry.Key.Split('.').Last() == system).Value / ticks:F4}"));
        }

        /// <summary>The walled crowd whose tanks loop the area skills in melee.</summary>
        private CrowdRun AreaCrowd(int tanks = TanksPerSpreadLocation, bool isAutoAttackOff = false)
        {
            return new CrowdRun(12, EnemiesPerSpreadLocation, tanks, _locationSize, walled: true, arms: Blades(isAutoAttackOff));
        }

        /// <summary>The provoked shooting crowd whose tanks loop Power shot that bursts.</summary>
        private CrowdRun BurstingCrowd(int tanks = TanksPerSpreadLocation, bool isAutoAttackOff = false, int enemies = EnemiesPerSpreadLocation)
        {
            return new CrowdRun(12, enemies, tanks, _locationSize, walled: true, provoked: true, arms: BurstingBows(isAutoAttackOff));
        }

        /// <summary>The one crowded location whose tanks loop the area skills in melee.</summary>
        private CrowdRun DenseAreaCrowd(bool areRatsOneClan = false)
        {
            var arms = Blades();
            arms.AreRatsOneClan = areRatsOneClan;
            return new CrowdRun(1, enemiesPerLocation: 192, tanksPerLocation: 8, _locationSize, arms: arms);
        }

        /// <summary>The walled crowd with spears in Bulwark, with shields or without.</summary>
        private CrowdRun ShieldCrowd(bool isShotAt, bool hasShields = true)
        {
            return new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize, walled: true, provoked: isShotAt, arms: Spears(isShotAt, hasShields));
        }

        /// <summary>Measures the crowd with shields under the ceilings, prints it beside the one without and asserts that it blocked.</summary>
        private CrowdRun MeasureShields(string label, bool isShotAt, int fewestBlocks)
        {
            var run = ShieldCrowd(isShotAt);

            double millisecondsPerTick = run.Measure();

            Print(label, run, millisecondsPerTick);
            TestContext.WriteLine($"[Stress]   {run.Blocks.Describe()}");
            if (isShotAt)
            {
                PrintRequests(run);
            }

            foreach (bool hasShields in new[] { true, false })
            {
                var bySystem = ShieldCrowd(isShotAt, hasShields);
                var splits = new List<Dictionary<string, double>>();
                Print($"by system, {(hasShields ? "with" : "without")} shields (jobs completed after each system, so slower than a plain tick)", bySystem, bySystem.Measure(splits));
                TestContext.WriteLine($"[Stress]   {bySystem.Blocks.Describe()}");
                TestContext.WriteLine($"[Stress]   average ms per tick: {Split(Sum(splits), MeasuredTicks)}; of it {Blocking(Sum(splits), MeasuredTicks)}");
                Assert.That(bySystem.Blocks.Blocks.Sum(), hasShields ? Is.GreaterThan(0) : Is.Zero, "only shields block");
            }

            int tanks = 12 * TanksPerSpreadLocation;
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            Assert.That(run.SpawnTickMs, Is.LessThan(SpawnTickCeilingMs), "the spawn tick");
            Assert.That(run.Blocks.LeastDefense, Is.GreaterThan(0), "every tank has BlockDefense after every tick");
            Assert.That(run.Blocks.Awake.Min(), Is.EqualTo(tanks), "tanks in Bulwark after every tick");
            Assert.That(run.Blocks.Walled, Has.Count.EqualTo(tanks / 2), "tanks that were behind a Shield wall");
            Assert.That(run.Blocks.Blocks.Sum(), Is.GreaterThan(run.Blocks.Expected.Sum() / 2.0), "blocks beside those to be expected of the hits and the chances");
            Assert.That(run.Blocks.Blocks.Sum(), Is.GreaterThan(fewestBlocks), "blocks");
            run.AssertTanksFoughtThroughout();
            return run;
        }

        /// <summary>The walled crowd whose rats all bleed, burn and are poisoned, and live through it for long.</summary>
        private CrowdRun WoundedCrowd()
        {
            return new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize, walled: true, arms: new CrowdArms { IsWounding = true, RatMaxHp = 300 });
        }

        /// <summary>The walled crowd of many tanks that die and can raise each other.</summary>
        private CrowdRun RaiserCrowd(bool loopsRaising = true)
        {
            return new CrowdRun(RaiserLocations, EnemiesPerArcherLocation, ManyTanks, _locationSize, walled: true, arms: Raisers(BodiesPerGroup, loopsRaising));
        }

        /// <summary>One location whose tanks are all one group, among its fight, and loop the shipped heal besides.</summary>
        private CrowdRun OneGroupOfRaisers()
        {
            var arms = Raisers(OneGroupBodies);
            arms.Looped = new[] { HealerContent.Heal };
            return new CrowdRun(1, EnemiesPerArcherLocation, OneGroupMembers, _locationSize, walled: true, arms: arms, groupSize: OneGroupMembers);
        }

        /// <summary>One wide location whose rats, all provoked, charge at the tanks.</summary>
        private CrowdRun EnemyChargers(bool areAtTheFarthest = false)
        {
            var arms = ChargingRats();
            arms.AreChargesAtTheFarthest = areAtTheFarthest;
            return new CrowdRun(1, enemiesPerLocation: 192, tanksPerLocation: 8, new int2(ChargeFieldSize, ChargeFieldSize), provoked: true, arms: arms);
        }

        /// <summary>One walled location whose tanks are all one group and loop the charge.</summary>
        private CrowdRun OneGroupOfChargers()
        {
            return new CrowdRun(1, EnemiesPerArcherLocation, OneGroupMembers, _locationSize, walled: true, arms: Chargers(), groupSize: OneGroupMembers);
        }

        /// <summary>One walled location whose tanks are all one group of Clerics with a staff; the rats survive several blows.</summary>
        private CrowdRun OneGroupOfClerics()
        {
            var arms = new CrowdArms
            {
                Weapon = HealerContent.WoodenStaff,
                Looped = new[] { HealerContent.GroupHeal, HealerContent.Renewal, HealerContent.Heal, HealerContent.ManaTransfer, HealerContent.WarBlessing, HealerContent.GuardBlessing },
                IsCaring = true,
                RatMaxHp = 300,
            };
            return new CrowdRun(1, EnemiesPerArcherLocation, OneGroupMembers, _locationSize, walled: true, arms: arms, groupSize: OneGroupMembers);
        }

        /// <summary>The provoked walled crowd whose tanks loop the taunt, or only have it on the bar.</summary>
        private CrowdRun TauntingCrowd(bool loopsTaunt = true)
        {
            return new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize, walled: true, provoked: true, arms: Taunters(loopsTaunt));
        }

        /// <summary>The rats survive several blows, so the fight goes on around the bodies.</summary>
        private CrowdArms Raisers(int bodies, bool loopsRaising = true)
        {
            return new CrowdArms { Weapon = ReviveContent.Staff, BodiesPerGroup = bodies, LoopsRaising = loopsRaising, RatMaxHp = 300 };
        }

        /// <summary>
        /// The shipped taunt every 30 ticks, half as long as it lasts, so that taunts always overlap; the rats survive long
        /// enough to crowd around the tanks.
        /// </summary>
        private CrowdArms Taunters(bool loopsTaunt)
        {
            return new CrowdArms { Looped = new[] { TauntContent.Taunt }, LoopsTaunt = loopsTaunt, LoopedCooldownTicks = 30, RatMaxHp = 1000 };
        }

        /// <summary>The shipped force wave every 20 ticks, six times as often as shipped; the rats survive several flights.</summary>
        private CrowdArms Staffs()
        {
            return new CrowdArms { Weapon = "wooden_staff", Looped = new[] { PushContent.Wave }, LoopedCooldownTicks = 20, RatMaxHp = 300 };
        }

        private CrowdRun MageCrowd()
        {
            return new CrowdRun(12, EnemiesPerArcherLocation, ManyTanks, _locationSize, walled: true, provoked: true, arms: Mages());
        }

        /// <summary>The shipped mage's skills every 40 ticks, the buff among them, so that it always holds; the rats survive several bursts.</summary>
        private CrowdArms Mages()
        {
            return new CrowdArms
            {
                Weapon = MageContent.TallStaff,
                Looped = new[] { MageContent.IceSpikes, MageContent.RingOfFrost, MageContent.Fireball, MageContent.Meteor },
                Upgrades = new[] { MageContent.Ignite },
                LoopedCooldownTicks = 40,
                RatMaxHp = 2500,
            };
        }

        /// <summary>The shipped charge every 20 ticks, six times as often as shipped, at rats that die of a few blows.</summary>
        private CrowdArms Chargers()
        {
            return new CrowdArms { Weapon = "iron_sword", Looped = new[] { ChargeContent.Charge }, LoopedCooldownTicks = 20, RatMaxHp = 100 };
        }

        /// <summary>A boar's charge every 20 ticks, five times as often as shipped, of rats that survive several blows.</summary>
        private CrowdArms ChargingRats()
        {
            return new CrowdArms { Weapon = "iron_sword", AreRatsCharging = true, LoopedCooldownTicks = 20, RatMaxHp = 300 };
        }

        /// <summary>
        /// The shipped area skills in melee, with an axe; every second tank has a sword, with which it skips the Cleave it loops. The rats
        /// survive several blows, so one hit by a first spin is there for the second.
        /// </summary>
        private CrowdArms Blades(bool isAutoAttackOff = false)
        {
            return new CrowdArms
            {
                Weapon = "hatchet",
                WeaponOfEverySecond = "iron_sword",
                Looped = new[] { "blade_storm", "cleave" },
                LoopedByEverySecond = new[] { "double_strike" },
                Upgrades = new[] { "second_spin" },
                IsAutoAttackOff = isAutoAttackOff,
                RatMaxHp = 300,
            };
        }

        /// <summary>The Guardian's spear in Bulwark, with the shield beside it or alone; a crowd shot at has the rats of <see cref="Bows"/>.</summary>
        private CrowdArms Spears(bool isShotAt, bool hasShields)
        {
            return new CrowdArms
            {
                Weapon = GuardianContent.OldSpear,
                Shield = hasShields ? GuardianContent.WoodenShield : string.Empty,
                Upgrades = new[] { TestContent.SpearAndShield },
                Stance = GuardianContent.Bulwark,
                LoopedByEverySecond = new[] { GuardianContent.ShieldWall },
                IsShotAt = isShotAt,
                RatMaxHp = isShotAt ? Bows().RatMaxHp : 0,
            };
        }

        /// <summary>A bow and its basic shot; an arrow takes about a tenth of a rat's health.</summary>
        private CrowdArms Bows(bool isManual = false, bool isHoldingPlace = false)
        {
            return new CrowdArms { Weapon = BowContent.ShortBow, RatMaxHp = 1000, IsManual = isManual, IsHoldingPlace = isHoldingPlace };
        }

        /// <summary>The bow with a Power shot that bursts; the rats survive so much longer that as many still chase as with plain bows.</summary>
        private CrowdArms BurstingBows(bool isAutoAttackOff)
        {
            return new CrowdArms
            {
                Weapon = BowContent.ShortBow,
                Looped = new[] { ArcherContent.PowerShot },
                Upgrades = new[] { ArcherContent.BurstingShot },
                IsAutoAttackOff = isAutoAttackOff,
                RatMaxHp = 2500,
            };
        }

        private void PrintAreaHits(CrowdRun run)
        {
            TestContext.WriteLine($"[Stress]   {run.DescribeAreaHits(SlowestTicks)}");
        }

        private void PrintFalls(CrowdRun run)
        {
            TestContext.WriteLine($"[Stress]   {run.DescribeFalls(SlowestTicks)}");
        }

        private void PrintTaunts(CrowdRun run)
        {
            TestContext.WriteLine($"[Stress]   {run.DescribeTaunts()}");
        }

        private void PrintSettled(CrowdRun run)
        {
            TestContext.WriteLine($"[Stress]   {run.DescribeSettled(SlowestTicks)}");
        }

        /// <summary>Members rose in the measured ticks, others waited while one raised, and no group was ever wiped.</summary>
        private void AssertRaised(CrowdRun run)
        {
            Assert.That(run.Falls.NearRises.Sum() + run.Falls.FarRises.Sum(), Is.GreaterThan(0), "members rose");
            Assert.That(run.Falls.Waiting.Sum(), Is.GreaterThan(0), "raisers waited while another raised");
            Assert.That(run.Falls.FewestLiving, Is.GreaterThan(0), "no group was wiped");
        }

        /// <summary>Everything the Clerics loop landed, each search went on without a find in its stage, and the group lived and kept killing.</summary>
        private void AssertCared(CrowdRun run)
        {
            var care = run.Care;
            int[] knowersLow = care.TicksOf(CrowdCare.Stage.KnowersLow);
            int[] oneWounded = care.TicksOf(CrowdCare.Stage.OneWounded);
            Assert.That(care.Gifts.Sum(), Is.GreaterThan(FewestGifts), "gifts of mana landed");
            Assert.That(care.GroupHeals.Sum(), Is.GreaterThan(FewestGroupHeals), "group heals landed");
            Assert.That(care.HealsOverTime.Sum(), Is.GreaterThan(FewestHealsOverTime), "heals over time landed");
            Assert.That(care.WarBlessings.Sum(), Is.GreaterThan(FewestWarBlessings), "members got the Blessing of war");
            Assert.That(care.GuardBlessings.Sum(), Is.GreaterThan(FewestGuardBlessings), "members got the Blessing of protection");
            Assert.That(knowersLow.Sum(tick => care.Gifts[tick]), Is.Zero, "gifts while only those who know the gift are low");
            Assert.That(knowersLow.Sum(tick => care.ReadyGivers[tick]), Is.GreaterThan(FewestReadyGivers), "givers searched in vain");
            Assert.That(oneWounded.Sum(tick => care.GroupHeals[tick]), Is.Zero, "group heals while one is wounded");
            Assert.That(oneWounded.Sum(tick => care.ReadyHealers[tick]), Is.GreaterThan(FewestReadyHealers), "healers counted one wounded");
            Assert.That(oneWounded.Sum(tick => care.Heals[tick] - care.HealsOverTime[tick]), Is.GreaterThan(FewestSingleHeals), "single heals landed on the one wounded");
            Assert.That(care.Heals.Max(), Is.GreaterThan(FewestHealsAtOnce), "the most heals in one tick");
            run.AssertTanksSurvived();
            Assert.That(run.ExperienceGainedIn(0), Is.GreaterThan(0L), "the group kept killing");
        }

        /// <summary>Bodies lay all the time and nobody raised one.</summary>
        private void AssertNobodyRaised(CrowdRun run)
        {
            Assert.That(run.Falls.GroupsWithBodies.Min(), Is.EqualTo(run.Falls.GroupCount), "a body lay in every group all the time");
            Assert.That(run.Falls.NearRises.Sum() + run.Falls.FarRises.Sum(), Is.Zero, "nobody rose");
        }

        private Dictionary<string, double> Sum(IEnumerable<Dictionary<string, double>> splits)
        {
            return splits.SelectMany(split => split).GroupBy(entry => entry.Key).ToDictionary(system => system.Key, system => system.Sum(entry => entry.Value));
        }

        private void Print(string label, CrowdRun run, double millisecondsPerTick)
        {
            TestContext.WriteLine($"[Stress] {label}, {run.UnitCount} units: {millisecondsPerTick:F3} ms per tick (average), p99 {run.P99TickMs:F3} ms, worst {run.WorstTickMs:F3} ms, spawn tick {run.SpawnTickMs:F3} ms, {millisecondsPerTick * 1000.0 / run.UnitCount:F2} µs per unit");
        }

        /// <summary>What a shooting crowd asked of the path search, and why.</summary>
        private void PrintRequests(CrowdRun run)
        {
            TestContext.WriteLine($"[Stress]   {run.DescribeShooting()}");
            TestContext.WriteLine($"[Stress]   {run.DescribeRequests()}");
            TestContext.WriteLine($"[Stress]   {run.DescribeSlowest(SlowestTicks)}");
            TestContext.WriteLine($"[Stress]   {run.DescribeCourse(MeasuredTicks / 6)}");
        }

        private void TickUntilUnitCount(SimTestWorld sim, string locationKey, int unitCount)
        {
            for (int i = 0; i < 50 && UnitsIn(sim, locationKey).Length < unitCount; i++)
            {
                sim.Tick();
            }

            Assert.That(UnitsIn(sim, locationKey).Length, Is.EqualTo(unitCount), "precondition: every unit is in the location");
        }

        /// <summary>Every unit body (characters and enemies, dead ones included) in a location.</summary>
        private Entity[] UnitsIn(SimTestWorld sim, string locationKey)
        {
            int index = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(locationKey)).Index;
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<Team>(), ComponentType.ReadOnly<LocationId>());
            query.SetSharedComponentFilter(new LocationId { Index = index });
            using var entities = query.ToEntityArray(Allocator.Temp);
            return entities.ToArray();
        }

        /// <summary>
        /// The scene of the hit effects' cases: geared warriors in one crowd location without zones, the AI off, their views and
        /// <see cref="HitEffects"/> over them. What a tick's hits and areas are is the case's own.
        /// </summary>
        private sealed class EffectStage : IDisposable
        {
            public const string LocationKey = "crowd0";
            public const int MeasuredTicks = 100;
            private const int WarmUpTicks = 30;
            private const int AllocationTicks = 10;

            private readonly StressTests _tests;
            private readonly WatchedLocation _watched;
            private readonly TickClock _clock;
            private readonly Bodies _bodies;
            private readonly EntityArchetype _area;
            private readonly BlockMoves? _blocks;

            /// <param name="ratMaxHp">0: the content's.</param>
            /// <param name="limit">Of the effects and of the debris; null: the rig's, which are the shipped ones.</param>
            /// <param name="offHand">What every warrior holds in the off hand, with <see cref="BlockMoves"/> in the loop, timed apart (<see cref="BlockTimes"/>); empty for neither.</param>
            public EffectStage(StressTests tests, int warriorCount, Func<int, float2> placeOf, int health, int ratMaxHp = 0, int? limit = null, string offHand = "")
            {
                _tests = tests;
                try
                {
                    var content = new CrowdedContent().Create(1, 1, tests._locationSize);
                    content.Locations.Find(location => location.Key == LocationKey).SpawnZones.Clear();
                    // Their maximum too: one that levels up is cut down to it.
                    content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = health;
                    if (ratMaxHp > 0)
                    {
                        content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = ratMaxHp;
                    }

                    Sim = new SimTestWorld(content, decisions: false);
                    Rig = new PresentationRig();
                    if (limit is { } max)
                    {
                        (Rig.Config.HitEffectMax, Rig.Config.HitDebrisMax) = (max, max);
                    }

                    Sim.Tick();
                    Sim.ActiveCharacterLimit = warriorCount;
                    Warriors = tests.HireGeared(Sim, warriorCount);
                    if (offHand.Length > 0)
                    {
                        foreach (var warrior in Warriors)
                        {
                            Sim.Equip(warrior, offHand, tests._layout.SlotOf(EquipmentSlotKind.OffHand));
                        }
                    }

                    var group = Sim.CreateGroup(Warriors);
                    Sim.SendGroup(group, LocationKey);
                    Sim.Observe(group);
                    tests.TickUntilUnitCount(Sim, LocationKey, warriorCount);
                    for (int i = 0; i < warriorCount; i++)
                    {
                        Sim.Teleport(Warriors[i], placeOf(i));
                        Sim.EntityManager.SetHealth(Warriors[i], health);
                    }

                    _area = Sim.EntityManager.CreateArchetype(typeof(AreaHitEvent), typeof(SimEvent));
                    // No MapView: the crowd locations are not in the shipped catalog.
                    _watched = new WatchedLocation(Sim.World);
                    _clock = new TickClock(Sim.World);
                    Events = new CombatEvents(Sim.World, _watched, _clock);
                    var projection = new IsoProjection(Rig.Scene);
                    Views = tests.CreateViews(Sim, Rig, _watched, _clock, projection, out _bodies);
                    _blocks = offHand.Length > 0 ? new BlockMoves(Events, Views, Rig.Animator) : null;
                    Effects = new HitEffects(Events, _watched, Views, new HitWays(Views, projection), Rig.Looks, Rig.Assets, projection, Rig.Waters, Rig.Scene, Rig.Config, Rig.SortedSpriteMaterial, Rig.Destroyer);
                }
                catch
                {
                    // Whoever makes it gets nothing to dispose.
                    Dispose();
                    throw;
                }
            }

            public SimTestWorld Sim { get; }

            public PresentationRig Rig { get; }

            public Entity[] Warriors { get; }

            public CombatEvents Events { get; }

            public UnitViews Views { get; }

            public HitEffects Effects { get; }

            /// <summary>The time of <see cref="BlockMoves.Sync"/> with the shields or pairs of swords that moved after it (nothing with empty off hands).</summary>
            public EffectTimes BlockTimes { get; } = new EffectTimes(isReadTimed: false);

            /// <summary>The sparks of blocked hits on screen.</summary>
            public int CountSparks()
            {
                var frames = Rig.Config.HitEffects.BlockSparks.Frames;
                return Rig.Scene.ViewRoot.GetComponentsInChildren<UnityEngine.SpriteRenderer>().Count(drawn => drawn.enabled && frames.Contains(drawn.sprite));
            }

            public int CountDrawn(HashSet<UnityEngine.Sprite> sprites)
            {
                return Rig.Scene.ViewRoot.GetComponentsInChildren<UnityEngine.SpriteRenderer>().Count(renderer => sprites.Contains(renderer.sprite));
            }

            /// <summary>The warriors whose shield, or whose two swords, move now.</summary>
            public int CountBlockMoves() => Warriors.Count(IsBlockMoving);

            public void Dispose()
            {
                // Null where the constructor threw before it made them.
                Effects?.Dispose();
                Views?.Dispose();
                _bodies?.Dispose();
                Rig?.Dispose();
                Sim?.Dispose();
            }

            /// <summary>An area of a skill lands at a unit, as the tick just run would have left it: the next one takes it away.</summary>
            public void Land(Entity at, Entity source, string skill, float2 direction = default, bool isShot = false)
            {
                Sim.EntityManager.SetComponentData(Sim.EntityManager.CreateEntity(_area), new AreaHitEvent
                {
                    Source = source,
                    SkillId = new ContentId(skill),
                    IsShot = isShot,
                    LocationIndex = _watched.Index,
                    Position = Sim.EntityManager.GetComponentData<LocalTransform>(at).Position.xy,
                    Direction = direction,
                });
            }

            /// <summary>
            /// Runs the ticks at the game's cadence (60 frames a second, the unit views synced untimed) and times
            /// <see cref="HitEffects.Sync"/>; after the measured ticks a few more, in which it may not allocate.
            /// </summary>
            /// <param name="isReadTimed">Times <see cref="CombatEvents.Sync"/> with it, which then may not allocate either.</param>
            /// <param name="beforeTick">Asks for the tick's hits.</param>
            /// <param name="afterTick">Lands the tick's areas.</param>
            /// <param name="onMeasured">After each measured frame: its tick, and whether it is the tick's first.</param>
            public EffectTimes Run(bool isReadTimed, Action<int> beforeTick, Action<int> afterTick, Action<int, bool> onMeasured)
            {
                int ticksPerSecond = Sim.GetSingleton<SimConfig>().TicksPerSecond;
                var times = new EffectTimes(isReadTimed);
                int frame = 0;
                for (int tick = 0; tick < WarmUpTicks + MeasuredTicks + AllocationTicks; tick++)
                {
                    bool isMeasured = tick >= WarmUpTicks && tick < WarmUpTicks + MeasuredTicks;
                    beforeTick(tick);
                    Sim.Tick();
                    afterTick(tick);
                    bool isTickFrame = true;
                    for (; frame * ticksPerSecond < (tick + 1) * FramesPerSecond; frame++, isTickFrame = false)
                    {
                        float now = (float)frame / FramesPerSecond;
                        _watched.Refresh();
                        _clock.Observe(now);
                        if (tick >= WarmUpTicks + MeasuredTicks)
                        {
                            AssertNoAllocation(now, isReadTimed, $"tick {tick}, frame {frame}");
                            continue;
                        }

                        double readMs = _tests.MeasureMs(() => Events.Sync());
                        Views.Sync(now);
                        double blocksMs = _blocks != null ? _tests.MeasureMs(() => _blocks.Sync(now)) : 0d;
                        int objects = Rig.Scene.ViewRoot.childCount;
                        double ms = _tests.MeasureMs(() => Effects.Sync(now)) + (isReadTimed ? readMs : 0d);
                        times.AddGrowth(Rig.Scene.ViewRoot.childCount - objects, ms);
                        if (isMeasured)
                        {
                            times.Add(ms, isTickFrame, Effects.ActiveCount);
                            if (_blocks != null)
                            {
                                BlockTimes.Add(blocksMs, isTickFrame, CountBlockMoves());
                            }

                            onMeasured(tick, isTickFrame);
                        }
                    }
                }

                return times;
            }

            private void AssertNoAllocation(float now, bool isReadChecked, string when)
            {
                if (isReadChecked)
                {
                    Assert.That(() => Events.Sync(), Is.Not.AllocatingGCMemory(), $"the events' read, {when}");
                }
                else
                {
                    Events.Sync();
                }

                Views.Sync(now);
                if (_blocks != null)
                {
                    Assert.That(() => _blocks.Sync(now), Is.Not.AllocatingGCMemory(), $"the shields' or swords' moves, {when}");
                }

                Assert.That(() => Effects.Sync(now), Is.Not.AllocatingGCMemory(), when);
            }

            private bool IsBlockMoving(Entity warrior) => Views.TryGetView(warrior, out var view) && view.Clip == UnitClip.Block;
        }

        /// <summary>What <see cref="EffectStage.Run"/> measured.</summary>
        private sealed class EffectTimes
        {
            private readonly bool _isReadTimed;
            private readonly List<double> _frameMs = new List<double>();
            private readonly List<double> _tickFrameMs = new List<double>();

            public EffectTimes(bool isReadTimed)
            {
                _isReadTimed = isReadTimed;
            }

            public int FewestActive { get; private set; } = int.MaxValue;

            public int MostActive { get; private set; }

            /// <summary>The first frame, the warm-up's too, that had to make objects.</summary>
            public double FirstGrowthMs { get; private set; }

            public int MadeInFirstGrowth { get; private set; }

            public void Add(double ms, bool isTickFrame, int active)
            {
                _frameMs.Add(ms);
                if (isTickFrame)
                {
                    _tickFrameMs.Add(ms);
                }

                FewestActive = Math.Min(FewestActive, active);
                MostActive = Math.Max(MostActive, active);
            }

            public void AddGrowth(int made, double ms)
            {
                if (made > 0 && MadeInFirstGrowth == 0)
                {
                    (MadeInFirstGrowth, FirstGrowthMs) = (made, ms);
                }
            }

            public string Describe()
            {
                return $"{_frameMs.Count} frames at {FramesPerSecond} a second: {_frameMs.Average():F3} ms per sync{(_isReadTimed ? " with the events' read" : string.Empty)}, worst {_frameMs.Max():F3} ms; the {_tickFrameMs.Count} frames with a new tick: {_tickFrameMs.Average():F3} ms";
            }

            public void AssertUnderCeilings()
            {
                Assert.That(_frameMs.Average(), Is.LessThan(ViewSyncCeilingMs), "the average");
                // Only about one frame in six has a new tick, so the average alone could hide what those cost.
                Assert.That(_frameMs.Max(), Is.LessThan(ViewSyncWorstCeilingMs), "the worst frame");
            }
        }

        /// <summary>What <see cref="BigFieldRun.Measure"/> measured, tick by tick, and its summary.</summary>
        private sealed class BigFieldTicks
        {
            public BigFieldTicks(double[] ms, PathSearchCounts[] searches, int[] livingEnemies)
            {
                Ms = ms;
                Searches = searches;
                LivingEnemies = livingEnemies;
                SlowestFirst = Enumerable.Range(0, ms.Length).OrderByDescending(tick => ms[tick]).ToArray();
                AverageMs = ms.Average();
                P99Ms = ms[SlowestFirst[ms.Length - 1 - (int)(ms.Length * 0.99)]];
                WorstMs = ms[SlowestFirst[0]];
            }

            /// <summary>Each tick's milliseconds.</summary>
            public double[] Ms { get; }

            /// <summary>The ticks' indexes, the slowest tick's first.</summary>
            public int[] SlowestFirst { get; }

            /// <summary>Each tick's path requests.</summary>
            public PathSearchCounts[] Searches { get; }

            /// <summary>The living enemies in the field after each tick.</summary>
            public int[] LivingEnemies { get; }

            public double AverageMs { get; }

            public double P99Ms { get; }

            public double WorstMs { get; }

            /// <summary>What one path request cost, and the slowest ticks with theirs.</summary>
            public string DescribeSearches(int slowest)
            {
                int requests = Searches.Sum(tick => tick.Searches);
                double cells = Searches.Sum(tick => (long)tick.ClosedCells);
                return $"closed cells per path request {cells / requests:F1} on average, most {Searches.Max(tick => tick.MostClosedCells)}; requests per tick {(double)requests / Ms.Length:F2}, most {Searches.Max(tick => tick.Searches)}; " +
                    $"the {slowest} slowest ticks: {string.Join("; ", SlowestFirst.Take(slowest).Select(tick => $"{tick}: {Ms[tick]:F3} ms, {Searches[tick].Searches} requests closing {Searches[tick].ClosedCells} cells, most in one {Searches[tick].MostClosedCells}"))}";
            }

            /// <summary>The tick whose path requests closed the most cells.</summary>
            public string DescribeMostCells()
            {
                int most = Enumerable.Range(0, Ms.Length).OrderByDescending(tick => Searches[tick].ClosedCells).First();
                return $"most cells in tick {most}: {Searches[most].Searches} requests closing {Searches[most].ClosedCells} cells, {Ms[most]:F3} ms";
            }

            /// <summary>The average, the p99 and the worst tick, with where that one fell and its path requests.</summary>
            public string Describe()
            {
                return Describe($"{SlowestFirst[0] % BigFieldRun.OrderIntervalTicks} ticks after a walk order");
            }

            /// <param name="worstTick">What the worst tick was, for a run without walk orders.</param>
            public string Describe(string worstTick)
            {
                int worst = SlowestFirst[0];
                return $"{AverageMs:F3} ms per tick (average), p99 {P99Ms:F3} ms, worst {WorstMs:F3} ms (measured tick {worst}, {worstTick}, {Searches[worst].Searches} path requests closing {Searches[worst].ClosedCells} cells in it)";
            }
        }

        /// <summary>
        /// The shipped field and the shipped config (both from the Simulation subscene), its zones filled on the first tick
        /// (the spawn tick, timed). Of the shipped content only the warrior's MaxHp is changed, so that nobody dies during a
        /// measurement, the temperaments: every enemy is aggressive, so that its zone fights, and the other locations' zones, which are
        /// empty: nothing freezes here, so their enemies would be awake in every tick.
        /// Four groups of four warriors fight in four zones (the first rat zone, the first and last wolf zones and the first
        /// bandit zone in content order), each teleported onto its zone's cells nearest the zone's middle. Four walkers form
        /// the watched group in manual control (only the watched group takes orders), one starting in each of those
        /// zones; every <see cref="OrderIntervalTicks"/> ticks each is ordered to the one of four cells by the field's
        /// corners that is farthest from it, so its paths are nearly as long as the field allows; one such order searches
        /// once, or once a leg. The cells are fixed, so a repainted border doesn't send the walkers another way.
        /// </summary>
        private sealed class BigFieldRun : IDisposable
        {
            public const int OrderIntervalTicks = 50;
            // 200 seconds at 10 ticks a second: about 500 cells of walking at the warrior's speed, about twice the corner-to-corner path.
            public const int LongOrderTicks = 2000;
            private const string FieldKey = "field";
            private const int SturdyMaxHp = 100_000;
            private const int GroupSize = 4;
            private const float ArrivalDistance = 1f;
            /// <summary>Bound to spears here, since no shipped skill for a bar is refused with a sword and with a bow; the warriors hold those.</summary>
            private const string UnmetSkill = "holy_bolt";
            /// <summary>The looped skill the fighters spend their mana on, learned with the bar at level 1.</summary>
            private const string CostlySkill = "battle_cry";
            private const int ManaHundredths = 100;
            private const string Bow = "short_bow";

            private readonly SimTestWorld _sim;
            /// <summary>
            /// Where the walkers are sent, by the field's near, right, top and left corner: the walkable cells nearest them
            /// when visual pass M3 painted the forest (2026-12-23). Moving one changes the case: which cell is farthest, and so
            /// how often the walkers search the long way around the walled bandit camp to the top one.
            /// </summary>
            private readonly int2[] _cornerCells = { new int2(0, 0), new int2(187, 10), new int2(193, 194), new int2(11, 188) };
            private readonly float2[] _corners;
            private readonly string[] _zoneNames;
            private readonly Entity[] _fighters;
            private readonly Entity[] _walkers;
            private readonly XpTotals _xp;
            /// <summary>
            /// The full looped bar's pattern, repeated over every slot: the skill whose requirement is unmet, the costly
            /// skill, which is ready, cooling or short of mana, second_wind, and two consumables: rage_potion, which nobody holds,
            /// and heal_potion, which a fighter may pick up from a bandit's loot.
            /// </summary>
            private readonly (string? Skill, string? Item)[] _loopedBar =
            {
                (UnmetSkill, null), (CostlySkill, null), ("second_wind", null), (null, "rage_potion"), (null, "heal_potion"),
            };
            /// <summary>Skills a character with a full looped bar used before: more cooldowns than lie in the chunk (SkillCooldown).</summary>
            private readonly string[] _usedSkills = { "force_wave", "charge", "cleave", "taunt", "power_shot" };
            private readonly string[] _stances = { "berserker_stance", "guard_stance" };
            private readonly int _costlySkillMana;
            private readonly LongWaysRound? _longWays;
            private readonly ZoneRoundTheStream? _roundTheStream;
            private readonly GroupsRoundObstacles? _groupsRound;
            private readonly ZonesRoundObstacles? _zonesRound;
            private readonly int2 _roomCell = new int2(46, 22);
            private readonly PathRequestReasons? _reasons;
            private long[] _xpBefore = Array.Empty<long>();
            private int _tick;
            private int _characterShots;
            private int _enemyShots;

            /// <param name="splitSpawnTick">
            /// Runs the spawn tick system by system (<see cref="SimTestWorld.TickBySystem"/>) and keeps its split in
            /// <see cref="SpawnTickSplit"/>; <see cref="SpawnTickMs"/> is then the profiled time, not a plain tick's.
            /// </param>
            /// <param name="fullLoopedBars">Fills every character's skill bar with <see cref="_loopedBar"/>, all looped.</param>
            /// <param name="everyoneInAStance">
            /// Gives every character one of <see cref="_stances"/>, in turn, at its highest level, switched on in the hub.
            /// </param>
            /// <param name="archers">
            /// Puts the shipped <see cref="Bow"/> into every character's hands, and counts why paths are asked for
            /// (<see cref="Reasons"/>).
            /// </param>
            /// <param name="longWaysRound">
            /// The walkers taunt at the walled bandit camp instead of walking, and the last group raises its dead member across it
            /// instead of fighting (<see cref="LongWaysRound"/>).
            /// </param>
            /// <param name="zoneRoundTheStream">The walkers provoke a rat zone from across the stream instead of walking (<see cref="ZoneRoundTheStream"/>).</param>
            /// <param name="groupsRoundObstacles">
            /// The groups go after targets across the pond and the walled bandit camp instead of fighting in zones
            /// (<see cref="GroupsRoundObstacles"/>), and the walkers stand; counts why paths are asked for (<see cref="Reasons"/>).
            /// </param>
            /// <param name="areTargetsWalking">Those targets walk to and fro.</param>
            /// <param name="zonesRoundObstacles">
            /// The groups are what enemies search the way to and the places to shoot at, round the stream, a pond and the bandit camp's
            /// wall, all in a tick of the walkers' orders (<see cref="ZonesRoundObstacles"/>).
            /// </param>
            public BigFieldRun(bool splitSpawnTick = false, bool fullLoopedBars = false, bool everyoneInAStance = false, bool archers = false, bool longWaysRound = false, bool zoneRoundTheStream = false, bool groupsRoundObstacles = false, bool areTargetsWalking = false, bool zonesRoundObstacles = false)
            {
                int2 room = default;
                ContentDefinitions content;
                using (var subscene = new SimulationSubscene())
                {
                    content = new ContentAssetConverter(new MapReader()).Convert(subscene.Catalog.Assets);
                    new ShippedContent().MakeEnemiesAggressive(content);
                    content.Classes.Find(characterClass => characterClass.Key == "warrior").BaseStats.MaxHp = SturdyMaxHp;
                    content.Skills.Find(skill => skill.Key == UnmetSkill).Weapons = WeaponType.Spear;
                    _costlySkillMana = content.Skills.Find(skill => skill.Key == CostlySkill).ManaCost;
                    // A lair keeps its zone, which the bake asks for: nothing of it stands outside a run.
                    content.Locations.FindAll(location => location.Key != FieldKey && string.IsNullOrEmpty(location.KeyItem)).ForEach(location => location.SpawnZones.Clear());
                    if (longWaysRound || groupsRoundObstacles || zonesRoundObstacles)
                    {
                        new WalledCamp().WallUp(content.Locations.Find(location => location.Key == FieldKey));
                    }

                    if (zonesRoundObstacles)
                    {
                        room = new ClosedRoom(content.Locations.Find(location => location.Key == FieldKey), _roomCell).Middle;
                    }

                    _sim = new SimTestWorld(content, 1, subscene.Find<SimConfigAuthoring>());
                }

                try
                {
                    var field = content.Locations.Find(location => location.Key == FieldKey);
                    ZoneEnemies = field.SpawnZones.Sum(zone => zone.Count);
                    var zones = new[]
                    {
                        field.SpawnZones.First(zone => zone.Enemy == "rat"),
                        field.SpawnZones.First(zone => zone.Enemy == "wolf"),
                        field.SpawnZones.Last(zone => zone.Enemy == "wolf"),
                        field.SpawnZones.First(zone => zone.Enemy == "bandit"),
                    };
                    var zoneCells = zones.Select(NearestMiddleFirst).ToArray();
                    _corners = Corners(field);
                    BesideWall = OpenSideOfAWall(field);
                    _zoneNames = zones.Select(zone => zone.Enemy).ToArray();

                    using var measured = new MeasuredTime();
                    var stopwatch = Stopwatch.StartNew();
                    if (splitSpawnTick)
                    {
                        _sim.TickBySystem(SpawnTickSplit);
                    }
                    else
                    {
                        _sim.Tick();
                    }

                    SpawnTickMs = stopwatch.Elapsed.TotalMilliseconds;
                    measured.Add(SpawnTickMs);
                    SpawnedEnemies = CountInField(ComponentType.ReadOnly<EnemyUnit>());
                    Assert.That(_sim.CountEntitiesWith<EnemyUnit>(), Is.EqualTo(SpawnedEnemies), "precondition: no other location has enemies");

                    _sim.Gold = 1_000_000_000L;
                    // One more for the order at a target no way leads to.
                    _sim.ActiveCharacterLimit = (zones.Length + 1) * GroupSize + (zonesRoundObstacles ? 1 : 0);
                    _fighters = new Entity[zones.Length * GroupSize];
                    var groups = new Entity[zones.Length];
                    for (int g = 0; g < zones.Length; g++)
                    {
                        var members = new Entity[GroupSize];
                        for (int m = 0; m < GroupSize; m++)
                        {
                            members[m] = _sim.Hire($"fighter{g}_{m}", "warrior");
                            _fighters[g * GroupSize + m] = members[m];
                        }

                        groups[g] = _sim.CreateGroup(members);
                        _sim.SendGroup(groups[g], FieldKey);
                    }

                    _walkers = Enumerable.Range(0, zones.Length).Select(i => _sim.Hire($"walker{i}", "warrior")).ToArray();
                    Assert.That(_fighters.Concat(_walkers), Has.None.EqualTo(Entity.Null), "precondition: every hire was accepted");
                    if (fullLoopedBars)
                    {
                        foreach (var character in _fighters.Concat(_walkers))
                        {
                            FillLoopedBar(character);
                            RememberUsedSkills(character);
                        }
                    }

                    if (archers)
                    {
                        foreach (var character in _fighters.Concat(_walkers))
                        {
                            _sim.Equip(character, Bow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
                        }
                    }

                    if (fullLoopedBars)
                    {
                        Assert.That(_fighters.Where(fighter => _sim.AreRequirementsMet(fighter, UnmetSkill)), Is.Empty, $"precondition: {UnmetSkill} needs what no fighter holds");
                    }

                    if (everyoneInAStance)
                    {
                        PutEveryoneInAStance(content);
                    }

                    var watched = zonesRoundObstacles ? _walkers.Append(_sim.Hire("attacker", "warrior")).ToArray() : _walkers;
                    var walkerGroup = _sim.CreateGroup(watched);
                    _sim.SendGroup(walkerGroup, FieldKey);
                    _sim.Observe(walkerGroup);
                    foreach (var walker in watched)
                    {
                        _sim.SetControlMode(walker, ControlMode.Manual);
                    }

                    // Without an order they strike whom they reach from where they stand, and walk up to nobody.
                    var decisionRules = _sim.GetSingleton<DecisionRules>();
                    decisionRules.AutoAttackRadius = 0.001f;
                    _sim.SetSingleton(decisionRules);

                    for (int g = 0; g < zones.Length; g++)
                    {
                        for (int m = 0; m < GroupSize; m++)
                        {
                            _sim.Teleport(_fighters[g * GroupSize + m], (float2)zoneCells[g][m] + 0.5f);
                        }

                        _sim.Teleport(_walkers[g], (float2)zoneCells[g][GroupSize] + 0.5f);
                    }

                    if (longWaysRound)
                    {
                        // The last group raises its dead there and fights no more.
                        int fighting = (zones.Length - 1) * GroupSize;
                        _longWays = new LongWaysRound(_sim, content, _walkers, _fighters.Skip(fighting).ToArray());
                        _fighters = _fighters.Take(fighting).ToArray();
                    }

                    if (zoneRoundTheStream)
                    {
                        _roundTheStream = new ZoneRoundTheStream(_sim, _walkers);
                    }

                    if (groupsRoundObstacles)
                    {
                        _groupsRound = new GroupsRoundObstacles(_sim, groups, _fighters, areTargetsWalking, archers);
                    }

                    if (zonesRoundObstacles)
                    {
                        _zonesRound = new ZonesRoundObstacles(_sim, _fighters, watched.Last(), room);
                    }

                    _xp = new XpTotals(_sim.GetSingleton<LevelingRules>());
                    var rules = _sim.GetSingleton<MovementRules>();
                    MaxSearchNodes = rules.MaxSearchNodes;
                    RepathIntervalTicks = rules.RepathIntervalTicks;
                    if (archers || groupsRoundObstacles)
                    {
                        _reasons = new PathRequestReasons(_sim);
                    }
                }
                catch
                {
                    _sim.Dispose();
                    throw;
                }
            }

            /// <summary>For a test that measures something else on the field than its ticks.</summary>
            public SimTestWorld Sim => _sim;

            /// <summary>The watched group's characters, on manual control.</summary>
            public IReadOnlyList<Entity> Walkers => _walkers;

            /// <summary>The middle of a cell with a blocked one two cells along x and open ground the other way.</summary>
            public float2 BesideWall { get; }

            /// <summary>What went on at the walled bandit camp; null unless the run was made for it.</summary>
            public LongWaysRound? LongWays => _longWays;

            /// <summary>What went on by the stream; null unless the run was made for it.</summary>
            public ZoneRoundTheStream? RoundTheStream => _roundTheStream;

            /// <summary>What the groups did that go round something; null unless the run was made for it.</summary>
            public GroupsRoundObstacles? GroupsRound => _groupsRound;

            /// <summary>The searches for a stand in each measured tick, and the waits for a turn.</summary>
            public StandCounts Stands { get; } = new StandCounts();

            /// <summary>Which ticks are the heaviest by design; null unless the run was made for it.</summary>
            public ZonesRoundObstacles? ZonesRound => _zonesRound;

            /// <summary>The units that followed their target by memory alone, in each measured tick.</summary>
            public MemoryFollowers Memory { get; } = new MemoryFollowers();

            public double SpawnTickMs { get; }

            /// <summary>The spawn tick's milliseconds by system, when it ran split (empty otherwise).</summary>
            public Dictionary<string, double> SpawnTickSplit { get; } = new Dictionary<string, double>();

            public int SpawnedEnemies { get; }

            /// <summary>How many enemies the field's zones hold when full.</summary>
            public int ZoneEnemies { get; }

            public int MaxSearchNodes { get; }

            public int RepathIntervalTicks { get; }

            /// <summary>The mana the fighters' skills took in the measured ticks, in points.</summary>
            public double ManaSpent { get; private set; }

            /// <summary>The mana the fighters regained in the measured ticks, in points.</summary>
            public double ManaRegained { get; private set; }

            /// <summary>
            /// After how many measured ticks, summed over the fighters, one had its costly skill ready but too little mana for it.
            /// </summary>
            public int ShortOfManaTicks { get; private set; }

            /// <summary>After how many measured ticks, summed over the fighters, one's switched-on stance worked.</summary>
            public int StanceAwakeTicks { get; private set; }

            /// <summary>After how many measured ticks, summed over the fighters, one's switched-on stance slept.</summary>
            public int StanceAsleepTicks { get; private set; }

            /// <summary>The projectiles in the air after each measured tick.</summary>
            public List<int> Flying { get; } = new List<int>();

            /// <summary>Why the units asked for their paths, in each measured tick; only for the archers and the groups that go round something.</summary>
            public List<PathRequestReasons.Requests> Reasons { get; } = new List<PathRequestReasons.Requests>();

            public int FighterCount => _fighters.Length;

            /// <summary>The fewest entries a fighter's cooldowns have.</summary>
            public int FewestCooldowns => _fighters.Min(fighter => _sim.EntityManager.GetBuffer<SkillCooldown>(fighter, true).Length);

            public string Describe()
            {
                return $"200×200 shipped field, {SpawnedEnemies} enemies spawned in the field, {_fighters.Length} warriors fighting in zones of {string.Join("/", _zoneNames)}, {_walkers.Length} walkers ordered to the farthest of {_corners.Length} cells by the corners every {OrderIntervalTicks} ticks, {UnitCount()} units in the field";
            }

            /// <summary>
            /// The projectiles launched in the measured ticks, by who shot them: the bandit archers shoot in every field, the
            /// characters only with bows.
            /// </summary>
            public string DescribeShots()
            {
                return $"shots in the measured ticks: {_enemyShots} by enemies, {_characterShots} by characters";
            }

            /// <summary>How many static wall bodies every location has and how many wall colliders they share.</summary>
            public string DescribeWalls()
            {
                using var query = _sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
                {
                    All = new[] { ComponentType.ReadOnly<Unity.Physics.PhysicsCollider>(), ComponentType.ReadOnly<LocationId>() },
                    None = new[] { ComponentType.ReadOnly<Unity.Physics.PhysicsVelocity>() },
                });
                using var colliders = query.ToComponentDataArray<Unity.Physics.PhysicsCollider>(Allocator.Temp);
                int shared = colliders.ToArray().Select(collider => collider.Value).Distinct().Count();
                return $"{colliders.Length} wall bodies in all locations sharing {shared} wall colliders";
            }

            /// <summary>Runs ticks unmeasured, giving the walkers their orders on the cadence.</summary>
            public void Run(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    Step();
                    _sim.Tick();
                    _reasons?.Count(_sim);
                    _longWays?.Look(isCounted: false);
                    _roundTheStream?.Look(isCounted: false);
                    LookAtMemory(isCounted: false);
                }
            }

            public void RememberExperience()
            {
                _xpBefore = _fighters.Select(Experience).ToArray();
            }

            /// <summary>
            /// Runs and times ticks (walker orders on the cadence, written before a tick and counted in it); each tick's path
            /// requests and the living enemies in the field after it (counted outside the timing) come back with its time.
            /// With <paramref name="splits"/> the ticks run system by system (<see cref="SimTestWorld.TickBySystem"/>), each tick's
            /// times by system added to it. The projectiles in the air are counted after every tick (<see cref="Flying"/>), and
            /// those launched in it by their shooter's side (<see cref="DescribeShots"/>). The fighters' mana is
            /// compared after every tick, outside the timing too (<see cref="ManaSpent"/>, <see cref="ManaRegained"/>,
            /// <see cref="ShortOfManaTicks"/>), and their stances counted (<see cref="StanceAwakeTicks"/>,
            /// <see cref="StanceAsleepTicks"/>).
            /// </summary>
            public BigFieldTicks Measure(int ticks, List<Dictionary<string, double>>? splits = null)
            {
                var tickMs = new double[ticks];
                var searches = new PathSearchCounts[ticks];
                var livingEnemies = new int[ticks];
                var mana = _fighters.Select(ManaOf).ToArray();
                using var measured = new MeasuredTime();
                var stopwatch = new Stopwatch();
                for (int i = 0; i < ticks; i++)
                {
                    Step();
                    var split = splits != null ? new Dictionary<string, double>() : null;
                    stopwatch.Restart();
                    if (split != null)
                    {
                        _sim.TickBySystem(split);
                    }
                    else
                    {
                        _sim.Tick();
                    }

                    stopwatch.Stop();
                    tickMs[i] = stopwatch.Elapsed.TotalMilliseconds;
                    measured.Add(tickMs[i]);
                    searches[i] = _sim.LastPathSearches();
                    if (_reasons != null)
                    {
                        Reasons.Add(_reasons.Count(_sim));
                    }

                    livingEnemies[i] = LivingEnemies();
                    Flying.Add(_sim.CountEntitiesWith<Projectile>());
                    CountShots();
                    CountMana(mana);
                    CountStances();
                    _longWays?.Look(isCounted: true);
                    _roundTheStream?.Look(isCounted: true);
                    LookAtMemory(isCounted: true);
                    if (split != null)
                    {
                        splits!.Add(split);
                    }
                }

                return new BigFieldTicks(tickMs, searches, livingEnemies);
            }

            /// <summary>
            /// Puts walker i on cell i of <see cref="_cornerCells"/> and orders it once to the one farthest from it, then ticks
            /// until every order has ended (arrived, or given up as unreachable) or <paramref name="maxTicks"/> passed; describes
            /// each walk and whether it arrived (its order ended within <see cref="ArrivalDistance"/> of the cell).
            /// </summary>
            public IEnumerable<(string Description, bool Arrived)> OrderCornerToCorner(int maxTicks)
            {
                for (int i = 0; i < _walkers.Length; i++)
                {
                    _sim.Teleport(_walkers[i], _corners[i]);
                }

                var targets = _walkers.Select(walker => FarthestCorner(_sim.LocalPosition(walker))).ToArray();
                var starts = _walkers.Select(_sim.LocalPosition).ToArray();
                for (int i = 0; i < _walkers.Length; i++)
                {
                    RequestMove(_walkers[i], targets[i]);
                }

                var endTicks = Enumerable.Repeat(-1, _walkers.Length).ToArray();
                var partialTicks = new int[_walkers.Length];
                var searchTicks = new int[_walkers.Length];
                var lastSearchTicks = _walkers.Select(walker => _sim.EntityManager.GetComponentData<PathState>(walker).SearchTick).ToArray();
                var closest = starts.Select((start, i) => math.distance(start, targets[i])).ToArray();
                for (int tick = 1; tick <= maxTicks && endTicks.Contains(-1); tick++)
                {
                    _sim.Tick();
                    for (int i = 0; i < _walkers.Length; i++)
                    {
                        if (endTicks[i] >= 0)
                        {
                            continue;
                        }

                        var path = _sim.EntityManager.GetComponentData<PathState>(_walkers[i]);
                        partialTicks[i] += path.IsPartial ? 1 : 0;
                        // Every search sets SearchTick to its own tick; RepathTick also moves on without a search for
                        // a unit that made progress, so it can't tell searches apart.
                        searchTicks[i] += path.SearchTick != lastSearchTicks[i] ? 1 : 0;
                        lastSearchTicks[i] = path.SearchTick;
                        closest[i] = math.min(closest[i], math.distance(_sim.LocalPosition(_walkers[i]), targets[i]));
                        if (_sim.EntityManager.GetComponentData<ManualOrder>(_walkers[i]).Kind == ManualOrderKind.None)
                        {
                            endTicks[i] = tick;
                        }
                    }
                }

                for (int i = 0; i < _walkers.Length; i++)
                {
                    var position = _sim.LocalPosition(_walkers[i]);
                    float left = math.distance(position, targets[i]);
                    bool arrived = endTicks[i] >= 0 && left <= ArrivalDistance;
                    string outcome = endTicks[i] < 0 ? $"still walking after {maxTicks} ticks"
                        : left <= ArrivalDistance ? $"arrived in {endTicks[i]} ticks"
                        : $"order ended {left:F1} cells short in {endTicks[i]} ticks (path failed: {_sim.EntityManager.GetComponentData<PathState>(_walkers[i]).PathFailed})";
                    yield return (Description: $"walker {i} from {starts[i]} to {targets[i]} ({math.distance(starts[i], targets[i]):F0} cells straight): {outcome}; ended at {position}, closest {closest[i]:F1} cells; searched in {searchTicks[i]} ticks, on a partial path in {partialTicks[i]} ticks", Arrived: arrived);
                }
            }

            /// <summary>
            /// At the end of the run (checked once, outside the measured ticks), no fighter's last skill attempt was refused for
            /// its requirements or its mana and none swings the bound skill: autobattle skipped the slots it couldn't use.
            /// </summary>
            public void AssertNoLoopedSlotRefused()
            {
                for (int i = 0; i < _fighters.Length; i++)
                {
                    Assert.That(_sim.EntityManager.GetComponentData<LastSkillResult>(_fighters[i]).Value, Is.Not.EqualTo(SkillUseResult.RequirementsNotMet).And.Not.EqualTo(SkillUseResult.NoMana), $"fighter {i}");
                    Assert.That(_sim.EntityManager.GetComponentData<Swing>(_fighters[i]).SkillId, Is.Not.EqualTo(new ContentId(UnmetSkill)), $"fighter {i} swung the bound skill");
                }
            }

            /// <summary>Every character learned one of the stances in turn, to its highest level, and switched it on.</summary>
            private void PutEveryoneInAStance(ContentDefinitions content)
            {
                var characters = _fighters.Concat(_walkers).ToArray();
                for (int i = 0; i < characters.Length; i++)
                {
                    string stance = _stances[i % _stances.Length];
                    _sim.SetKnownLevel(characters[i], stance, 1 + content.Skills.Find(skill => skill.Key == stance).Raises.Count);
                    // The last slot: only a toggle on the bar can be switched on.
                    _sim.PutOnBar(characters[i], _sim.EntityManager.GetBuffer<SkillBarSlot>(characters[i], true).Length - 1, stance);
                    _sim.SwitchToggle(characters[i], stance, true);
                    Assert.That(_sim.EntityManager.GetBuffer<ActiveToggle>(characters[i], true).Length, Is.EqualTo(1), $"precondition: character {i} is in its stance");
                }
            }

            /// <summary>
            /// Counts the projectiles this tick launched. One is still there after its tick: even a shot at a touching target
            /// flies a step first. Only one whose target died in that very tick is missed.
            /// </summary>
            private void CountShots()
            {
                using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Projectile>());
                using var projectiles = query.ToComponentDataArray<Projectile>(Allocator.Temp);
                foreach (var projectile in projectiles)
                {
                    if (projectile.LaunchTick != _sim.CurrentTick)
                    {
                        continue;
                    }

                    bool isCharacters = _fighters.Contains(projectile.Source) || _walkers.Contains(projectile.Source);
                    _characterShots += isCharacters ? 1 : 0;
                    _enemyShots += isCharacters ? 0 : 1;
                }
            }

            private void CountStances()
            {
                foreach (var fighter in _fighters)
                {
                    foreach (var toggle in _sim.EntityManager.GetBuffer<ActiveToggle>(fighter, true))
                    {
                        StanceAwakeTicks += toggle.IsAsleep ? 0 : 1;
                        StanceAsleepTicks += toggle.IsAsleep ? 1 : 0;
                    }
                }
            }

            /// <summary>
            /// Leaves every second fighter half its costly skill's mana: too little for it now, enough after some regeneration.
            /// </summary>
            public void DrainHalfOfTheFighters()
            {
                for (int i = 0; i < _fighters.Length; i += 2)
                {
                    _sim.SetMana(_fighters[i], _costlySkillMana / 2);
                }
            }

            /// <summary>Every fighter is alive and earned experience since <see cref="RememberExperience"/>.</summary>
            public void AssertFightersFoughtThroughout()
            {
                for (int i = 0; i < _fighters.Length; i++)
                {
                    Assert.That(_sim.EntityManager.HasComponent<LocalTransform>(_fighters[i]), Is.True, $"fighter {i} left the field");
                    Assert.That(_sim.EntityManager.IsComponentEnabled<Dead>(_fighters[i]), Is.False, $"fighter {i} died");
                    Assert.That(Experience(_fighters[i]), Is.GreaterThan(_xpBefore[i]), $"fighter {i} ({_zoneNames[i / GroupSize]} zone) stopped fighting");
                }
            }

            public void Dispose()
            {
                _sim.Dispose();
            }

            /// <summary>Adds each fighter's change since <paramref name="last"/> (hundredths of a point) to what was spent or regained.</summary>
            private void CountMana(int[] last)
            {
                for (int i = 0; i < _fighters.Length; i++)
                {
                    int now = ManaOf(_fighters[i]);
                    ManaSpent += math.max(last[i] - now, 0) / (double)ManaHundredths;
                    ManaRegained += math.max(now - last[i], 0) / (double)ManaHundredths;
                    last[i] = now;
                    ShortOfManaTicks += IsShortOfMana(_fighters[i]) ? 1 : 0;
                }
            }

            /// <summary>In hundredths of a point.</summary>
            private int ManaOf(Entity fighter)
            {
                var mana = _sim.EntityManager.GetComponentData<Mana>(fighter);
                return mana.Current * ManaHundredths + mana.Fraction;
            }

            /// <summary>Its costly skill has cooled down, so only the mana refuses it.</summary>
            private bool IsShortOfMana(Entity fighter)
            {
                var cooldowns = new SkillCooldownEditor(_sim.EntityManager.GetBuffer<SkillCooldown>(fighter, true));
                return cooldowns.IsReady(new ContentId(CostlySkill), _sim.CurrentTick)
                    && _sim.EntityManager.GetComponentData<Mana>(fighter).Current < _costlySkillMana;
            }

            private void FillLoopedBar(Entity character)
            {
                _sim.SetKnownLevel(character, CostlySkill, 1);
                var bar = _sim.EntityManager.GetBuffer<SkillBarSlot>(character);
                for (int slot = 0; slot < bar.Length; slot++)
                {
                    var (skill, item) = _loopedBar[slot % _loopedBar.Length];
                    bar[slot] = new SkillBarSlot
                    {
                        SkillId = skill != null ? new ContentId(skill) : default,
                        ItemId = item != null ? new ContentId(item) : default,
                        IsLooped = true,
                    };
                }
            }

            /// <summary>Cooldowns that ended long ago: a buffer keeps an entry of every skill ever used.</summary>
            private void RememberUsedSkills(Entity character)
            {
                var cooldowns = new SkillCooldownEditor(_sim.EntityManager.GetBuffer<SkillCooldown>(character));
                foreach (string skill in _usedSkills)
                {
                    cooldowns.SetReadyTick(new ContentId(skill), 1);
                }
            }

            private void LookAtMemory(bool isCounted)
            {
                Memory.Look(_sim, isCounted);
                Stands.Look(_sim, isCounted);
                _groupsRound?.Look(Memory, isCounted);
                _zonesRound?.Look(isCounted);
            }

            private void Step()
            {
                if (_longWays != null)
                {
                    _longWays.Step();
                    return;
                }

                if (_roundTheStream != null)
                {
                    _roundTheStream.Step();
                    return;
                }

                if (_groupsRound != null)
                {
                    _groupsRound.Step();
                    return;
                }

                _zonesRound?.Step();
                if (_tick % OrderIntervalTicks == 0)
                {
                    foreach (var walker in _walkers)
                    {
                        RequestMove(walker, FarthestCorner(_sim.LocalPosition(walker)));
                    }
                }

                _tick++;
            }

            /// <summary>A manual move request for the next tick (SimTestWorld.OrderManualMove would run a tick of its own).</summary>
            private void RequestMove(Entity walker, float2 localTarget)
            {
                var request = _sim.EntityManager.CreateEntity();
                _sim.EntityManager.AddComponentData(request, new ManualMoveRequest { Character = walker, Position = _sim.ToWorld(FieldKey, localTarget) });
            }

            private float2 FarthestCorner(float2 from)
            {
                return _corners.OrderByDescending(corner => math.distance(corner, from)).First();
            }

            /// <summary>The centers of <see cref="_cornerCells"/>, each checked to be walkable on the shipped field.</summary>
            private float2[] Corners(LocationDefinition field)
            {
                Assert.That(field.BlockedCells.Intersect(_cornerCells), Is.Empty, "precondition: the walkers' cells are walkable; a repainted field that blocks one needs another cell there");
                return _cornerCells.Select(cell => (float2)cell + 0.5f).ToArray();
            }

            /// <summary>
            /// The middle of the cell two before a wall (a blocked cell, but no low one) along x, the nearest such place to the
            /// field's middle: free from five cells before it to the one after it, and so are the rows beside it.
            /// </summary>
            private float2 OpenSideOfAWall(LocationDefinition field)
            {
                const int OpenCells = 5;
                var blocked = new HashSet<int2>(field.BlockedCells);
                bool IsFree(int2 cell) => math.all(cell >= 0) && math.all(cell < field.Size) && !blocked.Contains(cell);
                bool IsOpen(int2 cell) => Enumerable.Range(-OpenCells, OpenCells + 2).All(x => Enumerable.Range(-1, 3).All(y => IsFree(cell + new int2(x, y))));
                return (float2)field.BlockedCells
                    .Except(field.LowCells)
                    .Select(wall => wall - new int2(2, 0))
                    .Where(IsOpen)
                    .OrderBy(cell => math.distancesq((float2)cell, (float2)field.Size / 2f))
                    .First() + 0.5f;
            }

            /// <summary>A zone's cells, the one nearest the mean of its cells first (ties in the zone's order).</summary>
            private int2[] NearestMiddleFirst(SpawnZoneDefinition zone)
            {
                var mean = zone.Cells.Aggregate(float2.zero, (sum, cell) => sum + (float2)cell) / zone.Cells.Count;
                var cells = zone.Cells.OrderBy(cell => math.distance((float2)cell, mean)).ToArray();
                Assert.That(cells.Length, Is.GreaterThan(GroupSize), "precondition: a cell for each fighter and the walker");
                return cells;
            }

            private long Experience(Entity character)
            {
                return _xp.Of(_sim.EntityManager.GetComponentData<Character>(character));
            }

            /// <summary>The enemies alive in the field.</summary>
            private int LivingEnemies()
            {
                using var query = _sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
                {
                    All = new[] { ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>() },
                    // Dead is enableable: None skips the enemies whose Dead is enabled.
                    None = new[] { ComponentType.ReadOnly<Dead>() },
                });
                query.SetSharedComponentFilter(new LocationId { Index = _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(FieldKey)).Index });
                return query.CalculateEntityCount();
            }

            private int UnitCount()
            {
                return CountInField(ComponentType.ReadOnly<Team>());
            }

            /// <summary>The field's entities with a component (living or dead).</summary>
            private int CountInField(ComponentType type)
            {
                using var query = _sim.EntityManager.CreateEntityQuery(type, ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<LocationId>());
                query.SetSharedComponentFilter(new LocationId { Index = _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(FieldKey)).Index });
                return query.CalculateEntityCount();
            }
        }

        /// <summary>What <see cref="RunPathLines"/> measured.</summary>
        private sealed class PathLinesRun
        {
            /// <summary>Every measured frame's <see cref="PathLines.Sync"/>.</summary>
            public List<double> FrameMs { get; } = new List<double>();

            /// <summary>The measured frames that laid every line whole (only with the goals moved).</summary>
            public List<double> WholeFrameMs { get; } = new List<double>();

            /// <summary>The other measured frames.</summary>
            public List<double> OtherFrameMs { get; } = new List<double>();

            public int Vertices { get; set; }

            public int Rebuilds { get; set; }

            public int FullRebuilds { get; set; }

            public int WholeBeforeMeasured { get; set; }
        }

        /// <summary>What <see cref="MeasurePropFade"/> measured.</summary>
        private sealed class PropFadeRun
        {
            public readonly List<double> IdleMs = new List<double>();
            public readonly List<double> BusyMs = new List<double>();
            /// <summary>The search for the covering props repeated after each busy frame, by itself.</summary>
            public readonly List<double> FindMs = new List<double>();
            public int FadedAtRest;
            public int IdleWrites;
            public int BusyWrites;
            public int FewestOnScreen;
            public int MostOnScreen;
            public int UnderStrip;
            /// <summary>Props found over the units in a busy frame, on average, a prop once for each unit under it.</summary>
            public double FoundPerFrame;
            /// <summary>Props that came over a unit or left the last one in a busy tick, on average.</summary>
            public double ChangedPerTick;
        }
    }
}
