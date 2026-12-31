using System.Text;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.UI.Common;

namespace Pit.UI.Quests
{
    /// <summary>
    /// The quests window's objective lines and reward rows, written into a reused <see cref="StringBuilder"/> with no
    /// allocation once warm: "Kill Rat: 2/3", "Kill Rat king in Rat cellar: 0/1", "Bring Rat tail to the stash: 1/5", "Reach level 5: 3/5" for a
    /// taken quest, the need only ("Kill Rat: 3", "Reach level 5") for the others; one reward row each for the gold, every
    /// item in the quest's order, the character slots and the free hires, a part the quest doesn't give left out.
    /// </summary>
    public sealed class QuestLines
    {
        private const string Gold = "Gold";
        private const string CharacterSlots = "Character slots";
        private const string FreeHire = "Free hire";
        private readonly ContentAssetIndex _assets;

        public QuestLines(ContentAssetIndex assets)
        {
            _assets = assets;
        }

        /// <param name="progress">The objective's shown progress; read only for a taken quest.</param>
        public StringBuilder AppendObjective(StringBuilder text, in QuestObjective objective, int progress, bool isTaken)
        {
            AppendNeed(text, objective);
            if (isTaken)
            {
                return AppendCount(text.Append(": "), objective, progress);
            }

            return HasNumber(objective.Kind) ? default(NumberText).AppendWhole(text.Append(": "), objective.Count) : text;
        }

        /// <summary>What it asks, without its number: "Kill Rat king in Rat cellar", "Reach level 5".</summary>
        public StringBuilder AppendNeed(StringBuilder text, in QuestObjective objective)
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
                    text.Append("Bring ").Append(_assets.ItemName(objective.ItemId)).Append(" to the stash");
                    break;
                case QuestObjectiveKind.ReachLevel:
                    default(NumberText).AppendWhole(text.Append("Reach level "), objective.Count);
                    break;
                case QuestObjectiveKind.TalkTo:
                    AppendTalk(text, objective.NpcId);
                    break;
                case QuestObjectiveKind.HitEnemy:
                    text.Append("Hit ").Append(_assets.EnemyName(objective.EnemyId));
                    break;
                case QuestObjectiveKind.WearItem:
                    text.Append("Wear ").Append(_assets.ItemName(objective.ItemId));
                    break;
                case QuestObjectiveKind.Craft:
                    text.Append("Craft with ").Append(_assets.ItemName(objective.ItemId));
                    break;
                case QuestObjectiveKind.LearnSkill:
                    text.Append("Learn a skill");
                    break;
                case QuestObjectiveKind.Autobattle:
                    text.Append("Hit an enemy on autobattle");
                    break;
                case QuestObjectiveKind.Hire:
                    AppendCharacters(text.Append("Have "), objective.Count);
                    break;
                case QuestObjectiveKind.Visit:
                    AppendCharacters(text.Append("Go to ").Append(_assets.LocationName(objective.LocationId)).Append(" with "), objective.Count);
                    break;
            }

            return text;
        }

        /// <summary>What it asks as the quest plate says it, which has room for a short line only.</summary>
        public StringBuilder AppendShortNeed(StringBuilder text, in QuestObjective objective)
        {
            switch (objective.Kind)
            {
                case QuestObjectiveKind.BringItems:
                    return text.Append("Bring ").Append(_assets.ItemName(objective.ItemId)).Append(" to stash");
                case QuestObjectiveKind.Visit:
                    return text.Append("Go to ").Append(_assets.LocationName(objective.LocationId)).Append(" together");
                default:
                    return AppendNeed(text, objective);
            }
        }

        /// <summary>"Talk to Sergeant Bruna".</summary>
        public StringBuilder AppendTalk(StringBuilder text, ContentId npc)
        {
            return text.Append("Talk to ").Append(_assets.NpcName(npc));
        }

        /// <summary>"2/3".</summary>
        public StringBuilder AppendCount(StringBuilder text, in QuestObjective objective, int progress)
        {
            default(NumberText).AppendWhole(text, progress);
            return default(NumberText).AppendWhole(text.Append('/'), objective.Count);
        }

        /// <summary>"2 characters"; the content build refuses fewer.</summary>
        private StringBuilder AppendCharacters(StringBuilder text, int count)
        {
            return default(NumberText).AppendWhole(text, count).Append(" characters");
        }

        /// <summary>Whether what it asks has a number of its own; the level and the characters are in the words, and the others are done or not.</summary>
        private bool HasNumber(QuestObjectiveKind kind)
        {
            return kind is QuestObjectiveKind.Kill or QuestObjectiveKind.BringItems or QuestObjectiveKind.HitEnemy or QuestObjectiveKind.Craft;
        }

        /// <summary>Whether it gives anything: rows, or locations it opens.</summary>
        public bool HasReward(QuestFacts quest)
        {
            return RewardCount(quest) > 0 || quest.OpensLocations.Count > 0;
        }

        /// <summary>"Opens Fields".</summary>
        public StringBuilder AppendOpens(StringBuilder text, QuestFacts quest)
        {
            text.Append("Opens ");
            for (int i = 0; i < quest.OpensLocations.Count; i++)
            {
                text.Append(i > 0 ? ", " : "").Append(_assets.LocationName(quest.OpensLocations[i]));
            }

            return text;
        }

        public int RewardCount(QuestFacts quest)
        {
            return (quest.RewardGold > 0 ? 1 : 0) + quest.RewardItems.Count + (quest.RewardSlots > 0 ? 1 : 0) + (quest.RewardFreeHires > 0 ? 1 : 0);
        }

        /// <param name="index">From 0 to <see cref="RewardCount"/>, the gold first, then the items, the character slots and the free hires.</param>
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

            return index == quest.RewardItems.Count && quest.RewardSlots > 0
                ? new QuestRewardRow(QuestRewardKind.CharacterSlots, default, quest.RewardSlots)
                : new QuestRewardRow(QuestRewardKind.FreeHires, default, quest.RewardFreeHires);
        }

        public StringBuilder AppendRewardName(StringBuilder text, in QuestRewardRow reward)
        {
            return reward.Kind switch
            {
                QuestRewardKind.Gold => text.Append(Gold),
                QuestRewardKind.Item => text.Append(_assets.ItemName(reward.ItemId)),
                QuestRewardKind.FreeHires => text.Append(FreeHire),
                _ => text.Append(CharacterSlots),
            };
        }

        /// <summary>The gold grouped as the top bar writes it, an item's count, "+N" character slots or free hires.</summary>
        public StringBuilder AppendRewardAmount(StringBuilder text, in QuestRewardRow reward)
        {
            return reward.Kind is QuestRewardKind.CharacterSlots or QuestRewardKind.FreeHires ? default(NumberText).AppendWhole(text.Append('+'), reward.Amount) : default(NumberText).AppendAmount(text, reward.Amount);
        }
    }
}
