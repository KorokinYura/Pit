using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Creates a level 1 character in the pool: stats from its class, empty inventory, and a skill bar with the
    /// class skills except the basic attack, looped, from slot 0.
    /// </summary>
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

                var character = commands.CreateEntity();
                commands.AddComponent(character, new PersistentId { Value = ids.ValueRW.Allocate() });
                commands.AddComponent(character, new CharacterName { Value = request.ValueRO.Name });
                commands.AddComponent(character, new Character { ClassId = characterClass.Id, Level = 1, Xp = 0 });
                commands.AddComponent(character, new BaseStats { Value = stats });
                commands.AddComponent(character, new FinalStats { Value = stats });
                commands.AddBuffer<StatModifier>(character);
                commands.AddComponent<StatsDirty>(character);
                commands.AddComponent(character, new Control { Mode = ControlMode.Auto });
                commands.AddComponent(character, new GroupMember { Group = Entity.Null });

                var inventory = commands.AddBuffer<InventorySlot>(character);
                inventory.Resize(config.InventorySlotCount, NativeArrayOptions.ClearMemory);

                var skillBar = commands.AddBuffer<SkillBarSlot>(character);
                skillBar.Resize(config.SkillBarSlotCount, NativeArrayOptions.ClearMemory);
                int slot = 0;
                for (int s = 0; s < characterClass.SkillIds.Length && slot < skillBar.Length; s++)
                {
                    var skillId = characterClass.SkillIds[s];
                    if (skillId == characterClass.BasicAttackSkillId)
                    {
                        continue;
                    }

                    skillBar[slot++] = new SkillBarSlot { SkillId = skillId, IsLooped = true };
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
