using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Setup;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>Config values from the plan's Global Constraints, shared by all tests.</summary>
    public sealed class TestConfig : ISimSettings
    {
        public int StashCapacity { get; set; } = 1000;

        public SimConfig CreateSimConfig()
        {
            return new SimConfig
            {
                TicksPerSecond = 10,
                RandomSeed = 1,
                GroundItemDespawnTicks = 600,
                InventorySlotCount = 20,
                StashCapacity = StashCapacity,
                SkillBarSlotCount = 30,
                CharacterLimit = 100,
                StartingActiveCharacterLimit = 4,
                LootSafeRadius = 5f,
                PickupRadius = 0.3f,
                LootScatter = 0.3f,
                LocationSpacing = 1000f,
                FreezeDelayTicks = 0,
                DefaultHealThresholdPercent = 50,
                DefaultManaThresholdPercent = 30,
                MaxActiveQuests = 5,
                RejoinDelayTicks = 0,
                RiseTicks = 10,
                BossRunLootTicks = 300,
                BossRunWipeTicks = 30,
                HandOverDistance = 2f,
                TalkRange = 1.5f,
                PassageRange = 1f,
            };
        }

        public StatRules CreateStatRules()
        {
            // The base stats and the level count as in the game; the test classes' base stats are all neutral (TestContent).
            return new StatRules
            {
                MinSpeedPercent = 10,
                LevelBonusPercent = 1,
                NeutralBaseStat = 30,
                StrengthAttackPermille = 30,
                StrengthCritPowerPermille = 10,
                DexterityMoveSpeedPermille = 5,
                DexterityAttackSpeedPermille = 10,
                DexterityCritChancePermille = 10,
                VitalityMaxHpPermille = 30,
                IntelligenceMagicAttackPermille = 30,
                IntelligenceCritPowerPermille = 10,
                WisdomCastSpeedPermille = 10,
                WisdomCritChancePermille = 10,
                WillpowerMaxManaPermille = 10,
                DualWieldWeakerPercent = 20,
                DualWieldAttackPercent = 125,
                DualWieldSpeedPercent = 80,
                // The game caps it lower; here a chance of 1000 always blocks.
                MaxBlockChance = StatRules.MaxCritChance,
            };
        }

        public LevelingRules CreateLevelingRules()
        {
            return new LevelingRules { XpBase = 50 };
        }

        public MovementRules CreateMovementRules()
        {
            return new MovementRules
            {
                BaseMoveSpeed = 2.5f,
                RepathIntervalTicks = 5,
                WaypointReachDistance = 0.1f,
                RetargetDistance = 0.5f,
                YieldDistance = 0.1f,
                SensorMargin = 1f,
                FormationGap = 0.2f,
                MaxSearchNodes = 8000,
                StuckDistance = 0.05f,
                PushSpeed = 8f,
                ChargeStopDistance = 0.4f,
            };
        }

        public EffectRules CreateEffectRules()
        {
            return new EffectRules { HalfChanceResist = 100 };
        }

        public DecisionRules CreateDecisionRules()
        {
            // A search distance beyond any test map keeps every existing test's targets; tests of the radius set their own.
            // Its minimum is below the game's, so those tests can set 3. The auto-attack radius, the regroup and follow distances, the retaliation time, the healing of an enemy led out, the shares of a
            // chase, the shortest reach a stand is looked for, what those searches may cost and the two retry times are the game's.
            return new DecisionRules
            {
                ReturnHomeDistance = 0.2f,
                RetaliationTicks = 50,
                LedOutHealPercent = 20,
                DetourPercent = 25,
                ChaseRoomPercent = 25,
                BlockedStepPercent = 25,
                MinStandRange = 1.5f,
                StandSearchCells = 600,
                StandCellsPerTick = 1600,
                DefaultSearchRadius = 1000f,
                MinSearchRadius = 3f,
                MaxSearchRadius = 1000f,
                AutoAttackRadius = 5f,
                RegroupDistance = 4f,
                RegroupStopDistance = 2f,
                FollowDistance = 2f,
                FollowStopDistance = 1f,
                UnreachableRetryTicks = 100,
                HeldUpRetryTicks = 60,
            };
        }

        public CombatRules CreateCombatRules()
        {
            return new CombatRules { MinDamage = 100, DefenseUnit = 100, DamageSpreadPercent = 0, DualWieldHitIntervalTicks = 3, CounterDelayTicks = 4 };
        }

        /// <summary>The game's step; the shares are 0 (CreateStatRules), so nothing regenerates unless a test sets them.</summary>
        public RegenRules CreateRegenRules()
        {
            return new RegenRules { IntervalTicks = 50, ToggleWakePercent = 30 };
        }

        /// <summary>The plan's chance table: +0…+4 safe, then 60%, 40%, 10% per two levels.</summary>
        public EnhancementRules CreateEnhancementRules()
        {
            var rules = new EnhancementRules();
            foreach (var chance in new[] { 1000, 1000, 1000, 1000, 600, 600, 400, 400, 100, 100 })
            {
                rules.SuccessChancePermille.Add(chance);
            }

            return rules;
        }

        /// <summary>The plan's economy, except that hiring is free so tests hire freely and assert exact gold.</summary>
        public EconomyRules CreateEconomyRules()
        {
            return new EconomyRules
            {
                StartingGold = 0,
                HireCost = 0,
                FreeHires = 1,
                SellPricePercent = 25,
                CrystalItemId = new ContentId("crystal"),
                CrystalValue = 500,
                BuybackCapacity = 10,
            };
        }
    }
}
