using System.Collections.Generic;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A quest; its key is the asset name. Every objective must be met before the rewards can be claimed.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Quest")]
    public sealed class QuestAsset : ScriptableObject
    {
        [Tooltip("One to four objectives, all required.")]
        public List<QuestObjectiveEntry> Objectives = new List<QuestObjectiveEntry>();
        [Tooltip("A quest that must be completed first; empty for none.")]
        public QuestAsset? Requires;
        [Tooltip("Can be taken again after it is claimed. A repeatable quest can't raise the active character limit.")]
        public bool IsRepeatable;
        [Min(0)]
        public int RewardGold;
        [Min(0)]
        public int RewardActiveCharacterSlots;
        public List<QuestRewardEntry> RewardItems = new List<QuestRewardEntry>();
    }
}
