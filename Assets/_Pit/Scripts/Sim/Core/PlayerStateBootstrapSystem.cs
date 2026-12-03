using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>
    /// Creates the player's shared state once: the shared stash with an empty, growing inventory, the empty buyback list
    /// and the empty quest log.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LocationBootstrapSystem))]
    [UpdateBefore(typeof(HireCharacterSystem))]
    public partial struct PlayerStateBootstrapSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (SystemAPI.HasSingleton<SharedStash>())
            {
                return;
            }

            var commands = new EntityCommandBuffer(Allocator.Temp);
            var stash = commands.CreateEntity();
            commands.AddComponent<SharedStash>(stash);
            commands.AddBuffer<InventorySlot>(stash);
            var buyback = commands.CreateEntity();
            commands.AddComponent<BuybackList>(buyback);
            commands.AddBuffer<BuybackEntry>(buyback);
            var questLog = commands.CreateEntity();
            commands.AddComponent<QuestLog>(questLog);
            commands.AddBuffer<ActiveQuest>(questLog);
            commands.AddBuffer<CompletedQuest>(questLog);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
