using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Stats
{
    /// <summary>Removes stat modifiers by their source: effects (all or one) or permanent sources such as equipment.</summary>
    public struct StatModifierEditor
    {
        private DynamicBuffer<StatModifier> _modifiers;

        public StatModifierEditor(DynamicBuffer<StatModifier> modifiers)
        {
            _modifiers = modifiers;
        }

        /// <summary>Drops every modifier an effect added; equipment and untracked ones stay.</summary>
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

        /// <summary>Drops every modifier that came from a permanent source (an equipped item, a set step or a passive skill); effect ones stay.</summary>
        public void RemovePermanentModifiers()
        {
            for (int i = _modifiers.Length - 1; i >= 0; i--)
            {
                if (!_modifiers[i].SourceItemId.IsNone || !_modifiers[i].SourceSkillId.IsNone || !_modifiers[i].SourceSetId.IsNone)
                {
                    _modifiers.RemoveAt(i);
                }
            }
        }
    }
}
