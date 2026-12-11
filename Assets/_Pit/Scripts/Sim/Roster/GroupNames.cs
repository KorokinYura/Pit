using Unity.Collections;

namespace Pit.Sim.Roster
{
    /// <summary>The rules of a group's name, for a new group, a rename and a loaded save.</summary>
    public struct GroupNames
    {
        /// <summary>As much of a text as a group's name holds.</summary>
        public readonly FixedString32Bytes Cut(string text)
        {
            var name = new FixedString32Bytes();
            name.CopyFromTruncated(text);
            return name;
        }

        /// <summary>The name without the spaces around it; empty when nothing is left.</summary>
        public readonly FixedString32Bytes Trim(FixedString32Bytes name)
        {
            // Not FixedStringMethods.Trim: its end is off by one ("Group 1" became "Group").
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

        /// <summary>"Group N" with the lowest N from 1 that is not <paramref name="taken"/>.</summary>
        public readonly FixedString32Bytes FindDefault(NativeHashSet<FixedString32Bytes> taken)
        {
            for (int number = 1; ; number++)
            {
                FixedString32Bytes name = "Group ";
                name.Append(number);
                if (!taken.Contains(name))
                {
                    return name;
                }
            }
        }
    }
}
