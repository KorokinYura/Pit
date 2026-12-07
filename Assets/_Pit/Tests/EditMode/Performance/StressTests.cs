using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The plan's performance ceilings, measured in a batchmode EditMode run (Burst compiled synchronously, safety checks on):
    /// hundreds of fighting units per simulation tick, and hundreds of visible unit views per presentation frame.
    /// </summary>
    [Category("Performance")]
    public sealed class StressTests
    {
        private const double TickCeilingMs = 10.0;   // one tenth of the 100 ms tick interval (Global Constraints)
        private const double ViewSyncCeilingMs = 2.0;

        private const int WarmUpTicks = 100;
        private const int MeasuredTicks = 600;
        private const int EnemiesPerSpreadLocation = 40;
        private const int TanksPerSpreadLocation = 4;

        private readonly int2 _locationSize = new int2(30, 30);

        [OneTimeSetUp]
        public void RequireSynchronousBurst()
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
            run.AssertTanksFoughtThroughout();
        }

        [Test]
        public void WalledLocations_500Units_TickUnderCeiling()
        {
            var run = new CrowdRun(12, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize, walled: true);

            double millisecondsPerTick = run.Measure();

            Print("12 walled locations", run, millisecondsPerTick);
            Assert.That(millisecondsPerTick, Is.LessThan(TickCeilingMs));
            run.AssertTanksFoughtThroughout();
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

        [Test]
        public void Scaling_Printed()
        {
            foreach (int locationCount in new[] { 3, 6, 12 })
            {
                var run = new CrowdRun(locationCount, EnemiesPerSpreadLocation, TanksPerSpreadLocation, _locationSize);

                double millisecondsPerTick = run.Measure();

                Print($"{locationCount} locations", run, millisecondsPerTick);
                run.AssertTanksFoughtThroughout();
            }
        }

        [Test]
        public void UnitViews_250Visible_SyncUnderCeiling()
        {
            const int tankCount = 8;
            const int enemyCount = 242;
            const int unitCount = tankCount + enemyCount;
            using var sim = new SimTestWorld(new CrowdedContent().Create(1, enemyCount, _locationSize));
            using var rig = new PresentationRig();
            sim.Tick();
            sim.ActiveCharacterLimit = tankCount;
            var tanks = Enumerable.Range(0, tankCount).Select(i => sim.Hire($"tank{i}", "tank")).ToArray();
            var group = sim.CreateGroup(tanks);
            sim.SendGroup(group, "crowd0");
            sim.Observe(group);
            TickUntilUnitCount(sim, "crowd0", unitCount);

            // With the AI off nobody fights, so all 250 stay visible. Everyone shuttles left and right in step (see
            // OrderShuttle); the tanks move from the entry to a free column left of the rats first, so nobody is in anyone's way.
            sim.DisableDecisions();
            for (int i = 0; i < tanks.Length; i++)
            {
                sim.Teleport(tanks[i], new float2(2.5f, 8f + 2f * i));
            }

            var units = UnitsIn(sim, "crowd0");
            float tickSeconds = 1f / sim.GetSingleton<SimConfig>().TicksPerSecond;

            var watched = new WatchedLocation(sim.World);
            var map = new MapView(sim.World, watched, rig.Scene, rig.Config);
            var clock = new TickClock(sim.World);
            var projection = new IsoProjection(rig.Scene);
            using var views = new UnitViews(sim.World, watched, projection, clock, new UnitViewFactory(rig.Scene, rig.Config, projection), rig.Config);

            // The first frames create the pooled views; the measured frames only move them.
            const int warmUpFrames = 10;
            const int measuredFrames = 100;
            const int legFrames = 10;
            var stopwatch = new Stopwatch();
            var positions = units.Select(sim.LocalPosition).ToArray();
            int movedViews = 0;
            for (int frame = 0; frame < warmUpFrames + measuredFrames; frame++)
            {
                if (frame % legFrames == 0)
                {
                    OrderShuttle(sim, units, frame / legFrames % 2 == 0 ? 1f : -1f);
                }

                sim.Tick();
                if (frame >= warmUpFrames)
                {
                    movedViews += CountMoved(sim, units, positions);
                }

                float now = frame * tickSeconds;
                watched.Refresh();
                map.Sync();
                clock.Observe(now);
                if (frame >= warmUpFrames)
                {
                    stopwatch.Start();
                }

                views.Sync(now + tickSeconds * 0.5f);
                stopwatch.Stop();
            }

            double millisecondsPerSync = stopwatch.Elapsed.TotalMilliseconds / measuredFrames;
            double movedShare = (double)movedViews / (measuredFrames * unitCount);
            TestContext.WriteLine($"[Stress] {views.Visible.Count} visible unit views ({movedShare:P0} moved per frame): {millisecondsPerSync:F3} ms per view sync");
            Assert.That(views.Visible.Count, Is.EqualTo(unitCount), "every unit stayed visible");
            Assert.That(movedShare, Is.GreaterThan(0.95), "the views moved during the measured frames");
            Assert.That(millisecondsPerSync, Is.LessThan(ViewSyncCeilingMs));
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

        private void Print(string label, CrowdRun run, double millisecondsPerTick)
        {
            TestContext.WriteLine($"[Stress] {label}, {run.UnitCount} units: {millisecondsPerTick:F3} ms per tick (average), p99 {run.P99TickMs:F3} ms, worst {run.WorstTickMs:F3} ms, spawn tick {run.SpawnTickMs:F3} ms, {millisecondsPerTick * 1000.0 / run.UnitCount:F2} µs per unit");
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
        /// Crowded locations with a group of sturdy tanks fighting in each; measures the average tick after a warm-up and
        /// remembers each tank's experience before the measurement.
        /// </summary>
        private sealed class CrowdRun
        {
            private readonly int _locationCount;
            private readonly int _enemiesPerLocation;
            private readonly int _tanksPerLocation;
            private readonly int2 _size;
            private readonly bool _walled;
            private Entity[] _tanks = Array.Empty<Entity>();
            private long[] _xpBefore = Array.Empty<long>();
            private long[] _xpAfter = Array.Empty<long>();
            private bool[] _aliveAfter = Array.Empty<bool>();

            public CrowdRun(int locationCount, int enemiesPerLocation, int tanksPerLocation, int2 size, bool walled = false)
            {
                _size = size;
                _walled = walled;
                _locationCount = locationCount;
                _enemiesPerLocation = enemiesPerLocation;
                _tanksPerLocation = tanksPerLocation;
            }

            public int UnitCount => _locationCount * (_enemiesPerLocation + _tanksPerLocation);

            /// <summary>The first tick after the world is built (the mass spawn), in milliseconds; set by Measure.</summary>
            public double SpawnTickMs { get; private set; }

            /// <summary>The 99th percentile of the measured ticks, in milliseconds (a spike number steadier than the worst); set by Measure.</summary>
            public double P99TickMs { get; private set; }

            /// <summary>The slowest measured tick, in milliseconds; set by Measure.</summary>
            public double WorstTickMs { get; private set; }

            /// <summary>Builds the world, warms it up and returns the measured milliseconds per tick (the average).</summary>
            public double Measure()
            {
                using var sim = new SimTestWorld(new CrowdedContent().Create(_locationCount, _enemiesPerLocation, _size, _walled));
                var spawnStopwatch = Stopwatch.StartNew();
                sim.Tick();
                spawnStopwatch.Stop();
                SpawnTickMs = spawnStopwatch.Elapsed.TotalMilliseconds;
                sim.ActiveCharacterLimit = _locationCount * _tanksPerLocation;
                _tanks = new Entity[_locationCount * _tanksPerLocation];
                for (int l = 0; l < _locationCount; l++)
                {
                    var members = new Entity[_tanksPerLocation];
                    for (int t = 0; t < _tanksPerLocation; t++)
                    {
                        members[t] = sim.Hire($"tank{l}_{t}", "tank");
                        _tanks[l * _tanksPerLocation + t] = members[t];
                    }

                    sim.SendGroup(sim.CreateGroup(members), $"crowd{l}");
                }

                var xp = new XpTotals(sim.GetSingleton<LevelingRules>());
                sim.Tick(WarmUpTicks);
                _xpBefore = _tanks.Select(tank => xp.Of(sim.EntityManager.GetComponentData<Character>(tank))).ToArray();
                var tickStopwatch = new Stopwatch();
                var tickTimes = new double[MeasuredTicks];
                double totalMs = 0.0;
                WorstTickMs = 0.0;
                for (int i = 0; i < MeasuredTicks; i++)
                {
                    tickStopwatch.Restart();
                    sim.Tick();
                    tickStopwatch.Stop();
                    double tickMs = tickStopwatch.Elapsed.TotalMilliseconds;
                    tickTimes[i] = tickMs;
                    totalMs += tickMs;
                    WorstTickMs = Math.Max(WorstTickMs, tickMs);
                }

                _aliveAfter = _tanks.Select(tank => sim.EntityManager.HasComponent<LocalTransform>(tank)).ToArray();
                _xpAfter = _tanks.Select(tank => xp.Of(sim.EntityManager.GetComponentData<Character>(tank))).ToArray();
                Array.Sort(tickTimes);
                P99TickMs = tickTimes[(int)(MeasuredTicks * 0.99)];
                return totalMs / MeasuredTicks;
            }

            /// <summary>The measured world was busy: every tank survived and kept earning experience the whole time.</summary>
            public void AssertTanksFoughtThroughout()
            {
                for (int i = 0; i < _tanks.Length; i++)
                {
                    Assert.That(_aliveAfter[i], Is.True, $"tank {i} died");
                    Assert.That(_xpAfter[i], Is.GreaterThan(_xpBefore[i]), $"tank {i} stopped fighting");
                }
            }
        }
    }
}
