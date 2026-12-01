using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Unity.Burst;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Turns experience into levels: while a character has enough experience for the next level it spends it and gains
    /// the level; then its base stats follow the class growth and its stats are marked dirty.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup))]
    [UpdateAfter(typeof(CharacterDeathSystem))]
    public partial struct LevelUpSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<LevelingRules>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var rules = SystemAPI.GetSingleton<LevelingRules>();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;

            foreach (var (character, baseStats, dirty) in SystemAPI.Query<RefRW<Character>, RefRW<BaseStats>, EnabledRefRW<StatsDirty>>()
                         .WithPresent<StatsDirty>()
                         .WithChangeFilter<Character>())
            {
                int level = character.ValueRO.Level;
                long xp = character.ValueRO.Xp;
                // A non-positive requirement (broken config) would never stop the loop.
                long needed;
                while ((needed = rules.CalculateXpToNextLevel(level)) > 0 && xp >= needed)
                {
                    xp -= needed;
                    level++;
                }

                int classIndex = content.Value.FindClass(character.ValueRO.ClassId);
                if (level == character.ValueRO.Level || classIndex < 0)
                {
                    continue;
                }

                character.ValueRW.Level = level;
                character.ValueRW.Xp = xp;
                ref var characterClass = ref content.Value.Classes[classIndex];
                baseStats.ValueRW.Value = rules.CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, level);
                dirty.ValueRW = true;
            }
        }
    }
}
