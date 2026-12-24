using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Progression;
using Pit.Sim.Stats;

namespace Pit.Sim.Setup
{
    /// <summary>
    /// A source of the simulation config and every rules singleton: the shipped SimConfigAuthoring, or the tests' own
    /// config. A world built from it runs with exactly these values.
    /// </summary>
    public interface ISimSettings
    {
        SimConfig CreateSimConfig();

        StatRules CreateStatRules();

        LevelingRules CreateLevelingRules();

        MovementRules CreateMovementRules();

        CombatRules CreateCombatRules();

        RegenRules CreateRegenRules();

        EffectRules CreateEffectRules();

        DecisionRules CreateDecisionRules();

        EconomyRules CreateEconomyRules();

        EnhancementRules CreateEnhancementRules();
    }
}
