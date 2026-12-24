using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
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
    /// never counted down; a taunt that no longer holds (TauntRule) is removed at once in the same way, before it is counted
    /// down. With a unit's last stun its Stunned goes, so it acts again from the next tick on. Runs on the main thread so
    /// the damage requests exist for ApplyDamageSystem later in the same tick.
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
            var taunts = new TauntRule(living, SystemAPI.GetComponentLookup<Fallen>(true), SystemAPI.GetBufferLookup<ActiveEffect>(true), content);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (effects, modifiers, unit) in SystemAPI.Query<DynamicBuffer<ActiveEffect>, DynamicBuffer<StatModifier>>()
                         .WithDisabled<Dead>()
                         .WithPresent<StatsDirty>()
                         .WithEntityAccess())
            {
                if (TickEffects(unit, effects, modifiers, content, rules, tick, living, taunts, ref commands))
                {
                    SystemAPI.SetComponentEnabled<StatsDirty>(unit, true);
                    if (SystemAPI.IsComponentEnabled<Stunned>(unit) && !HoldsStun(effects, content))
                    {
                        SystemAPI.SetComponentEnabled<Stunned>(unit, false);
                    }
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Ticks every effect of one unit in order; returns true when one ran out or no longer holds.</summary>
        private bool TickEffects(Entity unit, DynamicBuffer<ActiveEffect> effects, DynamicBuffer<StatModifier> modifiers, BlobAssetReference<ContentBlob> content, in EffectRules rules, uint tick, in LivingUnits living, in TauntRule taunts, ref EntityCommandBuffer commands)
        {
            bool hasEnded = false;
            int i = 0;
            while (i < effects.Length)
            {
                var effect = effects[i];
                // Below 0 for an effect missing from content (e.g. removed since a save): it does nothing, but still runs out.
                int index = content.Value.FindEffect(effect.EffectId);
                if (index >= 0 && content.Value.Effects[index].IsTaunt && !taunts.Holds(effect, unit))
                {
                    Remove(i, effects, modifiers);
                    hasEnded = true;
                    continue;
                }

                int damage = index >= 0 ? DamageOn(tick, ref content.Value.Effects[index], effect.PowerPercent, rules) : 0;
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

                Remove(i, effects, modifiers);
                hasEnded = true;
            }

            return hasEnded;
        }

        private bool HoldsStun(DynamicBuffer<ActiveEffect> effects, BlobAssetReference<ContentBlob> content)
        {
            for (int i = 0; i < effects.Length; i++)
            {
                int index = content.Value.FindEffect(effects[i].EffectId);
                if (index >= 0 && content.Value.Effects[index].IsStun)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>What an effect takes on this tick at a strength; 0 between its hits and for one without damage over time.</summary>
        private int DamageOn(uint tick, ref EffectBlob entry, int powerPercent, in EffectRules rules)
        {
            bool isHit = entry.DamagePerHit > 0 && rules.IsHitTick(tick, entry.HitIntervalTicks);
            return isHit ? rules.ScaleByPower(entry.DamagePerHit, powerPercent) : 0;
        }

        /// <summary>The effect at the index leaves the unit together with its modifiers.</summary>
        private void Remove(int index, DynamicBuffer<ActiveEffect> effects, DynamicBuffer<StatModifier> modifiers)
        {
            var effectId = effects[index].EffectId;
            effects.RemoveAt(index);
            new StatModifierEditor(modifiers).RemoveModifiersOf(effectId);
        }
    }
}
