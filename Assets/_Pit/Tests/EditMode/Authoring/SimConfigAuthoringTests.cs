using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;

namespace Pit.Tests.Authoring
{
    /// <summary>The authoring defaults are the plan's values, the same ones the tests run with.</summary>
    public sealed class SimConfigAuthoringTests
    {
        private GameObject? _gameObject;
        private SimConfigAuthoring _authoring = null!;
        private readonly TestConfig _expected = new TestConfig();

        [SetUp]
        public void CreateAuthoring()
        {
            _gameObject = new GameObject("config");
            _authoring = _gameObject.AddComponent<SimConfigAuthoring>();
        }

        [TearDown]
        public void DestroyAuthoring()
        {
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void Defaults_MatchTestConfig()
        {
            // TestConfig keeps 4 active characters so Plan 01's group tests stay valid; the game starts with 3 (Yura).
            var expectedConfig = _expected.CreateSimConfig();
            expectedConfig.StartingActiveCharacterLimit = 3;
            // TestConfig never freezes a location, so its tests' enemies stand there without a group.
            expectedConfig.FreezeDelayTicks = 300;
            Assert.That(_authoring.CreateSimConfig(), Is.EqualTo(expectedConfig));
            // TestConfig regenerates nothing so tests keep their numbers; the game gives back 1% of health and mana (Yura).
            var expectedStats = _expected.CreateStatRules();
            expectedStats.HpRegenPermille = 10;
            expectedStats.ManaRegenPermille = 10;
            // TestConfig has no cap so a test's blocker always blocks; the game stops at 90%.
            expectedStats.MaxBlockChance = 900;
            Assert.That(_authoring.CreateStatRules(), Is.EqualTo(expectedStats));
            Assert.That(_authoring.CreateRegenRules(), Is.EqualTo(_expected.CreateRegenRules()));
            // TestConfig has no damage spread so tests keep their numbers; the game spreads by 10%.
            var expectedCombat = _expected.CreateCombatRules();
            expectedCombat.DamageSpreadPercent = 10;
            Assert.That(_authoring.CreateCombatRules(), Is.EqualTo(expectedCombat));
            Assert.That(_authoring.CreateEffectRules(), Is.EqualTo(_expected.CreateEffectRules()));
            Assert.That(_authoring.CreateLevelingRules(), Is.EqualTo(_expected.CreateLevelingRules()));
            Assert.That(_authoring.CreateMovementRules(), Is.EqualTo(_expected.CreateMovementRules()));
            // TestConfig searches beyond any test map so tests keep their targets; the game searches 12 within 5…20.
            var expectedDecisions = _expected.CreateDecisionRules();
            expectedDecisions.DefaultSearchRadius = 12f;
            expectedDecisions.MinSearchRadius = 5f;
            expectedDecisions.MaxSearchRadius = 20f;
            Assert.That(_authoring.CreateDecisionRules(), Is.EqualTo(expectedDecisions));
            Assert.That(ChancesOf(_authoring.CreateEnhancementRules()), Is.EqualTo(ChancesOf(_expected.CreateEnhancementRules())));
        }

        [Test]
        public void CreateSimConfig_HandOverDistanceNotAboveZero_Throws()
        {
            _authoring.HandOverDistance = 0f;

            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("HandOverDistance"));
        }

        /// <summary>From the middle of a cell beside an NPC, a diagonal one too, a character can always talk to it.</summary>
        [Test]
        public void CreateSimConfig_TalkRangeShortOfADiagonalCell_Throws([Values(1.4f, -1.5f, float.NaN, float.PositiveInfinity)] float range)
        {
            _authoring.TalkRange = range;

            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("TalkRange"));
        }

