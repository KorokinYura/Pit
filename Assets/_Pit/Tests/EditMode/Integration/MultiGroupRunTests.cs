using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Integration
{
    public sealed class MultiGroupRunTests
    {
        [Test]
        public void TwoGroupsInTwoLocations_BothProgress()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            var fieldGroup = sim.CreateGroup(a);
            sim.SendGroup(fieldGroup, "field");
            sim.SendGroup(sim.CreateGroup(b, c), "cellar");
            sim.Observe(fieldGroup);

            sim.Tick(6000);

            Assert.That(TotalXp(sim, a), Is.GreaterThan(0));
            Assert.That(TotalXp(sim, b) + TotalXp(sim, c), Is.GreaterThan(0));
        }

        [Test]
        public void ObservedGroup_DoesNotChangeOutcome_WhenAllAuto()
        {
            ulong switching = RunTwoGroups(seed: 1, switchObservedEvery: 500);
            ulong unobserved = RunTwoGroups(seed: 1, switchObservedEvery: 0);

            Assert.That(switching, Is.EqualTo(unobserved));
        }

        [Test]
        public void UnobservedManual_BehavesAsAuto_WhileAnotherGroupIsObserved()
        {
            ulong auto = RunWithOtherGroupObserved(ControlMode.Auto);
            ulong manual = RunWithOtherGroupObserved(ControlMode.Manual);

            Assert.That(manual, Is.EqualTo(auto));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            Assert.That(RunTwoGroups(seed: 5, switchObservedEvery: 0), Is.EqualTo(RunTwoGroups(seed: 5, switchObservedEvery: 0)));
        }

        [Test]
        public void DifferentSeed_DifferentResult()
        {
            // Guards the determinism tests: the hash does see the random rolls (gold, loot, poison).
            Assert.That(RunTwoGroups(seed: 5, switchObservedEvery: 0), Is.Not.EqualTo(RunTwoGroups(seed: 6, switchObservedEvery: 0)));
        }

        [Test]
        [Category("Performance")]
        public void FourLocationsThirtyUnits_TickUnder5ms()
        {
            new SynchronousBurst().Require();
            const int locationCount = 4;
            using var sim = new SimTestWorld(new CrowdedContent().Create(locationCount, enemiesPerLocation: 26, new int2(30, 30)));
            var heroes = new Entity[locationCount];
            for (int i = 0; i < locationCount; i++)
            {
                heroes[i] = sim.Hire($"hero{i}", "tank");
                sim.SendGroup(sim.CreateGroup(heroes[i]), $"crowd{i}");
            }

            sim.Tick(100);
            var xpBefore = heroes.Select(hero => TotalXp(sim, hero)).ToArray();
            var stopwatch = Stopwatch.StartNew();
            const int measuredTicks = 600;
            sim.Tick(measuredTicks);
            stopwatch.Stop();

            double millisecondsPerTick = stopwatch.Elapsed.TotalMilliseconds / measuredTicks;
            TestContext.WriteLine($"{millisecondsPerTick:F3} ms per tick");
            Assert.That(millisecondsPerTick, Is.LessThan(5.0));

            // The measured world was busy: every hero survived and kept killing the whole time.
            for (int i = 0; i < locationCount; i++)
            {
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[i]), Is.True, $"hero {i} died");
                Assert.That(TotalXp(sim, heroes[i]), Is.GreaterThan(xpBefore[i]), $"hero {i} stopped fighting");
            }
        }

        /// <summary>A solo warrior in the field and two in the cellar on autobattle; returns the state hash after 3000 ticks.</summary>
        private ulong RunTwoGroups(uint seed, int switchObservedEvery)
        {
            using var sim = new SimTestWorld(seed: seed);
            var sender = new SimCommandSender(new SimRequestWriter(sim.World));
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            var groups = new[] { sim.CreateGroup(a), sim.CreateGroup(b, c) };
            sim.SendGroup(groups[0], "field");
            sim.SendGroup(groups[1], "cellar");

            for (int tick = 0; tick < 3000; tick++)
            {
                if (switchObservedEvery > 0 && tick % switchObservedEvery == 0)
                {
                    sender.ObserveGroup(groups[tick / switchObservedEvery % groups.Length]);
                }

                // The hash includes the watched group: the switching run ends in the hub view, as the other one does.
                if (switchObservedEvery > 0 && tick == 2999)
                {
                    sender.ObserveGroup(Entity.Null);
                }

                sim.Tick();
            }

            return new SimStateHasher().Hash(sim);
        }

        /// <summary>
        /// An observed warrior in the field and, in the cellar, two warriors whose first one has the given control mode;
        /// the state hash after 2000 ticks.
        /// </summary>
        private ulong RunWithOtherGroupObserved(ControlMode mode)
        {
            using var sim = new SimTestWorld();
            var observed = sim.Hire("observed", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            sim.EntityManager.SetComponentData(b, new Control { Mode = mode });
            var observedGroup = sim.CreateGroup(observed);
            sim.SendGroup(observedGroup, "field");
            sim.SendGroup(sim.CreateGroup(b, c), "cellar");
            sim.Observe(observedGroup);
            sim.Tick(2000);
            // The hash includes the control mode; what is compared is the outcome.
            sim.EntityManager.SetComponentData(b, new Control { Mode = ControlMode.Auto });
            return new SimStateHasher().Hash(sim);
        }

        private long TotalXp(SimTestWorld sim, Entity character)
        {
            return new XpTotals(sim.GetSingleton<LevelingRules>()).Of(sim.EntityManager.GetComponentData<Character>(character));
        }
    }
}
