using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.Tests.Timing;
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
        public void ObservedGroup_DoesNotChangeOutcome_WhenOneIsManual()
        {
            ulong observed = RunWithManual(observesManual: true);
            ulong unobserved = RunWithManual(observesManual: false);

            Assert.That(unobserved, Is.EqualTo(observed));
        }

        /// <summary>
        /// The same with everything of Plan 06 M4 at work: costly looped skills, regeneration and a stance on every
        /// character, which fall asleep and wake.
        /// </summary>
        [Test]
        public void ObservedGroup_DoesNotChangeOutcome_WithManaRegenerationAndToggles()
        {
            ulong switching = RunInStances(seed: 1, switchObservedEvery: 500);
            ulong unobserved = RunInStances(seed: 1, switchObservedEvery: 0);

            Assert.That(switching, Is.EqualTo(unobserved));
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
            using var measured = new MeasuredTime();
            var stopwatch = Stopwatch.StartNew();
            const int measuredTicks = 600;
            sim.Tick(measuredTicks);
            stopwatch.Stop();
            measured.Add(stopwatch.Elapsed.TotalMilliseconds);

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
            var heroes = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior"), sim.Hire("c", "warrior") };
            return RunFieldAndCellar(sim, heroes, switchObservedEvery, () => { });
        }

        /// <summary>
        /// As <see cref="RunTwoGroups"/>, with a battle cry that costs mana, health and mana regenerating and every warrior in
        /// a stance that drains fast; also checks that all of it happened.
        /// </summary>
        private ulong RunInStances(uint seed, int switchObservedEvery)
        {
            const int battleCryCost = 5;
            var content = new ToggleContent().Create();
            content.Skills.Find(skill => skill.Key == "battle_cry").ManaCost = battleCryCost;
            foreach (string stance in new[] { ToggleContent.Berserker, ToggleContent.Guard })
            {
                content.Skills.Find(skill => skill.Key == stance).ManaDrain = 200;
            }

            using var sim = new SimTestWorld(content, seed);
            var heroes = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior"), sim.Hire("c", "warrior") };
            var rules = sim.GetSingleton<StatRules>();
            rules.HpRegenPermille = 20;
            rules.ManaRegenPermille = 50;
            sim.SetSingleton(rules);
            for (int i = 0; i < heroes.Length; i++)
            {
                string stance = i % 2 == 0 ? ToggleContent.Berserker : ToggleContent.Guard;
                sim.SetKnownLevel(heroes[i], stance, 1);
                sim.PutOnBar(heroes[i], 10, stance);
                sim.SwitchToggle(heroes[i], stance, true);
            }

            var last = new Mana[heroes.Length];
            var slept = new bool[heroes.Length];
            int casts = 0, regained = 0, fellAsleep = 0, woke = 0;
            ulong hash = RunFieldAndCellar(sim, heroes, switchObservedEvery, () =>
            {
                for (int i = 0; i < heroes.Length; i++)
                {
                    // A character that fell is no unit and has no mana.
                    if (!sim.EntityManager.HasComponent<Mana>(heroes[i]))
                    {
                        last[i] = default;
                        slept[i] = false;
                        continue;
                    }

                    var mana = sim.EntityManager.GetComponentData<Mana>(heroes[i]);
                    bool isAsleep = sim.EntityManager.GetBuffer<ActiveToggle>(heroes[i], true)[0].IsAsleep;
                    // A drain alone takes 2 points in a tick.
                    casts += last[i].Current - mana.Current >= battleCryCost - 1 ? 1 : 0;
                    regained += mana.Current > last[i].Current ? 1 : 0;
                    fellAsleep += isAsleep && !slept[i] ? 1 : 0;
                    woke += !isAsleep && slept[i] ? 1 : 0;
                    (last[i], slept[i]) = (mana, isAsleep);
                }
            });

            TestContext.WriteLine($"{casts} costly casts, mana regained {regained} times, stances fell asleep {fellAsleep} times and woke {woke} times");
            Assert.That(casts, Is.GreaterThan(0), "precondition: mana was spent on a skill");
            Assert.That(regained, Is.GreaterThan(heroes.Length), "precondition: mana came back, after the arrival's full mana");
            Assert.That(fellAsleep, Is.GreaterThan(0), "precondition: a stance slept");
            Assert.That(woke, Is.GreaterThan(0), "precondition: a stance woke");
            return hash;
        }

        /// <summary>
        /// The first hero alone in the field and the others in the cellar, for 3000 ticks with a check after each; the state hash
        /// after them.
        /// </summary>
        private ulong RunFieldAndCellar(SimTestWorld sim, Entity[] heroes, int switchObservedEvery, Action afterTick)
        {
            var sender = new SimCommandSender(new SimRequestWriter(sim.World));
            var groups = new[] { sim.CreateGroup(heroes[0]), sim.CreateGroup(heroes.Skip(1).ToArray()) };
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
                afterTick();
            }

            return new SimStateHasher().Hash(sim);
        }

        /// <summary>
        /// A warrior on autobattle in the field and, in the cellar, two warriors whose first one is on manual control without
        /// an order, with one of the two groups observed; the state hash after 2000 ticks, in the hub view.
        /// </summary>
        private ulong RunWithManual(bool observesManual)
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            sim.EntityManager.SetComponentData(b, new Control { Mode = ControlMode.Manual });
            var autoGroup = sim.CreateGroup(a);
            var manualGroup = sim.CreateGroup(b, c);
            sim.SendGroup(autoGroup, "field");
            sim.SendGroup(manualGroup, "cellar");
            sim.Observe(observesManual ? manualGroup : autoGroup);
            sim.Tick(2000);
            // The hash includes the watched group; what is compared is the outcome.
            sim.Observe(Entity.Null);
            return new SimStateHasher().Hash(sim);
        }

        private long TotalXp(SimTestWorld sim, Entity character)
        {
            return new XpTotals(sim.GetSingleton<LevelingRules>()).Of(sim.EntityManager.GetComponentData<Character>(character));
        }
    }
}
