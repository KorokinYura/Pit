using System;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Gives every enemy led out of its territory (LedOut) its share of health back in every tick (DecisionRules.CalculateLedOutHeal), up to
    /// its maximum. After the tick's damage and deaths, so a blow that takes all it has kills it and the dead regain nothing. What it
    /// regained is shown in whole points as a regeneration's HealEvent, once a second and when it is full.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(DeathSystem))]
    public partial struct HealLedOutSystem : ISystem
    {
        private EntityQuery _ledOut;
        private EntityArchetype _healEventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            Span<ComponentType> eventTypes = stackalloc ComponentType[] { ComponentType.ReadWrite<HealEvent>(), ComponentType.ReadWrite<SimEvent>() };
            _healEventArchetype = state.EntityManager.CreateArchetype(eventTypes);
            _ledOut = SystemAPI.QueryBuilder().WithAll<LedOut, Health, FinalStats>().WithDisabled<Dead>().Build();
            state.RequireForUpdate(_ledOut);
            state.RequireForUpdate<DecisionRules>();
            state.RequireForUpdate<RegenRules>();
            state.RequireForUpdate<EffectRules>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<SimClock>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RequireForUpdate ignores enabled bits; most ticks nobody is led out. Asked before the wait for the jobs.
            if (_ledOut.IsEmpty)
            {
                return;
            }

            // RecalculateStatsSystem's job writes Health earlier in this tick.
            state.CompleteDependency();
            var rules = SystemAPI.GetSingleton<DecisionRules>();
            var regeneration = SystemAPI.GetSingleton<RegenRules>();
            int ticksPerSecond = SystemAPI.GetSingleton<SimConfig>().TicksPerSecond;
            bool isSecondTick = SystemAPI.GetSingleton<EffectRules>().IsSecondTick(SystemAPI.GetSingleton<SimClock>().Tick, ticksPerSecond);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (health, ledOut, finalStats, enemy) in SystemAPI.Query<RefRO<Health>, RefRO<LedOut>, RefRO<FinalStats>>()
                         .WithDisabled<Dead>()
                         .WithEntityAccess())
            {
                int maxHp = finalStats.ValueRO.Value.MaxHp;
                int current = health.ValueRO.Current;
                int healed = regeneration.Regain(current, rules.CalculateLedOutHeal(maxHp, ticksPerSecond), maxHp);
                if (healed == current)
                {
                    continue;
                }

                SystemAPI.SetComponent(enemy, new Health { Current = healed });
                int unshown = ledOut.ValueRO.Unshown + healed - current;
                int points = isSecondTick || healed >= maxHp ? regeneration.WholePointsGained(0, unshown) : 0;
                SystemAPI.SetComponent(enemy, new LedOut { Unshown = unshown - points });
                if (points <= 0)
                {
                    continue;
                }

                var place = new EventPlace(enemy, state.EntityManager, transforms);
                var healEvent = commands.CreateEntity(_healEventArchetype);
                commands.SetComponent(healEvent, new HealEvent
                {
                    Target = enemy,
                    Amount = points,
                    IsRegeneration = true,
                    LocationIndex = place.LocationIndex,
                    Position = place.Position,
                });
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
