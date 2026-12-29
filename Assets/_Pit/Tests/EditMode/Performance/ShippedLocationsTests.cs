using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.Tests.Timing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The simulation tick on the shipped maps with every spawn zone full, measured as <see cref="StressTests"/> measures its crowds
    /// and under the same ceilings: with groups in the outpost alone, the cellar still to be found, while the enemies of the others stand there and decide, and with
    /// groups in every location. Nobody dies while it is measured, so the zones stay full; what a death costs is in the crowds' rows.
    /// </summary>
    [Category("Performance")]
    public sealed class ShippedLocationsTests
    {
        private const int WarmUpTicks = CrowdRun.WarmUpTicks;
        private const int MeasuredTicks = CrowdRun.MeasuredTicks;
        private const int GroupSize = 4;
        private const int GroupsPerLocation = 4;
        /// <summary>The ticks after the measured ones that are run system by system, for the printed split.</summary>
        private const int SplitTicks = 100;
        /// <summary>So that nobody dies while it is measured.</summary>
        private const int SturdyMaxHp = 100_000;
        /// <summary>Found by walking from the outpost.</summary>
        private const string HiddenLocation = "cellar";

        [OneTimeSetUp]
        public void RequireSynchronousBurstAndWarmUp()
        {
            new SynchronousBurst().Require();

            // One small run first, so no test's spawn tick measures the cold start (first Burst call, first world).
            new CrowdRun(1, 8, 1, new int2(30, 30)).Measure();
        }

        [Test]
        public void GroupsInTheOutpost_ZonesFull_TickUnderCeiling()
        {
            Measure("outpost");
        }

        [Test]
        public void GroupsInEveryLocation_ZonesFull_TickUnderCeiling()
        {
            Measure(null);
        }

        /// <summary>Four groups of four warriors a location, each in the middle of a zone of its own, among enemies that all attack first.</summary>
        /// <param name="only">The one location with groups in it, or null for groups in every one; the zones are full everywhere.</param>
        private void Measure(string? only)
        {
            using var subscene = new SimulationSubscene();
            var content = new ContentAssetConverter(new MapReader()).Convert(subscene.Catalog.Assets);
            new ShippedContent().MakeEnemiesAggressive(content);
            content.Classes.Find(characterClass => characterClass.Key == "warrior").BaseStats.MaxHp = SturdyMaxHp;
            foreach (var enemy in content.Enemies.FindAll(enemy => !enemy.IsDummy))
            {
                enemy.Stats.MaxHp = SturdyMaxHp;
            }

            var dummies = content.Enemies.Where(enemy => enemy.IsDummy).Select(enemy => enemy.Key).ToList();
            var locations = content.Locations.Where(location => !location.IsHub).ToList();
            var fought = locations.Where(location => only == null || location.Key == only).ToList();
            Assert.That(fought, Is.Not.Empty, "precondition");
            using var sim = new SimTestWorld(content, 1, subscene.Find<SimConfigAuthoring>());
            using var measured = new MeasuredTime();
            var stopwatch = Stopwatch.StartNew();
            sim.Tick();
            double spawnTickMs = stopwatch.Elapsed.TotalMilliseconds;
            measured.Add(spawnTickMs);
            foreach (var location in locations)
            {
                Assert.That(EnemiesIn(sim, location.Key), Is.EqualTo(PlacesIn(location)), $"every zone of {location.Key} filled on the first tick");
            }

            if (only != null)
            {
                // Closed, as in the training: its door is looked for in every tick.
                sim.CloseLocation(HiddenLocation);
            }

            sim.Gold = 1_000_000_000L;
            sim.ActiveCharacterLimit = fought.Count * GroupsPerLocation * GroupSize;
            var fighters = new List<Entity>();
            foreach (var location in fought)
            {
                // The first zone of every enemy, then the others.
                var zones = location.SpawnZones.Where(zone => !dummies.Contains(zone.Enemy!)).ToList();
                var chosen = zones.GroupBy(zone => zone.Enemy).Select(kind => kind.First()).ToList();
                chosen = chosen.Concat(zones.Except(chosen)).Take(GroupsPerLocation).ToList();
                foreach (var zone in chosen)
                {
                    fighters.AddRange(SendInto(sim, location.Key, zone));
                }
            }

            sim.Tick(WarmUpTicks);
            var ms = new double[MeasuredTicks];
            var living = locations.ToDictionary(location => location.Key, _ => new List<int>());
            var struck = new HashSet<Entity>();
            for (int i = 0; i < ms.Length; i++)
            {
                stopwatch.Restart();
                sim.Tick();
                ms[i] = stopwatch.Elapsed.TotalMilliseconds;
                measured.Add(ms[i]);
                struck.UnionWith(sim.Events<HitEvent>().Where(hit => hit.Amount > 0).Select(hit => hit.Source));
                foreach (var location in locations)
                {
                    living[location.Key].Add(EnemiesIn(sim, location.Key));
                }
            }

            var split = new Dictionary<string, double>();
            for (int i = 0; i < SplitTicks; i++)
            {
                sim.TickBySystem(split);
            }

            TestContext.WriteLine($"[Stress] shipped locations, groups in {string.Join(", ", fought.Select(location => location.Key))}: {fighters.Count} characters, {struck.Count(fighters.Contains)} of them hit an enemy, {sim.CountEntitiesWith<EnemyUnit>()} enemies; {ms.Average():F3} ms per tick (average), p99 {ms.OrderBy(tick => tick).ElementAt((int)(ms.Length * 0.99)):F3} ms, worst {ms.Max():F3} ms, spawn tick {spawnTickMs:F3} ms");
            TestContext.WriteLine($"[Stress]   living enemies in a tick, fewest and average: {string.Join(", ", living.Select(location => $"{location.Key} {location.Value.Min()} and {location.Value.Average():F1}"))}");
            TestContext.WriteLine($"[Stress]   average ms per tick by system, in {SplitTicks} ticks after them (jobs completed after each system, so slower than a plain tick): {default(SystemTimes).Slowest(split, SplitTicks)}");
            Assert.That(ms.Average(), Is.LessThan(StressTests.TickCeilingMs));
            Assert.That(ms.Max(), Is.LessThan(StressTests.BigFieldWorstTickCeilingMs), "the worst tick");
            Assert.That(spawnTickMs, Is.LessThan(StressTests.SpawnTickCeilingMs), "the spawn tick");
            foreach (var location in locations)
            {
                Assert.That(living[location.Key].Min(), Is.EqualTo(PlacesIn(location)), $"the zones of {location.Key} stayed full");
            }

            Assert.That(sim.OpenOf(HiddenLocation).Length, Is.EqualTo(only != null ? 0 : 1), "nobody found the hidden door");
            Assert.That(fighters.Where(fighter => sim.EntityManager.IsComponentEnabled<Dead>(fighter)), Is.Empty, "nobody died");
            // Not everybody: one behind a mate at an enemy that never dies waits its turn, as three of the four at the rat king do.
            Assert.That(fighters.Count(struck.Contains), Is.AtLeast(fighters.Count - GroupSize), "nearly everybody hit an enemy in the measured ticks");
            var idle = fighters.GroupBy(fighter => sim.EntityManager.GetComponentData<GroupMember>(fighter).Group).Where(group => !group.Any(struck.Contains));
            Assert.That(idle.Select(group => group.Key), Is.Empty, "every group hit an enemy in the measured ticks");
        }

        private Entity[] SendInto(SimTestWorld sim, string location, SpawnZoneDefinition zone)
        {
            var middle = new float2((float)zone.Cells.Average(cell => cell.x), (float)zone.Cells.Average(cell => cell.y));
            var cells = zone.Cells.OrderBy(cell => math.distance(cell, middle)).ToList();
            var members = Enumerable.Range(0, GroupSize).Select(i => sim.Hire($"{location} {zone.Cells[0]} {i}", "warrior")).ToArray();
            Assert.That(members, Has.None.EqualTo(Entity.Null), "precondition: every hire was accepted");
            sim.SendGroup(sim.CreateGroup(members), location);
            for (int i = 0; i < members.Length; i++)
            {
                sim.Teleport(members[i], (float2)cells[i % cells.Count] + 0.5f);
            }

            return members;
        }

        private int PlacesIn(LocationDefinition location) => location.SpawnZones.Sum(zone => zone.Count);

        /// <summary>The living ones.</summary>
        private int EnemiesIn(SimTestWorld sim, string location)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>(), ComponentType.Exclude<Dead>());
            query.SetSharedComponentFilter(new LocationId { Index = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(location)).Index });
            return query.CalculateEntityCount();
        }
    }
}
