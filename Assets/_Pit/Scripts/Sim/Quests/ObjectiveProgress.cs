using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// How far a quest objective is right now: Kill by the kills counted so far, BringItems by the stash's count of the
    /// item, ReachLevel by the highest level among hired characters. Shared by the live progress and the claim check.
    /// </summary>
    public struct ObjectiveProgress
    {
        private InventoryEditor _stash;
        private readonly int _highestLevel;

        /// <param name="characters">A query over Character.</param>
        public ObjectiveProgress(InventoryEditor stash, EntityQuery characters)
        {
            _stash = stash;
            var levels = characters.ToComponentDataArray<Character>(Allocator.Temp);
            int highest = 0;
            for (int i = 0; i < levels.Length; i++)
            {
                highest = math.max(highest, levels[i].Level);
            }

            levels.Dispose();
            _highestLevel = highest;
        }

        /// <summary>The objective's current value, uncapped; <paramref name="kills"/> is used by Kill objectives only.</summary>
        public int Calculate(ref QuestObjectiveBlob objective, int kills)
        {
            return objective.Kind switch
            {
                QuestObjectiveKind.Kill => kills,
                QuestObjectiveKind.BringItems => _stash.CountOf(objective.ItemId),
                QuestObjectiveKind.ReachLevel => _highestLevel,
                _ => 0,
            };
        }
    }
}
