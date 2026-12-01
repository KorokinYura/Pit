using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>Removes stat modifiers that came from effects, all of them or those of one effect.</summary>
    public struct StatModifierEditor
    {
        private DynamicBuffer<StatModifier> _modifiers;

        public StatModifierEditor(DynamicBuffer<StatModifier> modifiers)
        {
            _modifiers = modifiers;
        }

        /// <summary>Drops every modifier an effect added; permanent ones (no source effect) stay.</summary>
        public void RemoveEffectModifiers()
        {
            for (int i = _modifiers.Length - 1; i >= 0; i--)
            {
                if (!_modifiers[i].SourceEffectId.IsNone)
                {
                    _modifiers.RemoveAt(i);
                }
            }
        }

        public void RemoveModifiersOf(ContentId effectId)
        {
            for (int i = _modifiers.Length - 1; i >= 0; i--)
            {
                if (_modifiers[i].SourceEffectId == effectId)
                {
                    _modifiers.RemoveAt(i);
                }
            }
        }
    }
}