        [Test]
        public void CreateSimConfig_PassageRangeNotAboveZero_Throws([Values(0f, -1f, float.NaN, float.PositiveInfinity)] float range)
        {
            _authoring.PassageRange = range;

            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("PassageRange"));
        }

        [Test]
        public void CreateSimConfig_RiseTicksBelowOne_Throws()
        {
            _authoring.RiseTicks = 0;

            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("RiseTicks"));
        }

        [Test]
        public void CreateSimConfig_BossRunTicksBelowOne_Throws()
        {
            _authoring.BossRunLootTicks = 0;
            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("BossRunLootTicks"));

            _authoring.BossRunLootTicks = 1;
            _authoring.BossRunWipeTicks = 0;
            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("BossRunWipeTicks"));
        }

        [Test]
        public void CreateSimConfig_FreezeDelayBelowZero_Throws()
        {
            _authoring.FreezeDelayTicks = -1;
            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("FreezeDelayTicks"));

            _authoring.FreezeDelayTicks = 0;
            Assert.That(_authoring.CreateSimConfig().FreezeDelayTicks, Is.Zero, "0 is valid: no location freezes");
        }

        [Test]
        public void CreateSimConfig_ManaThresholdOutsideZeroToHundred_Throws()
        {
            _authoring.DefaultManaThresholdPercent = -1;
            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("DefaultManaThresholdPercent"), "below 0");

            _authoring.DefaultManaThresholdPercent = 101;
            Assert.That(() => _authoring.CreateSimConfig(), Throws.ArgumentException.With.Message.Contains("DefaultManaThresholdPercent"), "above 100");

            _authoring.DefaultManaThresholdPercent = 100;
            Assert.That(_authoring.CreateSimConfig().DefaultManaThresholdPercent, Is.EqualTo(100), "100 is valid");
        }

        /// <summary>The shipped config, as the game bakes it: mana potions are drunk below 30% (Yura's answer).</summary>
        [Test]
        public void ShippedConfig_ManaThreshold()
        {
            using var subscene = new SimulationSubscene();

            Assert.That(subscene.Find<SimConfigAuthoring>().CreateSimConfig().DefaultManaThresholdPercent, Is.EqualTo(30));
        }

        [Test]
        public void CreateCombatRules_CopiesDamageSpread()
        {
            _authoring.DamageSpreadPercent = 25;

            Assert.That(_authoring.CreateCombatRules().DamageSpreadPercent, Is.EqualTo(25));
        }

        /// <summary>The damage is in hundredths, as every amount of damage; what defense is divided by stays in points.</summary>
        [Test]
        public void CreateCombatRules_MinDamageInHundredths_DefenseUnitInPoints()
        {
            _authoring.MinDamage = 2;
            _authoring.DefenseUnit = 80;

            var rules = _authoring.CreateCombatRules();

            Assert.That((rules.MinDamage, rules.DefenseUnit), Is.EqualTo((200, 80)));
        }

        [Test]
        public void CreateCombatRules_DefenseUnitBelowOne_Throws()
        {
            _authoring.DefenseUnit = 0;

            Assert.That(() => _authoring.CreateCombatRules(), Throws.ArgumentException.With.Message.Contains("DefenseUnit"));
        }

        [Test]
        public void CreateCombatRules_MinDamageThatOverflowsInHundredths_Throws()
        {
            _authoring.MinDamage = int.MaxValue / StatRules.Point + 1;

            Assert.That(() => _authoring.CreateCombatRules(), Throws.ArgumentException.With.Message.Contains("MinDamage"));
        }

        [Test]
        public void CreateCombatRules_DamageSpreadOutsideZeroToHundred_Throws()
        {
            _authoring.DamageSpreadPercent = -1;
            Assert.That(() => _authoring.CreateCombatRules(), Throws.ArgumentException.With.Message.Contains("DamageSpreadPercent"), "below 0");

            _authoring.DamageSpreadPercent = 101;
            Assert.That(() => _authoring.CreateCombatRules(), Throws.ArgumentException.With.Message.Contains("DamageSpreadPercent"), "above 100");

            _authoring.DamageSpreadPercent = 100;
            Assert.That(_authoring.CreateCombatRules().DamageSpreadPercent, Is.EqualTo(100), "100 is valid");
        }

        [Test]
        public void CreateStatRules_RegenShareBelowZero_Throws()
        {
            _authoring.HpRegenPermille = -1;
            Assert.That(() => _authoring.CreateStatRules(), Throws.ArgumentException.With.Message.Contains("HpRegenPermille"));

            _authoring.HpRegenPermille = 0;
            _authoring.ManaRegenPermille = -1;
            Assert.That(() => _authoring.CreateStatRules(), Throws.ArgumentException.With.Message.Contains("ManaRegenPermille"));

            _authoring.ManaRegenPermille = 0;
            var expected = _expected.CreateStatRules();
            expected.MaxBlockChance = _authoring.MaxBlockChance;
            Assert.That(_authoring.CreateStatRules(), Is.EqualTo(expected), "0 is valid: no regeneration");
        }

        [TestCase(nameof(SimConfigAuthoring.NeutralBaseStat), 0)]
        [TestCase(nameof(SimConfigAuthoring.LevelBonusPercent), -1)]
        [TestCase(nameof(SimConfigAuthoring.StrengthAttackPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.StrengthCritPowerPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.DexterityMoveSpeedPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.DexterityAttackSpeedPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.DexterityCritChancePermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.VitalityMaxHpPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.IntelligenceMagicAttackPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.IntelligenceCritPowerPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.WisdomCastSpeedPermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.WisdomCritChancePermille), -1)]
        [TestCase(nameof(SimConfigAuthoring.WillpowerMaxManaPermille), -1)]
        public void CreateStatRules_BaseStatNumberBelowItsLeast_Throws(string field, int value)
        {
            typeof(SimConfigAuthoring).GetField(field).SetValue(_authoring, value);

            Assert.That(() => _authoring.CreateStatRules(), Throws.ArgumentException.With.Message.Contains(field));
        }

        [TestCase(nameof(SimConfigAuthoring.DualWieldWeakerPercent), -1)]
        [TestCase(nameof(SimConfigAuthoring.DualWieldAttackPercent), 0)]
        [TestCase(nameof(SimConfigAuthoring.DualWieldSpeedPercent), 0)]
        public void CreateStatRules_DualWieldNumberBelowItsLeast_Throws(string field, int value)
        {
            typeof(SimConfigAuthoring).GetField(field).SetValue(_authoring, value);

            Assert.That(() => _authoring.CreateStatRules(), Throws.ArgumentException.With.Message.Contains(field));
        }

        [Test]
        public void CreateStatRules_MaxBlockChanceOutsideItsRange_Throws([Values(-1, 1001)] int chance)
        {
            _authoring.MaxBlockChance = chance;
            Assert.That(() => _authoring.CreateStatRules(), Throws.ArgumentException.With.Message.Contains("MaxBlockChance"));

            _authoring.MaxBlockChance = math.clamp(chance, 0, 1000);
            Assert.That(_authoring.CreateStatRules().MaxBlockChance, Is.EqualTo(_authoring.MaxBlockChance), "the bound is valid");
        }

        /// <summary>A second weapon never lowers the damage a second: the pair's attack makes up for its speed.</summary>
        [Test]
        public void CreateStatRules_PairWeakerASecond_Throws()
        {
            _authoring.DualWieldAttackPercent = 124;
            Assert.That(() => _authoring.CreateStatRules(), Throws.ArgumentException.With.Message.Contains("DualWieldAttackPercent").And.Message.Contains("DualWieldSpeedPercent"), "124% × 80%");

            (_authoring.DualWieldAttackPercent, _authoring.DualWieldSpeedPercent) = (200, 50);
            var rules = _authoring.CreateStatRules();
            Assert.That((rules.DualWieldAttackPercent, rules.DualWieldSpeedPercent), Is.EqualTo((200, 50)), "exactly 1 is valid");

            (_authoring.DualWieldAttackPercent, _authoring.DualWieldSpeedPercent) = (int.MaxValue, int.MaxValue);
            Assert.That(() => _authoring.CreateStatRules(), Throws.Nothing, "counted wide");
        }

        [Test]
        public void CreateCombatRules_DualWieldHitInterval_AtLeastOne()
        {
            _authoring.DualWieldHitIntervalTicks = 0;
            Assert.That(() => _authoring.CreateCombatRules(), Throws.ArgumentException.With.Message.Contains("DualWieldHitIntervalTicks"));

            _authoring.DualWieldHitIntervalTicks = 5;
            Assert.That(_authoring.CreateCombatRules().DualWieldHitIntervalTicks, Is.EqualTo(5));
        }

        [Test]
        public void CreateCombatRules_CounterDelay_AtLeastOne()
        {
            Assert.That(_authoring.CreateCombatRules().CounterDelayTicks, Is.EqualTo(4));

            _authoring.CounterDelayTicks = 0;
            Assert.That(() => _authoring.CreateCombatRules(), Throws.ArgumentException.With.Message.Contains("CounterDelayTicks"));
        }

        /// <summary>The scene names every number of the base stats and of a pair itself, so it says the same as a fresh config.</summary>
        [Test]
        public void ShippedConfig_BaseStats()
        {
            using var subscene = new SimulationSubscene();

            Assert.That(subscene.Find<SimConfigAuthoring>().CreateStatRules(), Is.EqualTo(_authoring.CreateStatRules()));
        }

        [Test]
        public void CreateRegenRules_IntervalBelowOne_Throws()
        {
            _authoring.RegenIntervalTicks = 0;

            Assert.That(() => _authoring.CreateRegenRules(), Throws.ArgumentException.With.Message.Contains("RegenIntervalTicks"));
        }

        [Test]
        public void CreateRegenRules_WakePercentOutsideZeroToHundred_Throws()
        {
            _authoring.ToggleWakePercent = -1;
            Assert.That(() => _authoring.CreateRegenRules(), Throws.ArgumentException.With.Message.Contains("ToggleWakePercent"), "below 0");

            _authoring.ToggleWakePercent = 101;
            Assert.That(() => _authoring.CreateRegenRules(), Throws.ArgumentException.With.Message.Contains("ToggleWakePercent"), "above 100");

            _authoring.ToggleWakePercent = 100;
            Assert.That(_authoring.CreateRegenRules().ToggleWakePercent, Is.EqualTo(100), "100 is valid");
        }

        /// <summary>The shipped config, as the game bakes it: 1% of health and mana every 5 seconds.</summary>
        [Test]
        public void ShippedConfig_Regeneration()
        {
            using var subscene = new SimulationSubscene();
            var shipped = subscene.Find<SimConfigAuthoring>();

            var stats = shipped.CreateStatRules();
            var regen = shipped.CreateRegenRules();
            Assert.That((stats.HpRegenPermille, stats.ManaRegenPermille), Is.EqualTo((10, 10)));
            Assert.That((regen.IntervalTicks, regen.ToggleWakePercent), Is.EqualTo((50, 30)));
            Assert.That(regen.IntervalTicks, Is.EqualTo(5 * shipped.TicksPerSecond), "5 seconds");
        }

        [Test]
        public void CreateDecisionRules_CopiesUnreachableRetryTicks()
        {
            _authoring.UnreachableRetryTicks = 87;

            Assert.That(_authoring.CreateDecisionRules().UnreachableRetryTicks, Is.EqualTo(87));
        }

        [Test]
        public void CreateDecisionRules_UnreachableRetryTicksBelowOne_Throws()
        {
            _authoring.UnreachableRetryTicks = 0;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("UnreachableRetryTicks"));
        }

        [Test]
        public void CreateDecisionRules_CopiesHeldUpRetryTicks()
        {
            _authoring.HeldUpRetryTicks = 37;

            Assert.That(_authoring.CreateDecisionRules().HeldUpRetryTicks, Is.EqualTo(37));
        }

        [Test]
        public void CreateDecisionRules_HeldUpRetryTicksOutOfRange_Throws([Values(0, 101)] int ticks)
        {
            _authoring.UnreachableRetryTicks = 100;
            _authoring.HeldUpRetryTicks = ticks;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("HeldUpRetryTicks"));
        }

        [Test]
        public void CreateDecisionRules_CopiesRetaliationTicks()
        {
            _authoring.RetaliationTicks = 37;

            Assert.That(_authoring.CreateDecisionRules().RetaliationTicks, Is.EqualTo(37));
        }

        [Test]
        public void CreateDecisionRules_RetaliationTicksBelowOne_Throws()
        {
            _authoring.RetaliationTicks = 0;
            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("RetaliationTicks"));

            _authoring.RetaliationTicks = 1;
            Assert.That(_authoring.CreateDecisionRules().RetaliationTicks, Is.EqualTo(1), "1 is valid");
        }

        [TestCase(0)]
        [TestCase(37)]
        [TestCase(100)]
        public void CreateDecisionRules_CopiesLedOutHealPercent(int percent)
        {
            _authoring.LedOutHealPercent = percent;

            Assert.That(_authoring.CreateDecisionRules().LedOutHealPercent, Is.EqualTo(percent));
        }

        [TestCase(-1)]
        [TestCase(101)]
        public void CreateDecisionRules_LedOutHealPercentOutOfRange_Throws(int percent)
        {
            _authoring.LedOutHealPercent = percent;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("LedOutHealPercent"));
        }

        [Test]
        public void CreateDecisionRules_CopiesTheChaseShares()
        {
            _authoring.DetourPercent = 37;
            _authoring.ChaseRoomPercent = 0;
            _authoring.BlockedStepPercent = 41;

            var rules = _authoring.CreateDecisionRules();
            Assert.That((rules.DetourPercent, rules.ChaseRoomPercent, rules.BlockedStepPercent), Is.EqualTo((37, 0, 41)), "no room is valid");
        }

        [Test]
        public void CreateDecisionRules_DetourPercentBelowOne_Throws()
        {
            _authoring.DetourPercent = 0;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("DetourPercent"));
        }

        [Test]
        public void CreateDecisionRules_ChaseRoomPercentBelowZero_Throws()
        {
            _authoring.ChaseRoomPercent = -1;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("ChaseRoomPercent"));
        }

        [TestCase(0)]
        [TestCase(101)]
        public void CreateDecisionRules_BlockedStepPercentOutOfRange_Throws(int percent)
        {
            _authoring.BlockedStepPercent = percent;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("BlockedStepPercent"));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void CreateDecisionRules_MinStandRangeNotAboveZero_Throws(float range)
        {
            _authoring.MinStandRange = range;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("MinStandRange"));
        }

        [Test]
        public void CreateDecisionRules_StandSearchCells_CopiedAndAboveZero()
        {
            _authoring.StandSearchCells = 7;
            Assert.That(_authoring.CreateDecisionRules().StandSearchCells, Is.EqualTo(7));

            _authoring.StandSearchCells = 0;
            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("StandSearchCells"));
        }

        [Test]
        public void CreateDecisionRules_StandCellsPerTick_CopiedAndAboveZero()
        {
            _authoring.StandCellsPerTick = 7;
            Assert.That(_authoring.CreateDecisionRules().StandCellsPerTick, Is.EqualTo(7));

            _authoring.StandCellsPerTick = 0;
            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("StandCellsPerTick"));
        }

        /// <summary>
        /// The melee skills reach half a tile, the resurrection scroll, the shortest of the ones used from a distance, 2 tiles.
        /// </summary>
        [Test]
        public void ShippedConfig_MinStandRange_BetweenMeleeAndTheScroll()
        {
            using var subscene = new SimulationSubscene();

            Assert.That(subscene.Find<SimConfigAuthoring>().CreateDecisionRules().MinStandRange, Is.EqualTo(1.5f));
        }

        /// <summary>
        /// The shipped config, as the game bakes it: the search distance starts at 12 (Yura) and goes down to 5, the bandit
        /// archer's range (Yura), an enemy that nobody hits for 5 seconds goes home (Yura), and one led out regains a fifth of its
        /// health a second (Yura).
        /// </summary>
        [Test]
        public void ShippedConfig_SearchRangeAndRetaliation()
        {
            using var subscene = new SimulationSubscene();
            var shipped = subscene.Find<SimConfigAuthoring>();

            var rules = shipped.CreateDecisionRules();
            Assert.That((rules.MinSearchRadius, rules.DefaultSearchRadius, rules.MaxSearchRadius), Is.EqualTo((5f, 12f, 20f)));
            Assert.That(rules.AutoAttackRadius, Is.EqualTo(5f), "Yura's 5 cells");
            Assert.That((rules.FollowDistance, rules.FollowStopDistance), Is.EqualTo((2f, 1f)));
            Assert.That(rules.RetaliationTicks, Is.EqualTo(5 * shipped.TicksPerSecond), "5 seconds");
            Assert.That(rules.LedOutHealPercent, Is.EqualTo(20));
        }

        [Test]
        public void CreateDecisionRules_CopiesSearchRange()
        {
            _authoring.DefaultSearchRadius = 5f;
            _authoring.MinSearchRadius = 4f;
            _authoring.MaxSearchRadius = 30f;

            var rules = _authoring.CreateDecisionRules();

            Assert.That(rules.DefaultSearchRadius, Is.EqualTo(5f));
            Assert.That(rules.MinSearchRadius, Is.EqualTo(4f));
            Assert.That(rules.MaxSearchRadius, Is.EqualTo(30f));
        }

        [Test]
        public void CreateDecisionRules_DefaultOutsideRange_Throws()
        {
            _authoring.DefaultSearchRadius = 25f;
            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException, "default above max");

            _authoring.DefaultSearchRadius = 2f;
            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException, "default below min");

            _authoring.DefaultSearchRadius = 8f;
            _authoring.MinSearchRadius = 0f;
            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException, "min not above 0");
        }

        [Test]
        public void CreateDecisionRules_AutoAttackRadius_CopiedAndNotBelowMinSearchRadius()
        {
            _authoring.MinSearchRadius = 4f;
            foreach (float radius in new[] { 4f, 6f })
            {
                _authoring.AutoAttackRadius = radius;
                Assert.That(_authoring.CreateDecisionRules().AutoAttackRadius, Is.EqualTo(radius));
            }

            foreach (float radius in new[] { 3.9f, 0f, float.NaN, float.PositiveInfinity })
            {
                _authoring.AutoAttackRadius = radius;
                Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("AutoAttackRadius"), $"{radius}");
            }
        }

        [Test]
        public void CreateDecisionRules_CopiesRegroupDistances()
        {
            _authoring.RegroupDistance = 6f;
            _authoring.RegroupStopDistance = 3f;

            var rules = _authoring.CreateDecisionRules();

            Assert.That(rules.RegroupDistance, Is.EqualTo(6f));
            Assert.That(rules.RegroupStopDistance, Is.EqualTo(3f));
        }

        [Test]
        public void CreateDecisionRules_CopiesFollowDistances()
        {
            _authoring.FollowDistance = 6f;
            _authoring.FollowStopDistance = 6f;

            var rules = _authoring.CreateDecisionRules();

            Assert.That((rules.FollowDistance, rules.FollowStopDistance), Is.EqualTo((6f, 6f)));
        }

        [Test]
        public void CreateDecisionRules_StopAboveFollow_Throws()
        {
            _authoring.FollowDistance = 4f;
            foreach (float stop in new[] { 4.5f, float.NaN })
            {
                _authoring.FollowStopDistance = stop;
                Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException.With.Message.Contains("FollowStopDistance"), $"{stop}");
            }
        }

        [Test]
        public void CreateDecisionRules_StopAboveRegroup_Throws()
        {
            _authoring.RegroupDistance = 4f;
            _authoring.RegroupStopDistance = 4.5f;

            Assert.That(() => _authoring.CreateDecisionRules(), Throws.ArgumentException);
        }

        [Test]
        public void CreateMovementRules_CopiesSearchBudget()
        {
            _authoring.MaxSearchNodes = 123;

            Assert.That(_authoring.CreateMovementRules().MaxSearchNodes, Is.EqualTo(123));
        }

        [Test]
        public void CreateMovementRules_SearchBudgetBelowOne_Throws()
        {
            _authoring.MaxSearchNodes = 0;

            Assert.That(() => _authoring.CreateMovementRules(), Throws.ArgumentException.With.Message.Contains("MaxSearchNodes"));
        }

        [Test]
        public void CreateMovementRules_CopiesStuckDistance()
        {
            _authoring.StuckDistance = 0.08f;

            Assert.That(_authoring.CreateMovementRules().StuckDistance, Is.EqualTo(0.08f));
        }

        [Test]
        public void CreateMovementRules_StuckDistanceNotAboveZero_Throws()
        {
            _authoring.StuckDistance = 0f;

            Assert.That(() => _authoring.CreateMovementRules(), Throws.ArgumentException.With.Message.Contains("StuckDistance"));
        }

        /// <summary>
        /// The slowest unit (MinSpeedPercent of BaseMoveSpeed) walks this far in RepathIntervalTicks; a StuckDistance not
        /// below it would take every slowed unit for a stuck one.
        /// </summary>
        [Test]
        public void CreateMovementRules_StuckDistanceNotBelowSlowestWalk_Throws()
        {
            _authoring.BaseMoveSpeed = 2.5f;
            _authoring.MinSpeedPercent = 10;
            _authoring.RepathIntervalTicks = 5;
            _authoring.TicksPerSecond = 10;
            _authoring.StuckDistance = 0.125f;

            Assert.That(() => _authoring.CreateMovementRules(), Throws.ArgumentException
                .With.Message.Contains("StuckDistance").And.Message.Contains("MinSpeedPercent"));

            _authoring.StuckDistance = 0.12f;
            Assert.That(_authoring.CreateMovementRules().StuckDistance, Is.EqualTo(0.12f));
        }

        [Test]
        public void CreateMovementRules_CopiesPushSpeed()
        {
            _authoring.PushSpeed = 6f;

            Assert.That(_authoring.CreateMovementRules().PushSpeed, Is.EqualTo(6f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void CreateMovementRules_PushSpeedNotAboveZero_Throws(float speed)
        {
            _authoring.PushSpeed = speed;

            Assert.That(() => _authoring.CreateMovementRules(), Throws.ArgumentException.With.Message.Contains("PushSpeed"));
        }

        /// <summary>A sensor query finds a body the last physics step moved by at most SensorMargin: a pushed one too.</summary>
        [Test]
        public void ShippedPushSpeed_WithinSensorMargin()
        {
            using var subscene = new SimulationSubscene();
            var shipped = subscene.Find<SimConfigAuthoring>();

            var rules = shipped.CreateMovementRules();

            Assert.That(rules.PushSpeed / shipped.TicksPerSecond, Is.LessThanOrEqualTo(rules.SensorMargin));
        }

        [Test]
        public void CreateMovementRules_CopiesChargeStopDistance()
        {
            _authoring.ChargeStopDistance = 0.5f;

            Assert.That(_authoring.CreateMovementRules().ChargeStopDistance, Is.EqualTo(0.5f));
        }

        /// <summary>The target steps on after the runner aimed: a walker's 0.25 a tick may never keep it out of the blow's reach.</summary>
        [TestCase(0f)]
        [TestCase(0.25f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void CreateMovementRules_ChargeStopDistanceWithinAStep_Throws(float distance)
        {
            _authoring.ChargeStopDistance = distance;

            Assert.That(() => _authoring.CreateMovementRules(), Throws.ArgumentException.With.Message.Contains("ChargeStopDistance"));
        }

        /// <summary>The same for the fastest of all, a charging unit.</summary>
        [Test]
        public void ShippedChargeSpeed_WithinSensorMargin()
        {
            using var subscene = new SimulationSubscene();
            var shipped = subscene.Find<SimConfigAuthoring>();

            var rules = shipped.CreateMovementRules();
            var charges = subscene.Catalog.Assets.OfType<SkillAsset>().Where(skill => skill.ChargeSpeed > 0f).ToArray();

            Assert.That(charges, Is.Not.Empty);
            foreach (var charge in charges)
            {
                Assert.That(charge.ChargeSpeed / shipped.TicksPerSecond, Is.LessThanOrEqualTo(rules.SensorMargin), charge.name);
            }
        }

        /// <summary>
        /// Nothing hits a character from beyond the least search distance it can have, for it wouldn't answer, but the pack leader's leap,
        /// which Yura allowed: the bake lets any leap at the farthest through.
        /// </summary>
        [Test]
        public void ShippedEnemies_OnlyThePackLeaderReachesPastTheLeastSearchDistance()
        {
            using var subscene = new SimulationSubscene();
            float least = subscene.Find<SimConfigAuthoring>().MinSearchRadius;

            var far = subscene.Catalog.Assets.OfType<EnemyAsset>().SelectMany(enemy => enemy.Skills.Append(enemy.BasicAttack), (enemy, skill) => (Enemy: enemy, Skill: skill!))
                .Where(use => use.Skill != null && use.Skill.Target != SkillTarget.Self && use.Skill.Range > least);

            Assert.That(far.Select(use => (use.Enemy.name, use.Skill.name)), Is.EqualTo(new[] { ("pack_leader", "leader_leap") }));
        }

        [Test]
        public void Enhancement_ChancesClampedToTheTable()
        {
            _authoring.EnhanceSuccessChancePermille = new[] { 2000, -5, 500 };
            Assert.That(ChancesOf(_authoring.CreateEnhancementRules()), Is.EqualTo(new[] { 1000, 0, 500 }));

            _authoring.EnhanceSuccessChancePermille = new int[100];
            Assert.That(ChancesOf(_authoring.CreateEnhancementRules()).Length, Is.EqualTo(new EnhancementRules().SuccessChancePermille.Capacity));
        }

        [Test]
        public void Defaults_Economy()
        {
            var economy = _authoring.CreateEconomyRules();
            Assert.That(economy.StartingGold, Is.EqualTo(0));
            Assert.That(economy.HireCost, Is.EqualTo(1000));
            Assert.That(economy.FreeHires, Is.EqualTo(1));
            Assert.That(economy.SellPricePercent, Is.EqualTo(25));
            Assert.That(economy.CrystalValue, Is.EqualTo(500));
            Assert.That(economy.BuybackCapacity, Is.EqualTo(10));
            Assert.That(economy.CrystalItemId.IsNone, Is.True, "no crystal asset assigned");
        }

        [Test]
        public void Economy_CrystalAssetBecomesId()
        {
            var crystal = ScriptableObject.CreateInstance<ItemAsset>();
            crystal.name = "crystal";
            _authoring.Crystal = crystal;
            try
            {
                Assert.That(_authoring.CreateEconomyRules().CrystalItemId, Is.EqualTo(new ContentId("crystal")));
            }
            finally
            {
                Object.DestroyImmediate(crystal);
            }
        }

        [Test]
        public void StartLocation_AssetBecomesId_NoneByDefault()
        {
            Assert.That(_authoring.CreateStartLocation().LocationId.IsNone, Is.True);
            var location = ScriptableObject.CreateInstance<LocationAsset>();
            location.name = "outpost";
            _authoring.StartLocation = location;
            try
            {
                Assert.That(_authoring.CreateStartLocation().LocationId, Is.EqualTo(new ContentId("outpost")));
            }
            finally
            {
                Object.DestroyImmediate(location);
            }
        }

        /// <summary>A game can't begin in the hub, where no group is sent, in a boss's den, which asks for a key, or in a place the content doesn't have.</summary>
        [Test]
        public void StartLocation_HubDenOrOutsideTheCatalog_Refused()
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            var location = ScriptableObject.CreateInstance<LocationAsset>();
            var key = ScriptableObject.CreateInstance<ItemAsset>();
            location.name = "outpost";
            try
            {
                Assert.That(() => _authoring.CheckStartLocation(catalog), Throws.Nothing, "none");

                _authoring.StartLocation = location;
                Assert.That(() => _authoring.CheckStartLocation(catalog), Throws.ArgumentException.With.Message.Contains("'outpost'"), "not in the catalog");

                catalog.Assets.Add(location);
                Assert.That(() => _authoring.CheckStartLocation(catalog), Throws.Nothing);

                location.IsHub = true;
                Assert.That(() => _authoring.CheckStartLocation(catalog), Throws.ArgumentException.With.Message.Contains("'outpost'"), "the hub");

                location.IsHub = false;
                location.KeyItem = key;
                Assert.That(() => _authoring.CheckStartLocation(catalog), Throws.ArgumentException.With.Message.Contains("'outpost'"), "a boss's den");
            }
            finally
            {
                Object.DestroyImmediate(key);
                Object.DestroyImmediate(location);
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ShippedConfig_BeginsInTheOutpost()
        {
            using var subscene = new SimulationSubscene();
            var config = subscene.Find<SimConfigAuthoring>();

            Assert.That(config.CreateStartLocation().LocationId, Is.EqualTo(new ContentId("outpost")));
            Assert.That(() => config.CheckStartLocation(subscene.Catalog), Throws.Nothing);
        }

        [Test]
        public void PhysicsStep_HasNoGravity()
        {
            var step = _authoring.CreatePhysicsStep();
            Assert.That(step.Gravity, Is.EqualTo(float3.zero));
            Assert.That(step.SimulationType, Is.EqualTo(SimulationType.UnityPhysics));
        }

        /// <summary>The config carries the seed SimRandom starts from (the hires' looks are rolled from it), 0 read as 1.</summary>
        [TestCase(0u, 1u)]
        [TestCase(42u, 42u)]
        public void SimConfig_CarriesTheRandomSeed(uint seed, uint expected)
        {
            _authoring.RandomSeed = seed;

            Assert.That(_authoring.CreateSimConfig().RandomSeed, Is.EqualTo(expected));
        }

        private int[] ChancesOf(EnhancementRules rules)
        {
            var chances = new int[rules.SuccessChancePermille.Length];
            for (int level = 0; level < chances.Length; level++)
            {
                chances[level] = rules.SuccessChancePermille[level];
            }

            return chances;
        }
    }
}
