using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// The effects a unit holds, for the systems that end one before its time (a toggle's, which has none): it reads through
    /// a read-only lookup and writes only to remove, so asking moves no change version. A character in the hub and a fallen
    /// one hold nothing. A system creates it in OnCreate and updates it at the start of every OnUpdate, on the main thread.
    /// </summary>
    public struct HeldEffects
    {
        private BufferLookup<ActiveEffect> _held;
        private BufferLookup<ActiveEffect> _effects;
        private BufferLookup<StatModifier> _modifiers;
        private ComponentLookup<StatsDirty> _dirty;

        /// <summary>Takes the lookups it needs; call in the system's OnCreate.</summary>
        public HeldEffects(ref SystemState state)
        {
            _held = state.GetBufferLookup<ActiveEffect>(true);
            _effects = state.GetBufferLookup<ActiveEffect>();
            _modifiers = state.GetBufferLookup<StatModifier>();
            _dirty = state.GetComponentLookup<StatsDirty>();
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _held.Update(ref state);
            _effects.Update(ref state);
            _modifiers.Update(ref state);
            _dirty.Update(ref state);
        }

        /// <summary>The level the unit holds the effect at; 0 when it doesn't.</summary>
        public int LevelOf(Entity unit, ContentId effectId)
        {
            int index = IndexOf(unit, effectId);
            return index >= 0 ? _held[unit][index].Level : 0;
        }

        /// <summary>Ends the effect at once: it goes with its stat modifiers, and the stats are recalculated in this tick.</summary>
        public void Remove(Entity unit, ContentId effectId)
        {
            int index = IndexOf(unit, effectId);
            if (index < 0)
            {
                return;
            }

            _effects[unit].RemoveAt(index);
            new StatModifierEditor(_modifiers[unit]).RemoveModifiersOf(effectId);
            _dirty.SetComponentEnabled(unit, true);
        }

        private int IndexOf(Entity unit, ContentId effectId)
        {
            if (!_held.TryGetBuffer(unit, out var held))
            {
                return -1;
            }

            for (int i = 0; i < held.Length; i++)
            {
                if (held[i].EffectId == effectId)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
