using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Mathematics;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// The highest level among the player's characters, the dead and those of the pool too; 0 without any. A quest's level (QuestTakeRule)
    /// and a ReachLevel objective are measured by it.
    /// </summary>
    public readonly struct HighestLevel
    {
        public readonly int Value;

        /// <param name="characters">Everybody the player has: a query over Character alone.</param>
        public HighestLevel(NativeArray<Character> characters)
        {
            int highest = 0;
            for (int i = 0; i < characters.Length; i++)
            {
                highest = math.max(highest, characters[i].Level);
            }

            Value = highest;
        }
    }
}
