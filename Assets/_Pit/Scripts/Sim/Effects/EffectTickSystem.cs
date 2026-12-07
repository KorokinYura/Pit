using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Advances the active effects of living units: once per second an effect with damage over time requests damage,
    /// credited to the effect's source only while that source is a living unit in the ticking unit's location (otherwise
    /// the hit has no source, so its kill credits nobody); ActiveEffect.Source itself never changes, so a source that
    /// comes back is credited again. An effect that runs out is removed together with its stat modifiers.
    /// Runs on the main thread so the damage requests exist for ApplyDamageSystem later in the same tick.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(SkillExecutionSystem))]
    public partial struct EffectTickSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer and enable-bit writes; the previous tick's stat recalculation job must be done.
            state.CompleteDependency();
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            bool isSecondTick = tick % (uint)SystemAPI.GetSingleton<SimConfig>().TicksPerSecond == 0;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (effects, modifiers, unit) in SystemAPI.Query<DynamicBuffer<ActiveEffect>, DynamicBuffer<StatModifier>>()
                         .WithDisabled<Dead>()
                         .WithPresent<StatsDirty>()
                         .WithEntityAccess())
            {
                if (TickEffects(unit, effects, modifiers, content, isSecondTick, dead, state.EntityManager, ref commands))
                {
                    SystemAPI.SetComponentEnabled<StatsDirty>(unit, true);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Ticks every effect of one unit in order; returns true when one ran out.</summary>
        private bool TickEffects(Entity unit, DynamicBuffer<ActiveEffect> effects, DynamicBuffer<StatModifier> modifiers, BlobAssetReference<ContentBlob> content, bool isSecondTick, ComponentLookup<Dead> dead, EntityManager entities, ref EntityCommandBuffer commands)
        {
            bool expired = false;
            int i = 0;
            while (i < effects.Length)
            {
                var effect = effects[i];
                int damagePerSecond = isSecondTick ? DamagePerSecond(content, effect.EffectId) : 0;
                if (damagePerSecond > 0)
                {
                    var request = commands.CreateEntity();
                    var source = CreditedSource(unit, effect.Source, dead, entities);
                    commands.AddComponent(request, new DamageRequest { Target = unit, Source = source, Amount = damagePerSecond });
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
        /// The effect's source when it is a living unit (Dead present and disabled) in the unit's location, else
        /// Entity.Null: a source that died, is in the hub, is in another location or was destroyed gets no credit.
        /// </summary>
        private Entity CreditedSource(Entity unit, Entity source, ComponentLookup<Dead> dead, EntityManager entities)
        {
            bool isLivingUnit = dead.HasComponent(source) && !dead.IsComponentEnabled(source);
            bool isInUnitsLocation = isLivingUnit
                && entities.GetSharedComponent<LocationId>(source).Index == entities.GetSharedComponent<LocationId>(unit).Index;
            return isInUnitsLocation ? source : Entity.Null;
        }

        /// <summary>0 for an effect missing from content (e.g. removed since a save), so it still runs out.</summary>
        private int DamagePerSecond(BlobAssetReference<ContentBlob> content, ContentId effectId)
        {
            int index = content.Value.FindEffect(effectId);
            return index < 0 ? 0 : content.Value.Effects[index].DamagePerSecond;
        }
    }
}
