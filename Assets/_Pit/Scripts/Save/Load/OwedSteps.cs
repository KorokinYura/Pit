using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>
    /// The training quests without a giver that a save should have, by its records: the quest before is completed, and it is neither taken
    /// nor completed. The game takes such a quest at that claim, so only a save made before the step was built owes one.
    /// </summary>
    internal sealed class OwedSteps
    {
        private readonly LoadContext _context;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly List<int> _quests = new List<int>();

        /// <param name="isOld">The save is from before the training: it owes nothing.</param>
        public OwedSteps(LoadContext context, SaveGame save, bool isOld)
        {
            _context = context;
            _content = context.Content;
            ref var quests = ref _content.Value.Quests;
            for (int q = 0; q < quests.Length && !isOld; q++)
            {
                int id = quests[q].Id.Value;
                bool isBehind = save.CompletedQuests.Contains(quests[q].RequiredQuestId.Value) && !save.CompletedQuests.Contains(id);
                if (quests[q].IsTraining && quests[q].GiverId.IsNone && isBehind && !save.ActiveQuests.Exists(record => record?.QuestId == id))
                {
                    _quests.Add(q);
                    FreeHires += quests[_content.Value.FindQuest(quests[q].RequiredQuestId)].RewardFreeHires;
                }
            }
        }

        /// <summary>Their indices in the content.</summary>
        public IReadOnlyList<int> Quests => _quests;

        /// <summary>
        /// The free hires of the quests before them, for a save from before there were any: its claim gave none. One that knows them got
        /// them with the claim.
        /// </summary>
        public int FreeHires { get; }

        /// <summary>
        /// The first step after the last NPC's needs what that NPC's quest gives now, and the save may be from before it gave that, or
        /// have sold it: what it holds fewer of goes to the stash, over its capacity if need be. Call it before the stash is restored.
        /// </summary>
        public void MakeUpRewards(SaveGame save)
        {
            ref var quests = ref _content.Value.Quests;
            foreach (int q in _quests)
            {
                ref var before = ref quests[_content.Value.FindQuest(quests[q].RequiredQuestId)];
                for (int r = 0; r < before.RewardItems.Length && !before.GiverId.IsNone; r++)
                {
                    var reward = before.RewardItems[r];
                    int maxStack = _content.Value.Items[_content.Value.FindItem(reward.ItemId)].MaxStack;
                    for (int missing = reward.Count - CountOf(save, reward.ItemId.Value); missing > 0; missing -= maxStack)
                    {
                        _context.AddToStash(new ItemStack { ItemId = reward.ItemId, Count = Math.Min(missing, maxStack) });
                    }
                }
            }
        }

        /// <summary>In the bags, in the equipment and in the stash.</summary>
        private int CountOf(SaveGame save, int itemId)
        {
            var characters = save.Characters.Where(character => character != null).ToList();
            long carried = characters.SelectMany(character => character.Inventory).Concat(save.Stash).Where(slot => slot != null && slot.ItemId == itemId).Sum(slot => (long)Math.Max(0, slot.Count));
            int worn = characters.SelectMany(character => character.Equipment).Count(slot => slot != null && slot.ItemId == itemId);
            return (int)Math.Min(int.MaxValue, carried + worn);
        }
    }
}
