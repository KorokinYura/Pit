using Pit.Sim.Core;
using Pit.Sim.Effects;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>Rebuilds FinalStats for entities with enabled StatsDirty and keeps Health and Mana within the new maximums.</summary>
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
            state.Dependency = new RecalculateJob
            {
                Rules = SystemAPI.GetSingleton<StatRules>(),
                Healths = SystemAPI.GetComponentLookup<Health>(),
                Manas = SystemAPI.GetComponentLookup<Mana>(),
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        private partial struct RecalculateJob : IJobEntity
        {
            public StatRules Rules;

            // Each entity writes only its own Health and Mana.
            [NativeDisableParallelForRestriction]
            public ComponentLookup<Health> Healths;

            [NativeDisableParallelForRestriction]
            public ComponentLookup<Mana> Manas;

            private void Execute(Entity entity, in BaseStats baseStats, ref FinalStats finalStats, in DynamicBuffer<StatModifier> modifiers, EnabledRefRW<StatsDirty> dirty)
            {
                finalStats.Value = Rules.CalculateFinalStats(baseStats.Value, modifiers);

                if (Healths.HasComponent(entity) && Healths[entity].Current > finalStats.Value.MaxHp)
                {
                    Healths[entity] = new Health { Current = finalStats.Value.MaxHp };
                }

                int maxMana = finalStats.Value.MaxMana;
                // Full mana has no fraction, also when the maximum drops to exactly what is left.
                if (Manas.TryGetComponent(entity, out var mana) && (mana.Current > maxMana || (mana.Current == maxMana && mana.Fraction > 0)))
                {
                    Manas[entity] = new Mana { Current = maxMana };
                }

                dirty.ValueRW = false;
            }
        }
    }
}
