using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Finds and wakes a character's switched-on toggles in its ActiveToggle buffer, and is the one place of the rule that a
    /// character has at most one toggle of a group on. Over a read-only buffer it only reads:
    /// ask that way first, so nothing is written, and no change version moves, where nothing changes.
    /// </summary>
    public struct ActiveToggleEditor
    {
        private DynamicBuffer<ActiveToggle> _toggles;

        public ActiveToggleEditor(DynamicBuffer<ActiveToggle> toggles)
        {
            _toggles = toggles;
        }

        /// <summary>Whether any toggle is asleep.</summary>
        public bool HasAsleep
        {
            get
            {
                for (int i = 0; i < _toggles.Length; i++)
                {
                    if (_toggles[i].IsAsleep)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>The toggle's place among the switched-on ones; -1 when it is off.</summary>
        public int IndexOf(ContentId skillId)
        {
            for (int i = 0; i < _toggles.Length; i++)
            {
                if (_toggles[i].SkillId == skillId)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// The place of a switched-on toggle of the group, which excludes any other of it; -1 when there is none, and for no
        /// group, which excludes nothing.
        /// </summary>
        public int IndexOfGroup(ContentId groupId, ref ContentBlob content)
        {
            for (int i = 0; i < _toggles.Length && !groupId.IsNone; i++)
            {
                int skillIndex = content.FindSkill(_toggles[i].SkillId);
                if (skillIndex >= 0 && content.Skills[skillIndex].ToggleGroupId == groupId)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>For a character that arrives with full mana or goes back to the hub: every toggle is on, none asleep.</summary>
        public void WakeAll()
        {
            for (int i = 0; i < _toggles.Length; i++)
            {
                _toggles[i] = new ActiveToggle { SkillId = _toggles[i].SkillId };
            }
        }
    }
}
