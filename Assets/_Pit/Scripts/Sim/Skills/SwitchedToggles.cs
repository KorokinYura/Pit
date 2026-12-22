using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// The toggles characters have switched on, for the systems that switch them (SwitchToggleSystem, SetSkillBarSlotSystem):
    /// one that goes off, for whatever reason, loses its effect with its modifiers in the same step. It reads through a
    /// read-only lookup and writes only what changes, so asking moves no change version. A system creates it in OnCreate and
    /// updates it at the start of every OnUpdate, on the main thread.
    /// </summary>
    public struct SwitchedToggles
    {
        private BufferLookup<ActiveToggle> _seen;
        private BufferLookup<ActiveToggle> _toggles;
        private HeldEffects _effects;

        /// <summary>Takes the lookups it needs; call in the system's OnCreate.</summary>
        public SwitchedToggles(ref SystemState state)
        {
            _seen = state.GetBufferLookup<ActiveToggle>(true);
            _toggles = state.GetBufferLookup<ActiveToggle>();
            _effects = new HeldEffects(ref state);
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _seen.Update(ref state);
            _toggles.Update(ref state);
            _effects.Update(ref state);
        }

        /// <summary>Whether the entity can have toggles at all: every character can.</summary>
        public bool CanSwitch(Entity character)
        {
            return _seen.HasBuffer(character);
        }

        public bool IsOn(Entity character, ContentId skillId)
        {
            return new ActiveToggleEditor(_seen[character]).IndexOf(skillId) >= 0;
        }

        /// <summary>Switches a toggle that is off on, and first every other of its group off, whatever their levels.</summary>
        public void SwitchOn(Entity character, ref SkillBlob skill, ref ContentBlob content)
        {
            var toggles = _toggles[character];
            var editor = new ActiveToggleEditor(toggles);
            for (int other = editor.IndexOfGroup(skill.ToggleGroupId, ref content); other >= 0; other = editor.IndexOfGroup(skill.ToggleGroupId, ref content))
            {
                SwitchOffAt(character, other, ref content);
            }

            toggles.Add(new ActiveToggle { SkillId = skill.Id });
        }

        /// <summary>Switches a toggle that is on off.</summary>
        public void SwitchOff(Entity character, ContentId skillId, ref ContentBlob content)
        {
            SwitchOffAt(character, new ActiveToggleEditor(_seen[character]).IndexOf(skillId), ref content);
        }

        /// <summary>
        /// Switches off every toggle that is on no slot of the character's bar: the player could not switch it off.
        /// </summary>
        public void SwitchOffMissingFrom(DynamicBuffer<SkillBarSlot> bar, Entity character, ref ContentBlob content)
        {
            var seen = _seen[character];
            for (int i = seen.Length - 1; i >= 0; i--)
            {
                if (!default(SkillBarFit).Holds(bar, seen[i].SkillId))
                {
                    SwitchOffAt(character, i, ref content);
                }
            }
        }

        private void SwitchOffAt(Entity character, int index, ref ContentBlob content)
        {
            var toggles = _toggles[character];
            _effects.Remove(character, content.Skills[content.FindSkill(toggles[index].SkillId)].EffectId);
            toggles.RemoveAt(index);
        }
    }
}
