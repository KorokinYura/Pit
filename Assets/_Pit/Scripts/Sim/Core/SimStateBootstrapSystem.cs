using Pit.Sim.AI;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Core
{
    /// <summary>
    /// Creates the simulation's running state once per world, on one runtime entity: the clock from tick 0, the random
    /// source from SimConfig's seed (0 read as 1), the id counter from 1 and the empty budget of the searches for a stand. Not
    /// baked, so a re-stream of the Simulation subscene (which replaces the baked config entity) leaves them as they are.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup), OrderFirst = true)]
    [UpdateBefore(typeof(SimClockSystem))]
    public partial struct SimStateBootstrapSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SimConfig>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // The state is made once; a second clock would make HasSingleton throw.
            if (SystemAPI.HasSingleton<SimClock>())
            {
                return;
            }

            var commands = new EntityCommandBuffer(Allocator.Temp);
            var entity = commands.CreateEntity();
            commands.AddComponent(entity, new SimClock());
            commands.AddComponent(entity, new SimRandom { Value = new Random(math.max(1u, SystemAPI.GetSingleton<SimConfig>().RandomSeed)) });
            commands.AddComponent(entity, new PersistentIdAllocator { NextValue = 1 });
            commands.AddComponent(entity, new StandBudget());
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
