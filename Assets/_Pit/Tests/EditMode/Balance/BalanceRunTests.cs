using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Setup;
using Pit.Tests.Support;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.Balance
{
    /// <summary>The balance run and its report, on the test content and config with short runs.</summary>
    public sealed class BalanceRunTests
    {
        private const float TenMinutes = 10f / 60f;
        private const int UnloadEveryMinutes = 5;

        [Test]
        public void ShortRun_FieldWarrior_EarnsGoldXpAndKills()
        {
            // Nothing heals the warrior and every bite takes at least MinDamage, a whole point: about a hundred of them in the ten
            // minutes, so it gets twice its health.
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.Attack = 3;
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 200;
            var metrics = new BalanceRun(content, new TestConfig()).Run(Warriors("field", 1), 1, TenMinutes, UnloadEveryMinutes);

            Assert.That(metrics.GoldPerHour, Is.GreaterThan(0));
            Assert.That(metrics.XpPerHour, Is.GreaterThan(0));
            Assert.That(metrics.KillsPerHour, Is.GreaterThan(0));
            Assert.That(metrics.LootValuePerHour, Is.GreaterThan(0), "rat tails reach the stash through the unloads");
            // A level 1 warrior beats the test field's single rat (a bite takes 1 of its 200 HP) every time, so no death is the
            // expected outcome here, not just an allowed one: a death would mean the run or the content changed.
            Assert.That(metrics.DeathsPerHour, Is.EqualTo(0));
            Assert.That(metrics.EndLevel, Is.GreaterThanOrEqualTo(1));
            Assert.That(metrics.TickMs, Is.GreaterThan(0));
        }

        [Test]
        public void SameSeed_SameMetrics()
        {
            var run = new BalanceRun(new TestContent().Create(), new TestConfig());

            var first = run.Run(Warriors("field", 1), 4, TenMinutes, UnloadEveryMinutes);
            var second = run.Run(Warriors("field", 1), 4, TenMinutes, UnloadEveryMinutes);

            Assert.That(second.GoldPerHour, Is.EqualTo(first.GoldPerHour));
            Assert.That(second.XpPerHour, Is.EqualTo(first.XpPerHour));
            Assert.That(second.KillsPerHour, Is.EqualTo(first.KillsPerHour));
            Assert.That(second.LootValuePerHour, Is.EqualTo(first.LootValuePerHour));
            Assert.That(second.DeathsPerHour, Is.EqualTo(first.DeathsPerHour));
            Assert.That(second.EndLevel, Is.EqualTo(first.EndLevel));
        }

        /// <summary>The report measures what the group farms, not what the config's stash holds: no loot is left out for a full stash.</summary>
        [Test]
        public void SmallStashInConfig_LootValueWhole()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "rat_tail").MaxStack = 1;

            var roomy = new BalanceRun(content, new TestConfig()).Run(Warriors("field", 1), 1, TenMinutes, UnloadEveryMinutes);
            var small = new BalanceRun(content, new TestConfig { StashCapacity = 1 }).Run(Warriors("field", 1), 1, TenMinutes, UnloadEveryMinutes);

            Assert.That(small.LootValuePerHour, Is.EqualTo(roomy.LootValuePerHour));
        }

        [Test]
        public void SeedNotPositive_Throws()
        {
            var run = new BalanceRun(new TestContent().Create(), new TestConfig());

            // Unity.Mathematics.Random rejects a seed of 0, and a negative int would wrap to an unrelated uint.
            Assert.Throws<ArgumentOutOfRangeException>(() => run.Run(Warriors("field", 1), 0, TenMinutes, UnloadEveryMinutes));
            Assert.Throws<ArgumentOutOfRangeException>(() => run.Run(Warriors("field", 1), -1, TenMinutes, UnloadEveryMinutes));
        }

        [Test]
        public void GroupWipedOut_RecalledResentAndCounted()
        {
            var metrics = new BalanceRun(HardHittingRats(), new TestConfig()).Run(Warriors("field", 1), 1, TenMinutes, UnloadEveryMinutes);

            Assert.That(metrics.DeathsPerHour, Is.GreaterThan(6), "more than one death in ten minutes: the wiped group was recalled and sent again");
            Assert.That(metrics.KillsPerHour, Is.GreaterThan(0));
        }

        [Test]
        public void Gear_EquippedIntoFreeFittingSlots()
        {
            var loadout = new BalanceLoadout(new TestContent().Create());

            Assert.That(loadout.Place(new[] { "rusty_sword", "wooden_shield", "leather_cap" }), Is.EqualTo(new[] { 0, 1, 2 }), "main hand, off hand, helmet");
            var error = Assert.Throws<ArgumentException>(() => loadout.Place(new[] { "rusty_sword", "rusty_sword" }));
            Assert.That(error.Message, Does.Contain("rusty_sword"), "no scenario dual wields");
            error = Assert.Throws<ArgumentException>(() => loadout.Place(new[] { "rat_tail" }));
            Assert.That(error.Message, Does.Contain("rat_tail"), "not equipment");
        }

        [Test]
        public void Gear_TwoHandedBlocksOffHand()
        {
            var loadout = new BalanceLoadout(new TestContent().Create());

            var error = Assert.Throws<ArgumentException>(() => loadout.Place(new[] { "great_axe", "wooden_shield" }));
            Assert.That(error.Message, Does.Contain("wooden_shield"));
            error = Assert.Throws<ArgumentException>(() => loadout.Place(new[] { "wooden_shield", "great_axe" }));
            Assert.That(error.Message, Does.Contain("great_axe"));
            Assert.That(loadout.Place(new[] { "great_axe", "leather_cap" }), Is.EqualTo(new[] { 0, 2 }));
        }

        [Test]
        public void Setup_SetsLevelGearAndEmptiesTheWallet()
        {
            var content = new TestContent().Create();
            var bare = new BalanceRun(content, new TestConfig()).Run(Warriors("arena", 1), 1, 1f / 3600f, UnloadEveryMinutes);
            Assert.That(bare.EndLevel, Is.EqualTo(1));

            var leveled = new BalanceSetup("leveled", "arena", "warrior", 2, 5, new[] { "iron_sword", "iron_helmet" });
            var metrics = new BalanceRun(content, new TestConfig()).Run(leveled, 1, 1f / 3600f, UnloadEveryMinutes);

            Assert.That(metrics.EndLevel, Is.EqualTo(5));
            Assert.That(metrics.GoldPerHour, Is.EqualTo(0), "the wallet is emptied after the hires");
        }

        [Test]
        public void Writer_TableHasEveryScenarioRow()
        {
            var rows = new List<(BalanceSetup setup, BalanceMetrics mean)>
            {
                (Warriors("field", 1), new BalanceMetrics(1234.4, 2000.6, 30, 400, 0, 2.5, 0.123)),
                (new BalanceSetup("cellar geared", "cellar", "warrior", 3, 5, new[] { "iron_sword", "iron_helmet" }), new BalanceMetrics(10, 20, 30, 40, 5, 5.26, 1.5)),
            };

            var lines = new BalanceReportWriter().Write(rows, 2f, new[] { 1, 2, 3 }).Split('\n').Where(line => line.StartsWith("|")).ToArray();

            Assert.That(lines.Length, Is.EqualTo(4), "header, separator and one line per row");
            Assert.That(lines[2], Does.Contain("field warrior x1"));
            Assert.That(lines[2], Does.Contain("1234"));
            Assert.That(lines[2], Does.Contain("2001"));
            Assert.That(lines[2], Does.Contain("2.5"), "end level keeps a decimal");
            Assert.That(lines[2], Does.Contain("0.12"), "tick ms to 0.01 with the invariant culture");
            Assert.That(lines[3], Does.Contain("cellar geared"));
            Assert.That(lines[3], Does.Contain("| 5.3 |"), "end level to one decimal");
            Assert.That(lines[3], Does.Contain("| 2 |"), "gear count");
        }

        [Test]
        public void Writer_HeaderNamesHoursAndSeeds()
        {
            var text = new BalanceReportWriter().Write(new List<(BalanceSetup setup, BalanceMetrics mean)>(), 2f, new[] { 1, 2, 3 });

            Assert.That(text, Does.Contain("2 game hours"));
            Assert.That(text, Does.Contain("seeds 1, 2, 3"));
        }

        [Test]
        public void ShippedSettings_ImplementISimSettings()
        {
            var gameObject = new GameObject("config");
            try
            {
                var authoring = gameObject.AddComponent<SimConfigAuthoring>();
                var settings = authoring as ISimSettings;

                Assert.That(settings, Is.Not.Null);
                // The defaults are the plan's values, as in SimConfigAuthoringTests: TestConfig's, except the game starts
                // with 3 active characters and hiring costs gold.
                var expected = new TestConfig().CreateSimConfig();
                expected.StartingActiveCharacterLimit = 3;
                Assert.That(settings!.CreateSimConfig(), Is.EqualTo(expected));
                Assert.That(settings.CreateEconomyRules().HireCost, Is.EqualTo(1000));
                // Values set on the component are what the interface hands out.
                authoring.TicksPerSecond = 20;
                authoring.RejoinDelayTicks = 7;
                authoring.HireCost = 1234;
                Assert.That(settings.CreateSimConfig().TicksPerSecond, Is.EqualTo(20));
                Assert.That(settings.CreateSimConfig().RejoinDelayTicks, Is.EqualTo(7));
                Assert.That(settings.CreateEconomyRules().HireCost, Is.EqualTo(1234));
                Assert.That(new TestConfig() as ISimSettings, Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void ShippedScenarios_FieldAndCellar_ThreeLoadouts()
        {
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<BalanceScenarioSet>("Assets/_Pit/Balance/BalanceScenarios.asset");

            Assert.That(set, Is.Not.Null);
            Assert.That(set.Hours, Is.EqualTo(2f));
            Assert.That(set.Seeds, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(set.UnloadEveryMinutes, Is.EqualTo(10));
            var setups = set.Scenarios.Select(scenario => scenario.ToSetup()).ToArray();
            Assert.That(setups.Length, Is.EqualTo(6));
            Assert.That(setups.Select(setup => setup.LocationKey).Distinct(), Is.EquivalentTo(new[] { "field", "cellar" }));
            Assert.That(setups.All(setup => setup.ClassKey == "warrior"), Is.True);
            Assert.That(setups.All(setup => setup.Characters == 1), Is.True);
            Assert.That(setups.Count(setup => setup.Level == 1 && setup.GearKeys.Count == 0), Is.EqualTo(2));
            Assert.That(setups.Count(setup => setup.Level == 1 && setup.GearKeys.SequenceEqual(new[] { "rusty_sword", "wooden_shield", "leather_cap" })), Is.EqualTo(2));
            Assert.That(setups.Count(setup => setup.Level == 5 && setup.GearKeys.SequenceEqual(new[] { "iron_sword", "iron_helmet", "wooden_shield" })), Is.EqualTo(2));
        }

        [Test]
        public void Scenario_ToSetup_UsesAssetNames()
        {
            var assets = new List<ScriptableObject>();
            try
            {
                var location = Create<LocationAsset>("field", assets);
                var characterClass = Create<ClassAsset>("warrior", assets);
                var sword = Create<ItemAsset>("rusty_sword", assets);
                var scenario = new BalanceScenario { Name = "field geared", Location = location, Class = characterClass, Characters = 3, Level = 2, Gear = new List<ItemAsset> { sword } };

                var setup = scenario.ToSetup();

                Assert.That(setup.Name, Is.EqualTo("field geared"));
                Assert.That(setup.LocationKey, Is.EqualTo("field"));
                Assert.That(setup.ClassKey, Is.EqualTo("warrior"));
                Assert.That(setup.Characters, Is.EqualTo(3));
                Assert.That(setup.Level, Is.EqualTo(2));
                Assert.That(setup.GearKeys, Is.EqualTo(new[] { "rusty_sword" }));
            }
            finally
            {
                foreach (var asset in assets)
                {
                    Object.DestroyImmediate(asset);
                }
            }
        }

        private T Create<T>(string name, List<ScriptableObject> created) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            created.Add(asset);
            return asset;
        }

        private BalanceSetup Warriors(string locationKey, int characters)
        {
            return new BalanceSetup($"{locationKey} warrior x{characters}", locationKey, "warrior", characters, 1, Array.Empty<string>());
        }

        /// <summary>The test content with rats that kill a warrior in one bite.</summary>
        private ContentDefinitions HardHittingRats()
        {
            var content = new TestContent().Create();
            var rat = content.Enemies.First(enemy => enemy.Key == "rat");
            rat.Stats.Attack = 1000;
            return content;
        }
    }
}
