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
    /// Advances the active effects of living units: once per its interval (EffectRules.IsHitTick) an effect with damage over
    /// time requests a hit's damage scaled by the effect's power (EffectRules.ScaleByPower), credited to the effect's source only while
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
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (effects, modifiers, unit) in SystemAPI.Query<DynamicBuffer<ActiveEffect>, DynamicBuffer<StatModifier>>()
                         .WithDisabled<Dead>()
                         .WithPresent<StatsDirty>()
                         .WithEntityAccess())
            {
                if (TickEffects(unit, effects, modifiers, content, rules, tick, living, ref commands))
                {
                    SystemAPI.SetComponentEnabled<StatsDirty>(unit, true);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Ticks every effect of one unit in order; returns true when one ran out.</summary>
        private bool TickEffects(Entity unit, DynamicBuffer<ActiveEffect> effects, DynamicBuffer<StatModifier> modifiers, BlobAssetReference<ContentBlob> content, in EffectRules rules, uint tick, in LivingUnits living, ref EntityCommandBuffer commands)
        {
            bool expired = false;
            int i = 0;
            while (i < effects.Length)
            {
                var effect = effects[i];
                int damage = DamageOn(tick, effect, content, rules);
                if (damage > 0)
                {
                    var request = commands.CreateEntity(_damageArchetype);
                    var source = living.CreditedSource(effect.Source, unit);
                    commands.SetComponent(request, new DamageRequest { Target = unit, Source = source, Amount = damage, EffectId = effect.EffectId });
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
        /// What the effect takes on this tick: 0 between its hits, for an effect without damage over time and for one missing
        /// from content (e.g. removed since a save), so it still runs out.
        /// </summary>
        private int DamageOn(uint tick, in ActiveEffect effect, BlobAssetReference<ContentBlob> content, in EffectRules rules)
        {
            int index = content.Value.FindEffect(effect.EffectId);
            if (index < 0)
            {
                return 0;
            }

            ref var entry = ref content.Value.Effects[index];
            bool isHit = entry.DamagePerHit > 0 && rules.IsHitTick(tick, entry.HitIntervalTicks);
            return isHit ? rules.ScaleByPower(entry.DamagePerHit, effect.PowerPercent) : 0;
        }
    }
}
