using System;
using Pit.Sim.Core;
using Pit.Sim.Effects;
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
    /// kept for the next step, and dropped at the maximum. Regained whole points of health emit a HealEvent, and of mana a
    /// ManaEvent, marked IsRegeneration. It writes only what changes and does no work on the other ticks.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(EffectTickSystem))]
    public partial struct RegenerationSystem : ISystem
    {
        private EntityArchetype _healEventArchetype;
        private EntityArchetype _manaEventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // An event entity is created with its whole archetype: one structural change instead of three.
            // The event in the first slot, the SimEvent tag in the second.
            Span<ComponentType> eventTypes = stackalloc ComponentType[2];
            eventTypes[1] = ComponentType.ReadWrite<SimEvent>();
            eventTypes[0] = ComponentType.ReadWrite<HealEvent>();
            _healEventArchetype = state.EntityManager.CreateArchetype(eventTypes);
            eventTypes[0] = ComponentType.ReadWrite<ManaEvent>();
            _manaEventArchetype = state.EntityManager.CreateArchetype(eventTypes);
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
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            // Read-only here and set below: a RefRW would mark every chunk as changed, also when nothing is regained.
            foreach (var (health, healthRegen, mana, finalStats, character) in SystemAPI.Query<RefRO<Health>, RefRO<HealthRegen>, RefRO<Mana>, RefRO<FinalStats>>()
                         .WithAll<LocalTransform>()
                         .WithDisabled<Dead>()
                         .WithEntityAccess())
            {
                var stats = finalStats.ValueRO.Value;
                // A copy: the RefRO reads the component in place, so the write below would change it too.
                var oldMana = mana.ValueRO;
                var newMana = rules.Change(oldMana, stats.ManaRegen, stats.MaxMana);
                if (newMana.Current != oldMana.Current || newMana.Fraction != oldMana.Fraction)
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

                if (newHealth != current)
                {
                    SystemAPI.SetComponent(character, new Health { Current = newHealth });
                }

                int regainedMana = newMana.Current - oldMana.Current;
                int regainedHealth = newHealth - current;
                if (regainedMana <= 0 && regainedHealth <= 0)
                {
                    continue;
                }

                var place = new EventPlace(character, state.EntityManager, transforms);
                if (regainedMana > 0)
                {
                    var manaEvent = commands.CreateEntity(_manaEventArchetype);
                    commands.SetComponent(manaEvent, new ManaEvent
                    {
                        Target = character,
                        Amount = regainedMana,
                        IsRegeneration = true,
                        LocationIndex = place.LocationIndex,
                        Position = place.Position,
                    });
                }

                if (regainedHealth > 0)
                {
                    var healEvent = commands.CreateEntity(_healEventArchetype);
                    commands.SetComponent(healEvent, new HealEvent
                    {
                        Target = character,
                        Amount = regainedHealth,
                        IsRegeneration = true,
                        LocationIndex = place.LocationIndex,
                        Position = place.Position,
                    });
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
