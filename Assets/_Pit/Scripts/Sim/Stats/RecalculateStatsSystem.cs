using Pit.Sim.Core;
using Pit.Sim.Effects;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>Rebuilds FinalStats for entities with enabled StatsDirty and keeps Health within the new MaxHp.</summary>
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
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        private partial struct RecalculateJob : IJobEntity
        {
            public StatRules Rules;

            // Each entity writes only its own Health.
            [NativeDisableParallelForRestriction]
            public ComponentLookup<Health> Healths;

            private void Execute(Entity entity, in BaseStats baseStats, ref FinalStats finalStats, in DynamicBuffer<StatModifier> modifiers, EnabledRefRW<StatsDirty> dirty)
            {
                finalStats.Value = Rules.CalculateFinalStats(baseStats.Value, modifiers);

                if (Healths.HasComponent(entity) && Healths[entity].Current > finalStats.Value.MaxHp)
                {
                    Healths[entity] = new Health { Current = finalStats.Value.MaxHp };
                }

                dirty.ValueRW = false;
            }
        }
    }
}
