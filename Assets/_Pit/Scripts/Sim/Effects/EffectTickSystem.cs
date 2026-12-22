using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Advances the active effects of living units: once per second an effect with damage over time requests its damage
    /// per second scaled by the effect's power (EffectRules.ScaleByPower), credited to the effect's source only while
    /// that source is a living unit in the ticking unit's location (otherwise the hit has no source, so its kill
    /// credits nobody); ActiveEffect.Source itself never changes, so a source that comes back is credited again. An
    /// effect that runs out is removed together with its stat modifiers; an endless one (ActiveEffect.Endless, a toggle's) is
    /// never counted down. Runs on the main thread so the damage requests exist for ApplyDamageSystem later in the same tick.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillImpactSystem))]
    public partial struct EffectTickSystem : ISystem
    {
        private EntityArchetype _damageArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // A damage request is created with its archetype: one structural change instead of two.
            Span<ComponentType> request = stackalloc ComponentType[] { ComponentType.ReadWrite<DamageRequest>() };
            _damageArchetype = state.EntityManager.CreateArchetype(request);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<EffectRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer and enable-bit writes; the previous tick's stat recalculation job must be done.
            state.CompleteDependency();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var rules = SystemAPI.GetSingleton<EffectRules>();
            bool isSecondTick = rules.IsSecondTick(tick, SystemAPI.GetSingleton<SimConfig>().TicksPerSecond);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (effects, modifiers, unit) in SystemAPI.Query<DynamicBuffer<ActiveEffect>, DynamicBuffer<StatModifier>>()
                         .WithDisabled<Dead>()
                         .WithPresent<StatsDirty>()
                         .WithEntityAccess())
            {
                if (TickEffects(unit, effects, modifiers, content, rules, isSecondTick, living, ref commands))
                {
                    SystemAPI.SetComponentEnabled<StatsDirty>(unit, true);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Ticks every effect of one unit in order; returns true when one ran out.</summary>
        private bool TickEffects(Entity unit, DynamicBuffer<ActiveEffect> effects, DynamicBuffer<StatModifier> modifiers, BlobAssetReference<ContentBlob> content, in EffectRules rules, bool isSecondTick, in LivingUnits living, ref EntityCommandBuffer commands)
        {
            bool expired = false;
            int i = 0;
            while (i < effects.Length)
            {
                var effect = effects[i];
                int damagePerSecond = isSecondTick ? rules.ScaleByPower(DamagePerSecond(content, effect.EffectId), effect.PowerPercent) : 0;
                if (damagePerSecond > 0)
                {
                    var request = commands.CreateEntity(_damageArchetype);
                    var source = CreditedSource(unit, effect.Source, living);
                    commands.SetComponent(request, new DamageRequest { Target = unit, Source = source, Amount = damagePerSecond, EffectId = effect.EffectId });
                }

                if (effect.RemainingTicks == ActiveEffect.Endless)
                {
                    i++;
                    continue;
                }

                effect.RemainingTicks--;
                if (effect.RemainingTicks > 0)
                {
                    effects[i] = effect;
                    i++;
                    continue;
                }

                effects.RemoveAt(i);
                new StatModifierEditor(modifiers).RemoveModifiersOf(effect.EffectId);
                expired = true;
            }

            return expired;
        }

        /// <summary>
        /// The effect's source when it is a living unit in the unit's location (LivingUnits), else Entity.Null: a source
        /// that died, is in the hub, is in another location or was destroyed gets no credit.
        /// </summary>
        private Entity CreditedSource(Entity unit, Entity source, in LivingUnits living)
        {
            return living.IsAliveInLocationOf(source, unit) ? source : Entity.Null;
        }

        /// <summary>0 for an effect missing from content (e.g. removed since a save), so it still runs out.</summary>
        private int DamagePerSecond(BlobAssetReference<ContentBlob> content, ContentId effectId)
        {
            int index = content.Value.FindEffect(effectId);
            return index < 0 ? 0 : content.Value.Effects[index].DamagePerSecond;
        }
    }
}
