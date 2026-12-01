using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>Config values from the plan's Global Constraints, shared by all tests.</summary>
    public sealed class TestConfig
    {
        public SimConfig CreateSimConfig()
        {
            return new SimConfig
            {
                TicksPerSecond = 10,
                GroundItemDespawnTicks = 600,
                InventorySlotCount = 20,
                SkillBarSlotCount = 8,
                MaxActiveCharacters = 4,
                LootSafeRadius = 5f,
                PickupRadius = 0.3f,
                LootScatter = 0.3f,
                LocationSpacing = 1000f,
            };
        }

        public StatRules CreateStatRules()
        {
            return new StatRules { MinSpeedPercent = 10 };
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
            };
        }

        public EffectRules CreateEffectRules()
        {
            return new EffectRules { HalfChanceResist = 100 };
        }

        public DecisionRules CreateDecisionRules()
        {
            return new DecisionRules { ReturnHomeDistance = 0.2f };
        }

        public CombatRules CreateCombatRules()
        {
            return new CombatRules { MinDamage = 1 };
        }
    }
}
