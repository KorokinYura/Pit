using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.Tests.Timing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The simulation tick on the shipped maps with every spawn zone full, measured as <see cref="StressTests"/> measures its crowds
    /// and under the same ceilings, the fields, the old forest and the field under their own: with groups in one location alone, the cellar still to be found,
    /// while the others stand frozen with all their enemies, and with groups in every location. Nobody dies while it is measured, so the zones stay full; what a death
    /// costs is in the crowds' rows. The ticks in which a location is entered and freezes are measured by themselves, and so are those
    /// in which several groups enter a boss's den, each an instance of its own, and leave it.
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
        /// <summary>The one charge anybody has there: the hired warriors haven't learned theirs.</summary>
        private const string BoarCharge = "boar_charge";
        /// <summary>So that nobody dies while it is measured.</summary>
        private const int SturdyMaxHp = 100_000;
        /// <summary>New worlds: a location is entered for the first time once in each.</summary>
        private const int Rounds = 7;
        /// <summary>What lies on the ground of each location when all of them freeze and thaw in one tick.</summary>
        private const int LootPerLocation = 100;
        /// <summary>Found by walking from the outpost.</summary>
        private const string HiddenLocation = "cellar";
        private const string Den = "pack_leader_den";
        private const string DenKey = "wolf_lure";
        /// <summary>By a leader, at both its triggers.</summary>
        private const int CalledWolves = 8;
        /// <summary>The training's quest that asks for characters together in the fields.</summary>
        private const string VisitQuest = "two_is_a_company";
        // At least 1.5 times the worst value of three noisy runs, of two for the forest, the field and the den (measurements.md): they catch a tick grown far dearer, not a small change.
        private const double EntryCeilingMs = 7.0;
        private const double FreezeCeilingMs = 1.0;
        private const double ReturnCeilingMs = 4.0;
        private const double OneOfEachCeilingMs = 5.5;
        private const double FieldsTickCeilingMs = 2.0;
        private const double FieldsWorstTickCeilingMs = 4.0;
        private const double ForestTickCeilingMs = 2.0;
        private const double ForestWorstTickCeilingMs = 4.0;
        private const double FieldTickCeilingMs = 2.5;
        private const double FieldWorstTickCeilingMs = 5.0;
        private const double DenCeilingMs = 4.5;

        [OneTimeSetUp]
        public void RequireSynchronousBurstAndWarmUp()
        {
            new SynchronousBurst().Require();

            // One small run first, so no test's spawn tick measures the cold start (first Burst call, first world).
            new CrowdRun(1, 8, 1, new int2(30, 30)).Measure();
            WarmUpFreezeAndThaw();
        }

        [Test]
        public void GroupsInTheOutpost_ZonesFull_TickUnderCeiling()
        {
            Measure("outpost", StressTests.TickCeilingMs, StressTests.BigFieldWorstTickCeilingMs);
        }

        [Test]
        public void GroupsInTheFields_ZonesFull_TickUnderCeiling()
        {
            Measure("fields", FieldsTickCeilingMs, FieldsWorstTickCeilingMs);
        }

        [Test]
        public void GroupsInTheOldForest_ZonesFull_TickUnderCeiling()
        {
            Measure("old_forest", ForestTickCeilingMs, ForestWorstTickCeilingMs);
        }

        [Test]
        public void GroupsInTheField_ZonesFull_TickUnderCeiling()
        {
            Measure("field", FieldTickCeilingMs, FieldWorstTickCeilingMs);
        }

        [Test]
        public void GroupsInEveryLocation_ZonesFull_TickUnderCeiling()
        {
            Measure(null, StressTests.TickCeilingMs, StressTests.BigFieldWorstTickCeilingMs);
        }

        /// <summary>
        /// The ticks of a group's first entry into each location, of the location's freeze after it left and of its return, each
        /// alone; then the same three for every location in one tick, a group in each and loot on the ground: the first is what a late
        /// save's load costs. The tick after a freeze, in which nothing happens, is what the freeze compares with.
        /// Printed, the median of the rounds; those of every location in one tick have ceilings.
        /// </summary>
        [Test]
        public void EveryLocationEnteredInOneTick_UnderCeilings()
        {
            using var subscene = new SimulationSubscene();
            var content = SturdyContent(subscene);
            var settings = subscene.Find<SimConfigAuthoring>();
            var locations = OrdinaryLocations(content);
            var alone = locations.ToDictionary(location => location.Key, _ => new EntryTimes());
            var together = new EntryTimes();
            using var measured = new MeasuredTime();
            for (int round = 0; round < Rounds; round++)
            {
                using (var sim = FreezingWorld(content, settings))
                {
                    var group = NewGroup(sim, "scout");
                    // Another first one in every round: it pays for the world's first enemies.
                    int first = round % locations.Count;
                    foreach (var location in locations.Skip(first).Concat(locations.Take(first)))
                    {
                        LeaveAndReturn(sim, new[] { (group, location) }, 0, settings.FreezeDelayTicks, alone[location.Key], measured);
                        sim.Recall(group);
                    }
                }

                using (var sim = FreezingWorld(content, settings))
                {
                    sim.ActiveCharacterLimit = locations.Count * GroupSize;
                    LeaveAndReturn(sim, locations.Select(location => (NewGroup(sim, location.Key), location)).ToArray(), LootPerLocation, settings.FreezeDelayTicks, together, measured);
                }
            }

            foreach (var location in locations)
            {
                TestContext.WriteLine($"[Stress] {location.Key}, {PlacesIn(location)} enemies, entered by {GroupSize}: {alone[location.Key]}");
            }

            TestContext.WriteLine($"[Stress] all {locations.Count} locations in one tick, {locations.Sum(PlacesIn)} enemies, {GroupSize} characters in each, and after the first entry {LootPerLocation} items: {together}");
            Assert.That(together.FirstEntry, Is.LessThan(EntryCeilingMs), "every location entered in one tick");
            Assert.That(together.Freeze, Is.LessThan(FreezeCeilingMs), "every location frozen in one tick");
            Assert.That(together.Return, Is.LessThan(ReturnCeilingMs), "a return to every location in one tick");
        }

        /// <summary>
        /// One tick in which a group enters a location for the first time, another returns to a frozen one and a third freezes, left long
        /// enough ago: the three locations with the most enemies, the dearest visit to the largest, loot on the ground of the other two. The
        /// median of the rounds, each in a new world, is under the ceiling.
        /// </summary>
        [Test]
        public void EntryReturnAndFreezeInOneTick_UnderCeiling()
        {
            using var subscene = new SimulationSubscene();
            var content = SturdyContent(subscene);
            var settings = subscene.Find<SimConfigAuthoring>();
            var largest = OrdinaryLocations(content).OrderByDescending(PlacesIn).Take(3).ToList();
            var (entered, returnedTo, left) = (largest[0], largest[1], largest[2]);
            var ms = new List<double>();
            using var measured = new MeasuredTime();
            for (int round = 0; round < Rounds; round++)
            {
                using var sim = FreezingWorld(content, settings);
                sim.ActiveCharacterLimit = largest.Count * GroupSize;
                var newcomers = NewGroup(sim, "newcomer");
                var returning = NewGroup(sim, "returning");
                var leaving = NewGroup(sim, "leaving");
                VisitAndRecall(sim, returning, returnedTo);
                // The recall's tick is the first one without a group.
                sim.Tick(settings.FreezeDelayTicks + 1);
                VisitAndRecall(sim, leaving, left);
                sim.Tick(settings.FreezeDelayTicks);
                Assert.That(largest.Select(location => IsFrozen(sim, location)), Is.EqualTo(new[] { true, true, false }), "precondition: the third is the only one awake");
                Assert.That(EnemiesIn(sim, entered.Key, EntityQueryOptions.IncludeDisabledEntities), Is.Zero, "precondition: nobody was ever in the first");
                Assert.That(EnemiesIn(sim, returnedTo.Key), Is.Zero, "precondition: the second's enemies wait");
                Assert.That(EnemiesIn(sim, left.Key), Is.EqualTo(PlacesIn(left)), "precondition: the third's don't yet");

                sim.Queue(new SendGroupRequest { Group = newcomers, LocationId = new ContentId(entered.Key) });
                sim.Queue(new SendGroupRequest { Group = returning, LocationId = new ContentId(returnedTo.Key) });
                ms.Add(MeasureTick(sim, measured));

                Assert.That(sim.RejectionReasons(), Is.Empty);
                Assert.That(largest.Select(location => IsFrozen(sim, location)), Is.EqualTo(new[] { false, false, true }), "two thawed and one froze in this tick");
                Assert.That(EnemiesIn(sim, entered.Key), Is.EqualTo(PlacesIn(entered)), "the first's enemies were made");
                Assert.That(EnemiesIn(sim, returnedTo.Key), Is.EqualTo(PlacesIn(returnedTo)), "the second's are back");
                Assert.That(EnemiesIn(sim, left.Key), Is.Zero, "the third's wait");
                Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.EqualTo(LootPerLocation), "of the loot only the second's lies there");
            }

            double median = MedianOf(ms);
            TestContext.WriteLine($"[Stress] in one tick {GroupSize} characters enter {entered.Key} for the first time ({PlacesIn(entered)} enemies made), {GroupSize} return to the frozen {returnedTo.Key} ({PlacesIn(returnedTo)}) and {left.Key} freezes ({PlacesIn(left)}), {LootPerLocation} items in each of these two: median of {Rounds} rounds {median:F3} ms, worst {ms.Max():F3} ms");
            Assert.That(median, Is.LessThan(OneOfEachCeilingMs), "an entry, a return and a freeze in one tick");
        }

        /// <summary>
        /// The tick in which several groups enter the pack leader's den, the first into the instance that is there from the start and each
        /// other into one made for it, and the one in which all are recalled: every den is emptied, of its leader and of the wolves it called, and
        /// the instances stay. The medians of the rounds, each in a new world, are under the ceiling. The ticks between the two, with the howls, are printed only.
        /// </summary>
        [Test]
        public void SeveralGroupsIntoTheDenAndOut_EachInOneTick_UnderCeiling()
        {
            using var subscene = new SimulationSubscene();
            var content = SturdyContent(subscene);
            var settings = subscene.Find<SimConfigAuthoring>();
            var entries = new List<double>();
            var fights = new List<double>();
            var recalls = new List<double>();
            using var measured = new MeasuredTime();
            for (int round = 0; round < Rounds; round++)
            {
                using var sim = FreezingWorld(content, settings);
                sim.ActiveCharacterLimit = GroupsPerLocation * GroupSize;
                sim.Give(sim.Stash, DenKey, GroupsPerLocation);
                var groups = Enumerable.Range(0, GroupsPerLocation).Select(i => NewGroup(sim, $"group {i}")).ToList();
                groups.ForEach(group => sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId(Den) }));
                entries.Add(MeasureTick(sim, measured));
                Assert.That(sim.RejectionReasons(), Is.Empty);
                Assert.That(groups.Select(group => sim.EntityManager.GetComponentData<Group>(group).Location).Where(den => den != Entity.Null).Distinct().Count(), Is.EqualTo(GroupsPerLocation), "each in a den of its own");
                Assert.That(sim.CountEntitiesWith<EnemyUnit>(), Is.EqualTo(GroupsPerLocation), "a leader in each");

                CallBothPacks(sim);
                for (int i = 0; i < WarmUpTicks; i++)
                {
                    fights.Add(MeasureTick(sim, measured));
                }

                Assert.That(sim.CountEntitiesWith<EnemyUnit>(), Is.EqualTo(GroupsPerLocation * (1 + CalledWolves)), "and the wolves of both howls");
                groups.ForEach(group => sim.Queue(new RecallGroupRequest { Group = group }));
                recalls.Add(MeasureTick(sim, measured));
                Assert.That(sim.RejectionReasons(), Is.Empty);
                Assert.That(sim.CountEntitiesWith<EnemyUnit>(), Is.Zero, "every den was emptied in this tick");
            }

            var (entry, recall) = (MedianOf(entries), MedianOf(recalls));
            TestContext.WriteLine($"[Stress] {GroupsPerLocation} groups of {GroupSize} into {Den} in one tick: median of {Rounds} rounds {entry:F3} ms, worst {entries.Max():F3} ms; recalled in one tick: {recall:F3} ms, worst {recalls.Max():F3} ms");
            TestContext.WriteLine($"[Stress] the {WarmUpTicks} ticks between them, both howls among them, {GroupsPerLocation * (1 + CalledWolves)} enemies at the end: average {fights.Average():F3} ms, worst {fights.Max():F3} ms");
            Assert.That(entry, Is.LessThan(DenCeilingMs), "the entry of all");
            Assert.That(recall, Is.LessThan(DenCeilingMs), "the recall of all");
        }

        /// <summary>
        /// What QuestProgressSystem's look at an unmet Visit costs a tick: two worlds side by side, the training's quest taken in both, in one
        /// without its Visit. Everyone stands in the fields among calm enemies, and the Visit asks for one more than a group has, so each tick
        /// counts every group's living members. The roster of the training's end and one far larger. Printed, no ceiling.
        /// </summary>
        [TestCase(1, 3)]
        [TestCase(10, 5)]
        public void UnmetVisit_QuestProgress_Printed(int groups, int groupSize)
        {
            using var subscene = new SimulationSubscene();
            var settings = subscene.Find<SimConfigAuthoring>();
            using var visiting = StandingInTheFields(settings, groups, groupSize, isVisitAsked: true);
            using var plain = StandingInTheFields(settings, groups, groupSize, isVisitAsked: false);
            int visitingPasses = FullPasses(visiting);
            int plainPasses = FullPasses(plain);
            var visitingUs = new double[MeasuredTicks];
            var plainUs = new double[MeasuredTicks];
            using (var measured = new MeasuredTime())
            {
                for (int i = 0; i < MeasuredTicks; i++)
                {
                    // Each goes first in every other tick.
                    bool isVisitingFirst = i % 2 == 0;
                    if (isVisitingFirst)
                    {
                        visitingUs[i] = MeasureQuestProgress(visiting, measured);
                    }

                    plainUs[i] = MeasureQuestProgress(plain, measured);
                    if (!isVisitingFirst)
                    {
                        visitingUs[i] = MeasureQuestProgress(visiting, measured);
                    }
                }
            }

            var (visit, none) = (SpreadOf(visitingUs), SpreadOf(plainUs));
            TestContext.WriteLine($"[Perf] {nameof(QuestProgressSystem)}, {groups * groupSize} characters in groups of {groupSize} in the fields, us average / p99 / worst of {MeasuredTicks} ticks: " +
                $"an unmet Visit {Words(visit)}, the quest without it {Words(none)}, difference {Words(visit - none)}");
            Assert.That(visiting.ActiveQuests.Single().Progress[1], Is.EqualTo(groupSize), "a whole group was counted, and the Visit is unmet");
            Assert.That(FullPasses(visiting), Is.EqualTo(visitingPasses), "no full pass with the Visit");
            Assert.That(FullPasses(plain), Is.EqualTo(plainPasses), "nor without it");
        }

        /// <summary>A warm world of the shipped content whose characters stand in the fields under manual control, the quest taken.</summary>
        private SimTestWorld StandingInTheFields(SimConfigAuthoring settings, int groups, int groupSize, bool isVisitAsked)
        {
            var content = new ShippedContent().Create();
            content.Enemies.ForEach(enemy => enemy.Temperament = Temperament.Passive);
            var quest = content.Quests.Find(candidate => candidate.Key == VisitQuest);
            var visit = quest.Objectives.Single(objective => objective.Kind == QuestObjectiveKind.Visit);
            Assert.That(quest.Objectives.IndexOf(visit), Is.EqualTo(1), "precondition: the Visit is the second objective");
            visit.Count = groupSize + 1;
            if (!isVisitAsked)
            {
                quest.Objectives.Remove(visit);
            }

            var sim = FreezingWorld(content, settings);
            try
            {
                sim.ActiveCharacterLimit = groups * groupSize;
                for (int i = 0; i < groups; i++)
                {
                    var group = NewGroup(sim, $"visitor {i}", groupSize);
                    sim.SendGroup(group, visit.Location!);
                    Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: sent");
                    foreach (var member in sim.EntityManager.GetBuffer<GroupMemberEntry>(group, true).AsNativeArray().ToArray())
                    {
                        sim.SetAutoAttack(member.Character, false);
                        sim.SetControlMode(member.Character, ControlMode.Manual);
                    }
                }

                sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity).Add(new CompletedQuest { QuestId = new ContentId(quest.Requires!) });
                sim.TakeQuest(VisitQuest);
                Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: taken");
                for (int i = 0; i < WarmUpTicks; i++)
                {
                    sim.TickBySystem(new Dictionary<string, double>());
                }

                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>One tick run system by system; the microseconds of QuestProgressSystem in it.</summary>
        private double MeasureQuestProgress(SimTestWorld sim, MeasuredTime measured)
        {
            var split = new Dictionary<string, double>();
            sim.TickBySystem(split);
            measured.Add(split.Values.Sum());
            return split.Single(system => system.Key.EndsWith(nameof(QuestProgressSystem))).Value * 1000.0;
        }

        private int FullPasses(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<QuestProgressSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<QuestProgressSystem>(handle).FullPasses;
        }

        /// <summary>Average, p99 and worst.</summary>
        private double3 SpreadOf(double[] values)
        {
            return new double3(values.Average(), values.OrderBy(value => value).ElementAt((int)(values.Length * 0.99)), values.Max());
        }

        private string Words(double3 spread) => $"{spread.x:F2} / {spread.y:F2} / {spread.z:F2}";

        /// <summary>Four groups of four warriors a location, each in the middle of a zone of its own, among enemies that all attack first.</summary>
        /// <param name="only">The one location with groups in it, or null for groups in every one; the zones are full everywhere.</param>
        private void Measure(string? only, double averageCeilingMs, double worstCeilingMs)
        {
            using var subscene = new SimulationSubscene();
            var content = SturdyContent(subscene);
            var settings = subscene.Find<SimConfigAuthoring>();
            Assert.That(settings.FreezeDelayTicks, Is.Positive, "precondition: the game freezes locations");
            var dummies = content.Enemies.Where(enemy => enemy.IsDummy).Select(enemy => enemy.Key).ToList();
            var locations = OrdinaryLocations(content);
            var fought = locations.Where(location => only == null || location.Key == only).ToList();
            var frozen = locations.Except(fought).ToList();
            Assert.That(fought, Is.Not.Empty, "precondition");
            using var sim = new SimTestWorld(content, 1, settings, freezeDelayTicks: settings.FreezeDelayTicks);
            using var measured = new MeasuredTime();
            var stopwatch = Stopwatch.StartNew();
            sim.Tick();
            double firstTickMs = stopwatch.Elapsed.TotalMilliseconds;
            measured.Add(firstTickMs);
            VisitAndLeave(sim, frozen, settings.FreezeDelayTicks);
            if (only != null)
            {
                // Closed, as in the training: its door is looked for in every tick.
                sim.CloseLocation(HiddenLocation);
            }

            sim.Gold = 1_000_000_000L;
            sim.ActiveCharacterLimit += fought.Count * GroupsPerLocation * GroupSize;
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

            foreach (var location in fought)
            {
                Assert.That(EnemiesIn(sim, location.Key), Is.EqualTo(PlacesIn(location)), $"every zone of {location.Key} filled when the first group came");
            }

            var charges = new ChargeCounts(new ContentId(BoarCharge));
            charges.Look(sim, isCounted: false);
            for (int i = 0; i < WarmUpTicks; i++)
            {
                sim.Tick();
                charges.Look(sim, isCounted: true);
            }

            var ms = new double[MeasuredTicks];
            var living = locations.ToDictionary(location => location.Key, _ => new List<int>());
            var struck = new HashSet<Entity>();
            for (int i = 0; i < ms.Length; i++)
            {
                stopwatch.Restart();
                sim.Tick();
                ms[i] = stopwatch.Elapsed.TotalMilliseconds;
                measured.Add(ms[i]);
                charges.Look(sim, isCounted: true);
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

            TestContext.WriteLine($"[Stress] shipped locations, groups in {string.Join(", ", fought.Select(location => location.Key))}: {fighters.Count} characters, {struck.Count(fighters.Contains)} of them hit an enemy, {sim.CountEntitiesWith<EnemyUnit>()} enemies; {ms.Average():F3} ms per tick (average), p99 {ms.OrderBy(tick => tick).ElementAt((int)(ms.Length * 0.99)):F3} ms, worst {ms.Max():F3} ms, the world's first tick {firstTickMs:F3} ms");
            TestContext.WriteLine($"[Stress]   living enemies in a tick, fewest and average: {string.Join(", ", living.Select(location => $"{location.Key} {location.Value.Min()} and {location.Value.Average():F1}"))}");
            TestContext.WriteLine($"[Stress]   charges started {charges.Started.Take(WarmUpTicks).Sum()} in the warm-up's {WarmUpTicks} ticks, {charges.Started.Skip(WarmUpTicks).Sum()} in the measured {MeasuredTicks}");
            TestContext.WriteLine($"[Stress]   average ms per tick by system, in {SplitTicks} ticks after them (jobs completed after each system, so slower than a plain tick): {default(SystemTimes).Slowest(split, SplitTicks)}");
            TestContext.WriteLine($"[Stress]   the physics group {split.Where(entry => entry.Key.EndsWith(nameof(PhysicsSystemGroup))).Sum(entry => entry.Value) / SplitTicks:F3} ms of it; bodies of walls: {string.Join(", ", locations.Select(location => $"{location.Key} {WallsIn(sim, location.Key)}"))}");
            Assert.That(ms.Average(), Is.LessThan(averageCeilingMs), "the average tick");
            Assert.That(ms.Max(), Is.LessThan(worstCeilingMs), "the worst tick");
            Assert.That(firstTickMs, Is.LessThan(StressTests.SpawnTickCeilingMs), "the world's first tick");
            foreach (var location in frozen)
            {
                Assert.That(living[location.Key].Max(), Is.Zero, $"no enemy of {location.Key} is enabled without a group");
                Assert.That(EnemiesIn(sim, location.Key, EntityQueryOptions.IncludeDisabledEntities), Is.EqualTo(PlacesIn(location)), $"they all wait in {location.Key}");
                Assert.That(DynamicBodiesIn(sim, location.Key), Is.Zero, $"no dynamic body in {location.Key} without a group");
            }

            foreach (var location in fought)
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

        /// <summary>The shipped content whose warriors and enemies never die of a fight, the enemies all attacking first.</summary>
        private ContentDefinitions SturdyContent(SimulationSubscene subscene)
        {
            var content = new ContentAssetConverter(new MapReader()).Convert(subscene.Catalog.Assets);
            new ShippedContent().MakeEnemiesAggressive(content);
            content.Classes.Find(characterClass => characterClass.Key == "warrior").BaseStats.MaxHp = SturdyMaxHp;
            foreach (var enemy in content.Enemies.FindAll(enemy => !enemy.IsDummy))
            {
                enemy.Stats.MaxHp = SturdyMaxHp;
            }

            return content;
        }

        private void WarmUpFreezeAndThaw()
        {
            const int delay = 5;
            using var sim = new SimTestWorld(ticks: 1, freezeDelayTicks: delay);
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));
            sim.SendGroup(group, "field");
            sim.DropItem("rat_tail", 1, "field", new float2(5.5f, 5.5f));
            sim.Recall(group);
            sim.Tick(delay);
            Assert.That(sim.EntityManager.IsComponentEnabled<Frozen>(sim.GetLocation("field")), Is.True, "precondition: the warm-up freezes");
            sim.SendGroup(group, "field");
        }

        /// <summary>A world with money to hire for, after its first tick.</summary>
        private SimTestWorld FreezingWorld(ContentDefinitions content, SimConfigAuthoring settings)
        {
            var sim = new SimTestWorld(content, 1, settings, ticks: 1, freezeDelayTicks: settings.FreezeDelayTicks);
            sim.Gold = 1_000_000_000L;
            sim.ActiveCharacterLimit = GroupSize;
            return sim;
        }

        private Entity NewGroup(SimTestWorld sim, string name, int size = GroupSize)
        {
            var members = Enumerable.Range(0, size).Select(i => sim.Hire($"{name} {i}", "warrior")).ToArray();
            Assert.That(members, Has.None.EqualTo(Entity.Null), "precondition: every hire was accepted");
            return sim.CreateGroup(members);
        }

        /// <summary>Every location filled by a group that came and left, and frozen after it.</summary>
        private void VisitAndLeave(SimTestWorld sim, IReadOnlyList<LocationDefinition> locations, int freezeDelayTicks)
        {
            if (locations.Count == 0)
            {
                return;
            }

            var scouts = sim.CreateGroup(sim.Hire("scout", "warrior"));
            foreach (var location in locations)
            {
                sim.SendGroup(scouts, location.Key);
                Assert.That(EnemiesIn(sim, location.Key), Is.EqualTo(PlacesIn(location)), $"every zone of {location.Key} filled at the first entry");
                sim.Recall(scouts);
            }

            sim.Tick(freezeDelayTicks);
        }

        /// <summary>A group enters, loot falls, and its recall waits for the next tick.</summary>
        private void VisitAndRecall(SimTestWorld sim, Entity group, LocationDefinition location)
        {
            sim.SendGroup(group, location.Key);
            Assert.That(sim.RejectionReasons(), Is.Empty, "precondition: sent");
            Drop(sim, location, LootPerLocation);
            sim.Queue(new RecallGroupRequest { Group = group });
        }

        private bool IsFrozen(SimTestWorld sim, LocationDefinition location)
        {
            return sim.EntityManager.IsComponentEnabled<Frozen>(sim.GetLocation(location.Key));
        }

        /// <summary>Measures four ticks: the groups' first entry, the freeze after they left, a quiet one after it, their return.</summary>
        private void LeaveAndReturn(SimTestWorld sim, (Entity Group, LocationDefinition Location)[] visits, int loot, int freezeDelayTicks, EntryTimes times, MeasuredTime measured)
        {
            times.FirstEntries.Add(MeasureEntry(sim, visits, measured));
            foreach (var (group, location) in visits)
            {
                Drop(sim, location, loot);
                sim.Queue(new RecallGroupRequest { Group = group });
            }

            sim.Tick(freezeDelayTicks);
            Assert.That(visits.Select(visit => EnemiesIn(sim, visit.Location.Key)), Is.EqualTo(visits.Select(visit => PlacesIn(visit.Location))), "precondition: not frozen yet");
            times.Freezes.Add(MeasureTick(sim, measured));
            Assert.That(visits.Select(visit => EnemiesIn(sim, visit.Location.Key)), Has.All.Zero, "frozen in this tick");
            Assert.That(visits.Select(visit => DynamicBodiesIn(sim, visit.Location.Key)), Has.All.Zero, "without a dynamic body");
            times.QuietTicks.Add(MeasureTick(sim, measured));
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.Zero, "the loot waits too");
            times.Returns.Add(MeasureEntry(sim, visits, measured));
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.EqualTo(visits.Length * loot), "all of it lies there again");
        }

        /// <summary>One item on a cell of the spawn zones after the other, out of the reach of whoever stands at the entry.</summary>
        private void Drop(SimTestWorld sim, LocationDefinition location, int count)
        {
            var cells = location.SpawnZones.SelectMany(zone => zone.Cells).ToList();
            for (int i = 0; i < count; i++)
            {
                sim.DropItem("coal", 1, location.Key, (float2)cells[i % cells.Count] + 0.5f);
            }
        }

        private double MeasureEntry(SimTestWorld sim, (Entity Group, LocationDefinition Location)[] visits, MeasuredTime measured)
        {
            foreach (var (group, location) in visits)
            {
                sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId(location.Key) });
            }

            double ms = MeasureTick(sim, measured);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(visits.Select(visit => EnemiesIn(sim, visit.Location.Key)), Is.EqualTo(visits.Select(visit => PlacesIn(visit.Location))), "every zone full in the entry's tick");
            return ms;
        }

        private double MeasureTick(SimTestWorld sim, MeasuredTime measured)
        {
            var stopwatch = Stopwatch.StartNew();
            sim.Tick();
            double ms = stopwatch.Elapsed.TotalMilliseconds;
            measured.Add(ms);
            return ms;
        }

        private Entity[] SendInto(SimTestWorld sim, string location, SpawnZoneDefinition zone)
        {
            var middle = new float2((float)zone.Cells.Average(cell => cell.x), (float)zone.Cells.Average(cell => cell.y));
            var cells = zone.Cells.OrderBy(cell => math.distance(cell, middle)).ToList();
            var group = NewGroup(sim, $"{location} {zone.Cells[0]}");
            var members = sim.EntityManager.GetBuffer<GroupMemberEntry>(group, true).AsNativeArray().ToArray().Select(entry => entry.Character).ToArray();
            sim.SendGroup(group, location);
            for (int i = 0; i < members.Length; i++)
            {
                sim.Teleport(members[i], (float2)cells[i % cells.Count] + 0.5f);
            }

            return members;
        }

        /// <summary>Every leader's health is put under its last trigger, so it howls twice, one howl after the other.</summary>
        private void CallBothPacks(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(typeof(EnemyUnit));
            using var leaders = query.ToEntityArray(Allocator.Temp);
            foreach (var leader in leaders)
            {
                sim.EntityManager.SetHealth(leader, sim.EntityManager.MaxHealthOf(leader) / 5);
            }
        }

        /// <summary>Those with one map for everybody: no hub, and no boss's den, which has an instance for every group in it and takes a key.</summary>
        private List<LocationDefinition> OrdinaryLocations(ContentDefinitions content)
        {
            return content.Locations.Where(location => !location.IsHub && string.IsNullOrEmpty(location.KeyItem)).ToList();
        }

        private double MedianOf(List<double> ms) => ms.OrderBy(value => value).ElementAt(ms.Count / 2);

        private int PlacesIn(LocationDefinition location) => location.SpawnZones.Sum(zone => zone.Count);

        /// <summary>The living ones; those of a frozen location only with the option that includes disabled entities.</summary>
        private int EnemiesIn(SimTestWorld sim, string location, EntityQueryOptions options = EntityQueryOptions.Default)
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<EnemyUnit, LocationId>().WithNone<Dead>().WithOptions(options).Build(sim.EntityManager);
            query.SetSharedComponentFilter(new LocationId { Index = IndexOf(sim, location) });
            return query.CalculateEntityCount();
        }

        private int WallsIn(SimTestWorld sim, string location)
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<PhysicsCollider, LocationId>().WithNone<Team>().Build(sim.EntityManager);
            query.SetSharedComponentFilter(new LocationId { Index = IndexOf(sim, location) });
            return query.CalculateEntityCount();
        }

        private int DynamicBodiesIn(SimTestWorld sim, string location)
        {
            int index = IndexOf(sim, location);
            return sim.GetSingleton<PhysicsWorldSingleton>().DynamicBodies.ToArray().Count(body => sim.EntityManager.GetSharedComponent<LocationId>(body.Entity).Index == index);
        }

        private int IndexOf(SimTestWorld sim, string location)
        {
            return sim.EntityManager.GetComponentData<Location>(sim.GetLocation(location)).Index;
        }

        /// <summary>The milliseconds of one kind of visit, a value a round.</summary>
        private sealed class EntryTimes
        {
            public List<double> FirstEntries { get; } = new List<double>();

            public List<double> Freezes { get; } = new List<double>();

            public List<double> QuietTicks { get; } = new List<double>();

            public List<double> Returns { get; } = new List<double>();

            public double FirstEntry => MedianOf(FirstEntries);

            public double Freeze => MedianOf(Freezes);

            public double Return => MedianOf(Returns);

            public override string ToString()
            {
                return $"first entry {Words(FirstEntries)}, freeze {Words(Freezes)}, a quiet tick after it {Words(QuietTicks)}, return {Words(Returns)}";
            }

            private string Words(List<double> ms)
            {
                return $"{MedianOf(ms):F3} ms (worst {ms.Max():F3})";
            }

            private double MedianOf(List<double> ms)
            {
                return ms.OrderBy(value => value).ElementAt(ms.Count / 2);
            }
        }
    }
}
