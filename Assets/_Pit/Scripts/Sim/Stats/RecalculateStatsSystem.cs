using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>
    /// Rebuilds FinalStats for entities with enabled StatsDirty, a character's from its level, base stats and weapons too, and
    /// keeps Health and Mana within the new maximums.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(ApplyEffectSystem))]
    public partial struct RecalculateStatsSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<StatRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var rules = SystemAPI.GetSingleton<StatRules>();
            var maximums = new Maximums
            {
                Healths = SystemAPI.GetComponentLookup<Health>(),
                Manas = SystemAPI.GetComponentLookup<Mana>(),
            };
            state.Dependency = new RecalculateJob { Rules = rules, Maximums = maximums }.ScheduleParallel(state.Dependency);
            state.Dependency = new RecalculateCharacterJob { Rules = rules, Maximums = maximums }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        [WithNone(typeof(CharacterStats))]
        private partial struct RecalculateJob : IJobEntity
        {
            public StatRules Rules;
            public Maximums Maximums;

            private void Execute(Entity entity, in BaseStats baseStats, ref FinalStats finalStats, in DynamicBuffer<StatModifier> modifiers, EnabledRefRW<StatsDirty> dirty)
            {
                finalStats.Value = Rules.CalculateFinalStats(baseStats.Value, modifiers);
                Maximums.Keep(entity, finalStats.Value);
                dirty.ValueRW = false;
            }
        }

        [BurstCompile]
        private partial struct RecalculateCharacterJob : IJobEntity
        {
            public StatRules Rules;
            public Maximums Maximums;

            private void Execute(Entity entity, in Character character, in BaseStats baseStats, in CharacterStats characterStats, in HeldWeapons weapons, ref FinalStats finalStats, in DynamicBuffer<StatModifier> modifiers, EnabledRefRW<StatsDirty> dirty)
            {
                finalStats.Value = Rules.CalculateFinalStats(baseStats.Value, characterStats.Value, weapons, character.Level, modifiers);
                Maximums.Keep(entity, finalStats.Value);
                dirty.ValueRW = false;
            }
        }

        private struct Maximums
        {
            // Each entity writes only its own Health and Mana.
            [NativeDisableParallelForRestriction]
            public ComponentLookup<Health> Healths;

            [NativeDisableParallelForRestriction]
            public ComponentLookup<Mana> Manas;

            public void Keep(Entity entity, in StatBlock stats)
            {
                if (Healths.HasComponent(entity) && Healths[entity].Current > stats.MaxHp)
                {
                    Healths[entity] = new Health { Current = stats.MaxHp };
                }

                int maxMana = stats.MaxMana;
                // Full mana has no fraction, also when the maximum drops to exactly what is left.
                if (Manas.TryGetComponent(entity, out var mana) && (mana.Current > maxMana || (mana.Current == maxMana && mana.Fraction > 0)))
                {
                    Manas[entity] = new Mana { Current = maxMana };
                }
            }
        }
    }
}
