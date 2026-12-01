using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Advances the active effects of living units: once per second an effect with damage over time requests damage
    /// credited to its source; an effect that runs out is removed together with its stat modifiers.
    /// Runs on the main thread so the damage requests exist for ApplyDamageSystem later in the same tick.
    /// </summary>
    [UpdateInGroup(typeof(SimActionGroup))]
    [UpdateAfter(typeof(UnitMovementSystem))]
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
            var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (effects, modifiers, unit) in SystemAPI.Query<DynamicBuffer<ActiveEffect>, DynamicBuffer<StatModifier>>()
                         .WithDisabled<Dead>()
                         .WithPresent<StatsDirty>()
                         .WithEntityAccess())
            {
                if (TickEffects(unit, effects, modifiers, content, isSecondTick, ref commands))
                {
                    SystemAPI.SetComponentEnabled<StatsDirty>(unit, true);
                }
            }

            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Ticks every effect of one unit in order; returns true when one ran out.</summary>
        private bool TickEffects(Entity unit, DynamicBuffer<ActiveEffect> effects, DynamicBuffer<StatModifier> modifiers, BlobAssetReference<ContentBlob> content, bool isSecondTick, ref EntityCommandBuffer commands)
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
                    commands.AddComponent(request, new DamageRequest { Target = unit, Source = effect.Source, Amount = damagePerSecond });
                }

                effect.RemainingTicks--;
                if (effect.RemainingTicks > 0)
                {
                    effects[i] = effect;
                    i++;
                    continue;
                }

                effects.RemoveAt(i);
                RemoveModifiers(modifiers, effect.EffectId);
                expired = true;
            }

            return expired;
        }

        /// <summary>0 for an effect missing from content (e.g. removed since a save), so it still runs out.</summary>
        private int DamagePerSecond(BlobAssetReference<ContentBlob> content, ContentId effectId)
        {
            int index = content.Value.FindEffect(effectId);
            return index < 0 ? 0 : content.Value.Effects[index].DamagePerSecond;
        }

        private void RemoveModifiers(DynamicBuffer<StatModifier> modifiers, ContentId effectId)
        {
            for (int i = modifiers.Length - 1; i >= 0; i--)
            {
                if (modifiers[i].SourceEffectId == effectId)
                {
                    modifiers.RemoveAt(i);
                }
            }
        }
    }
}
