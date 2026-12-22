using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Finds and wakes a character's switched-on toggles in its ActiveToggle buffer. Over a read-only buffer it only reads:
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

        /// <summary>For a character that stops being a unit: every toggle reads as on until it is a unit again.</summary>
        public void WakeAll()
        {
            for (int i = 0; i < _toggles.Length; i++)
            {
                _toggles[i] = new ActiveToggle { SkillId = _toggles[i].SkillId };
            }
        }
    }
}
