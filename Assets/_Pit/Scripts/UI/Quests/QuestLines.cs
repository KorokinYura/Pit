using System.Text;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Quests;
using Pit.UI.Common;

namespace Pit.UI.Quests
{
    /// <summary>
    /// The quests window's objective lines and reward rows, written into a reused <see cref="StringBuilder"/> with no
    /// allocation once warm: "Kill Rat: 2/3", "Kill Rat in Field: 2/3", "Bring Rat tail: 1/5", "Reach level 5: 3/5" for a
    /// taken quest, the need only ("Kill Rat: 3", "Reach level 5") for the others; one reward row each for the gold, every
    /// item in the quest's order and the character slots, a part the quest doesn't give left out.
    /// </summary>
    public sealed class QuestLines
    {
        private const string Gold = "Gold";
        private const string CharacterSlots = "Character slots";
        private readonly ContentAssetIndex _assets;

        public QuestLines(ContentAssetIndex assets)
        {
            _assets = assets;
        }

        /// <param name="progress">The objective's shown progress; read only for a taken quest.</param>
        public StringBuilder AppendObjective(StringBuilder text, in QuestObjective objective, int progress, bool isTaken)
        {
            switch (objective.Kind)
            {
                case QuestObjectiveKind.Kill:
                    text.Append("Kill ").Append(_assets.EnemyName(objective.EnemyId));
                    if (!objective.LocationId.IsNone)
                    {
                        text.Append(" in ").Append(_assets.LocationName(objective.LocationId));
                    }

                    break;
                case QuestObjectiveKind.BringItems:
                    text.Append("Bring ").Append(_assets.ItemName(objective.ItemId));
                    break;
                case QuestObjectiveKind.ReachLevel:
                    default(NumberText).AppendWhole(text.Append("Reach level "), objective.Count);
                    // The level asked is the need itself.
                    return isTaken ? AppendCount(text.Append(": "), objective, progress) : text;
            }

            text.Append(": ");
            return isTaken ? AppendCount(text, objective, progress) : default(NumberText).AppendWhole(text, objective.Count);
        }

        public int RewardCount(QuestFacts quest)
        {
            return (quest.RewardGold > 0 ? 1 : 0) + quest.RewardItems.Count + (quest.RewardSlots > 0 ? 1 : 0);
        }

        /// <param name="index">From 0 to <see cref="RewardCount"/>, the gold first, then the items, then the character slots.</param>
        public QuestRewardRow RewardAt(QuestFacts quest, int index)
        {
            if (quest.RewardGold > 0)
            {
                if (index == 0)
                {
                    return new QuestRewardRow(QuestRewardKind.Gold, default, quest.RewardGold);
                }

                index--;
            }

            if (index < quest.RewardItems.Count)
            {
                var item = quest.RewardItems[index];
                return new QuestRewardRow(QuestRewardKind.Item, item.ItemId, item.Count);
            }

            return new QuestRewardRow(QuestRewardKind.CharacterSlots, default, quest.RewardSlots);
        }

        public StringBuilder AppendRewardName(StringBuilder text, in QuestRewardRow reward)
        {
            return reward.Kind switch
            {
                QuestRewardKind.Gold => text.Append(Gold),
                QuestRewardKind.Item => text.Append(_assets.ItemName(reward.ItemId)),
                _ => text.Append(CharacterSlots),
            };
        }

        /// <summary>The gold grouped as the top bar writes it, an item's count, "+N" character slots.</summary>
        public StringBuilder AppendRewardAmount(StringBuilder text, in QuestRewardRow reward)
        {
            return reward.Kind == QuestRewardKind.CharacterSlots ? default(NumberText).AppendWhole(text.Append('+'), reward.Amount) : default(NumberText).AppendAmount(text, reward.Amount);
        }

        private StringBuilder AppendCount(StringBuilder text, in QuestObjective objective, int progress)
        {
            default(NumberText).AppendWhole(text, progress);
            return default(NumberText).AppendWhole(text.Append('/'), objective.Count);
        }
    }
}
