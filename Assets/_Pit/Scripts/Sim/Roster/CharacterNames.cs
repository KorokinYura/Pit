using Unity.Collections;

namespace Pit.Sim.Roster
{
    /// <summary>The rules of a character's name, for a hire (HireRule, HireCharacterSystem) and the tavern window; no allocation.</summary>
    public struct CharacterNames
    {
        /// <summary>The name without the spaces around it; empty when nothing is left.</summary>
        public readonly FixedString64Bytes Trim(FixedString64Bytes name)
        {
            // Not FixedStringMethods.Trim: its end is off by one (GroupNames.Trim).
            int start = 0;
            while (start < name.Length && name[start] == ' ')
            {
                start++;
            }

            int end = name.Length;
            while (end > start && name[end - 1] == ' ')
            {
                end--;
            }

            return name.Substring(start, end - start);
        }

        /// <summary>Empty or only spaces: no name.</summary>
        public readonly bool IsEmpty(in FixedString64Bytes name)
        {
            for (int i = 0; i < name.Length; i++)
            {
                if (name[i] != ' ')
                {
                    return false;
                }
            }

            return true;
        }
    }
}
