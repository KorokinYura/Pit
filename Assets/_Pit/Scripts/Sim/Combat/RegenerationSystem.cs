using System;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Gives every living character in a location its health and mana regeneration (FinalStats), once every
    /// RegenRules.IntervalTicks, in combat too; an enemy has no Mana and doesn't regenerate. The part of a point that is left is
    /// kept for the next step, and dropped at the maximum. Regained whole points of health emit a HealEvent marked
    /// IsRegeneration. It writes only what changes and does no work on the other ticks.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(EffectTickSystem))]
    public partial struct RegenerationSystem : ISystem
    {
        private EntityArchetype _healEventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // An event entity is created with its whole archetype: one structural change instead of three.
            Span<ComponentType> healEvent = stackalloc ComponentType[] { ComponentType.ReadWrite<HealEvent>(), ComponentType.ReadWrite<SimEvent>() };
            _healEventArchetype = state.EntityManager.CreateArchetype(healEvent);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<RegenRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var rules = SystemAPI.GetSingleton<RegenRules>();
            if (!rules.IsRegenTick(SystemAPI.GetSingleton<SimClock>().Tick))
            {
                return;
            }

            // Main-thread writes of Health and Mana, which the stat recalculation job writes too.
            state.CompleteDependency();
            var commands = new EntityCommandBuffer(Allocator.Temp);

            // Read-only here and set below: a RefRW would mark every chunk as changed, also when nothing is regained.
            foreach (var (health, healthRegen, mana, finalStats, transform, character) in SystemAPI.Query<RefRO<Health>, RefRO<HealthRegen>, RefRO<Mana>, RefRO<FinalStats>, RefRO<LocalTransform>>()
                         .WithDisabled<Dead>()
                         .WithEntityAccess())
            {
                var stats = finalStats.ValueRO.Value;
                var newMana = rules.Change(mana.ValueRO, stats.ManaRegen, stats.MaxMana);
                if (newMana.Current != mana.ValueRO.Current || newMana.Fraction != mana.ValueRO.Fraction)
                {
                    SystemAPI.SetComponent(character, newMana);
                }

                int current = health.ValueRO.Current;
                // Health above its maximum is left as it is.
                var (newHealth, fraction) = rules.Change(current, healthRegen.ValueRO.Fraction, stats.HpRegen, math.max(current, stats.MaxHp));
                if (fraction != healthRegen.ValueRO.Fraction)
                {
                    SystemAPI.SetComponent(character, new HealthRegen { Fraction = fraction });
                }

                if (newHealth == current)
                {
                    continue;
                }

                SystemAPI.SetComponent(character, new Health { Current = newHealth });
                var healEvent = commands.CreateEntity(_healEventArchetype);
                commands.SetComponent(healEvent, new HealEvent
                {
                    Target = character,
                    Amount = newHealth - current,
                    IsRegeneration = true,
                    LocationIndex = state.EntityManager.GetSharedComponent<LocationId>(character).Index,
                    Position = transform.ValueRO.Position.xy,
                });
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
