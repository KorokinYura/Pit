using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>Hires characters of known classes into the pool, with level 1 stats from the class (see CharacterFactory).</summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LocationBootstrapSystem))]
    public partial struct HireCharacterSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<HireCharacterRequest>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<LevelingRules>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<SimConfig>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var leveling = SystemAPI.GetSingleton<LevelingRules>();
            var config = SystemAPI.GetSingleton<SimConfig>();
            var ids = SystemAPI.GetSingletonRW<PersistentIdAllocator>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var characters = new CharacterFactory(commands);

            foreach (var (request, requestEntity) in SystemAPI.Query<RefRO<HireCharacterRequest>>().WithEntityAccess())
            {
                commands.DestroyEntity(requestEntity);
                int classIndex = content.Value.FindClass(request.ValueRO.ClassId);
                if (classIndex < 0)
                {
                    rejections.Reject("Unknown character class.");
                    continue;
                }

                ref var characterClass = ref content.Value.Classes[classIndex];
                var stats = leveling.CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, 1);
                characters.Create(ids.ValueRW.Allocate(), request.ValueRO.Name, ref characterClass, stats, config);
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
