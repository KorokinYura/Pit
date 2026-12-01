using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;

namespace Pit.Authoring
{
    /// <summary>
    /// Every simulation setting and balance value in one place. Baking puts the config, the rules singletons, physics
    /// settings and the starting clock, id allocator and random state on one entity. Defaults are the plan's values.
    /// </summary>
    public sealed class SimConfigAuthoring : MonoBehaviour
    {
        [Header("Simulation")]
        [Min(1)]
        public int TicksPerSecond = 10;
        [Tooltip("Seed of the simulation random; 0 is not a valid seed and is treated as 1.")]
        public uint RandomSeed = 1;
        [Min(1f)]
        public float LocationSpacing = 1000f;

        [Header("Roster and items")]
        [Min(1)]
        public int InventorySlotCount = 20;
        [Min(1)]
        public int SkillBarSlotCount = 8;
        [Min(1)]
        public int MaxActiveCharacters = 4;

        [Header("Loot")]
        [Min(1)]
        public int GroundItemDespawnTicks = 600;
        [Min(0f)]
        public float LootSafeRadius = 5f;
        [Min(0f)]
        public float PickupRadius = 0.3f;
        [Min(0f)]
        public float LootScatter = 0.3f;

        [Header("Stats and combat")]
        [Min(1)]
        public int MinSpeedPercent = 10;
        [Min(0)]
        public int MinDamage = 1;
        [Min(1)]
        public int HalfChanceResist = 100;
        [Min(1)]
        public int XpBase = 50;

        [Header("Movement")]
        [Min(0f)]
        public float BaseMoveSpeed = 2.5f;
        [Min(1)]
        public int RepathIntervalTicks = 5;
        [Min(0.001f)]
        public float WaypointReachDistance = 0.1f;
        [Min(0f)]
        public float RetargetDistance = 0.5f;
        [Min(0f)]
        public float YieldDistance = 0.1f;

        [Header("AI")]
        [Min(0f)]
        public float ReturnHomeDistance = 0.2f;

        public SimConfig CreateSimConfig()
        {
            return new SimConfig
            {
                TicksPerSecond = TicksPerSecond,
                GroundItemDespawnTicks = GroundItemDespawnTicks,
                InventorySlotCount = InventorySlotCount,
                SkillBarSlotCount = SkillBarSlotCount,
                MaxActiveCharacters = MaxActiveCharacters,
                LootSafeRadius = LootSafeRadius,
                PickupRadius = PickupRadius,
                LootScatter = LootScatter,
                LocationSpacing = LocationSpacing,
            };
        }

        public StatRules CreateStatRules()
        {
            return new StatRules { MinSpeedPercent = MinSpeedPercent };
        }

        public CombatRules CreateCombatRules()
        {
            return new CombatRules { MinDamage = MinDamage };
        }

        public EffectRules CreateEffectRules()
        {
            return new EffectRules { HalfChanceResist = HalfChanceResist };
        }

        public LevelingRules CreateLevelingRules()
        {
            return new LevelingRules { XpBase = XpBase };
        }

        public MovementRules CreateMovementRules()
        {
            return new MovementRules
            {
                BaseMoveSpeed = BaseMoveSpeed,
                RepathIntervalTicks = RepathIntervalTicks,
                WaypointReachDistance = WaypointReachDistance,
                RetargetDistance = RetargetDistance,
                YieldDistance = YieldDistance,
            };
        }

        public DecisionRules CreateDecisionRules()
        {
            return new DecisionRules { ReturnHomeDistance = ReturnHomeDistance };
        }

        public SimRandom CreateRandom()
        {
            return new SimRandom { Value = new Unity.Mathematics.Random(math.max(1u, RandomSeed)) };
        }

        /// <summary>Unity Physics on the ground plane: no gravity.</summary>
        public PhysicsStep CreatePhysicsStep()
        {
            var step = PhysicsStep.Default;
            step.Gravity = float3.zero;
            step.SimulationType = SimulationType.UnityPhysics;
            return step;
        }

        private sealed class Baker : Baker<SimConfigAuthoring>
        {
            public override void Bake(SimConfigAuthoring authoring)
            {
                var entity = GetEntity(TransformUsageFlags.None);
                AddComponent(entity, authoring.CreateSimConfig());
                AddComponent(entity, authoring.CreateStatRules());
                AddComponent(entity, authoring.CreateCombatRules());
                AddComponent(entity, authoring.CreateEffectRules());
                AddComponent(entity, authoring.CreateLevelingRules());
                AddComponent(entity, authoring.CreateMovementRules());
                AddComponent(entity, authoring.CreateDecisionRules());
                AddComponent(entity, authoring.CreatePhysicsStep());
                AddComponent(entity, authoring.CreateRandom());
                AddComponent(entity, new SimClock());
                AddComponent(entity, new PersistentIdAllocator { NextValue = 1 });
            }
        }
    }
}
