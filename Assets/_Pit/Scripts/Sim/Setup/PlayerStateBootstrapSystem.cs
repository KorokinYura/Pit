using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Discovery;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Setup
{
    /// <summary>
    /// Creates the player's shared state once: the shared stash with an empty, growing inventory and its capacity from
    /// SimConfig (not saved), the empty buyback list, the shop deals' answers and the last talk (never saved), the empty
    /// quest log, the empty list of learned recipes, the empty lists of what was discovered and the active character limit
    /// from SimConfig.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LocationBootstrapSystem))]
    [UpdateBefore(typeof(HireCharacterSystem))]
    public partial struct PlayerStateBootstrapSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SimConfig>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (SystemAPI.HasSingleton<SharedStash>())
            {
                return;
            }

            var config = SystemAPI.GetSingleton<SimConfig>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var stash = commands.CreateEntity();
            commands.AddComponent(stash, new SharedStash { Capacity = config.StashCapacity });
            commands.AddBuffer<InventorySlot>(stash);
            var buyback = commands.CreateEntity();
            commands.AddComponent<BuybackList>(buyback);
            commands.AddBuffer<BuybackEntry>(buyback);
            commands.AddComponent<ShopDealAnswers>(commands.CreateEntity());
            commands.AddComponent<LastTalk>(commands.CreateEntity());
            var questLog = commands.CreateEntity();
            commands.AddComponent<QuestLog>(questLog);
            commands.AddBuffer<ActiveQuest>(questLog);
            commands.AddBuffer<CompletedQuest>(questLog);
            var learnedRecipes = commands.CreateEntity();
            commands.AddComponent<LearnedRecipes>(learnedRecipes);
            commands.AddBuffer<LearnedRecipe>(learnedRecipes);
            var discoveries = commands.CreateEntity();
            commands.AddComponent<Discoveries>(discoveries);
            commands.AddBuffer<MetEnemy>(discoveries);
            commands.AddBuffer<FoundDrop>(discoveries);
            commands.AddBuffer<FoundItem>(discoveries);
            var limit = commands.CreateEntity();
            commands.AddComponent(limit, new ActiveCharacterLimit { Value = config.StartingActiveCharacterLimit });
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
