using Unity.Entities;
using Unity.Physics.Systems;

namespace Pit.Sim.Core
{
    /// <summary>Clock, bootstraps, roster and group commands, manual orders, item, shop, skill and quest commands.</summary>
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup), OrderFirst = true)]
    public partial class SimCommandGroup : ComponentSystemGroup
    {
    }

    /// <summary>Enemy spawning and intents from AI and manual orders.</summary>
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(SimCommandGroup))]
    public partial class SimInputGroup : ComponentSystemGroup
    {
    }

    /// <summary>Movement velocities, skill execution, effect ticks, loot pickup. Runs before the physics step.</summary>
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(SimInputGroup))]
    [UpdateBefore(typeof(PhysicsSystemGroup))]
    public partial class SimActionGroup : ComponentSystemGroup
    {
    }

    /// <summary>Applying effects, stat recalculation, damage, death. Runs after the physics step.</summary>
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(SimActionGroup))]
    [UpdateAfter(typeof(PhysicsSystemGroup))]
    public partial class SimResolveGroup : ComponentSystemGroup
    {
    }

    /// <summary>Rewards, loot drops, despawn, death outcomes, level-ups.</summary>
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(SimResolveGroup))]
    public partial class SimRewardGroup : ComponentSystemGroup
    {
    }
}
