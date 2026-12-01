using Pit.Sim.Core;
using Unity.Entities;
using Unity.Scenes;

namespace Pit.App
{
    /// <summary>
    /// Keeps the fixed simulation step at 1 / SimConfig.TicksPerSecond once the config is loaded, including after the
    /// config subscene is rebaked. Lives in Pit.App so test worlds, which drive ticks themselves, never pick it up.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    [UpdateAfter(typeof(SceneSystemGroup))]
    public sealed partial class SimTimestepSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<SimConfig>();
        }

        protected override void OnUpdate()
        {
            float timestep = 1f / SystemAPI.GetSingleton<SimConfig>().TicksPerSecond;
            var fixedStep = World.GetExistingSystemManaged<FixedStepSimulationSystemGroup>();
            if (fixedStep.Timestep != timestep)
            {
                fixedStep.Timestep = timestep;
            }
        }
    }
}
