using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A quest; its key is the asset name. Every objective must be met before the rewards can be claimed.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Quest")]
    public sealed class QuestAsset : ScriptableObject
    {
        [Header("Interface")]
        [Tooltip("What the quests window calls it; empty: its key. Presentation only: no rule reads it.")]
        public string DisplayName = "";
        [TextArea]
        [Tooltip("Shown as written, without markup; no numbers (the objectives and rewards say them).")]
        public string Description = "";
        [Header("Who gives it")]
        [Tooltip("The NPC who gives the quest and takes it back: it is taken and claimed only beside that NPC, and the reward goes into the bag. It has to stand in a location. Empty: the quest board.")]
        public NpcAsset? Giver;
        [TextArea]
        [Tooltip("What the giver says one after another before the quest is taken; empty while the talk doesn't offer it. No markup.")]
        public List<string> OfferLines = new List<string>();
        [TextArea]
        [Tooltip("What the giver says while the quest is taken and not finished; empty: the offer's lines.")]
        public List<string> MetLines = new List<string>();
        [TextArea]
        [Tooltip("What the giver says when the quest is claimed; at least one with a Giver.")]
        public List<string> DoneLines = new List<string>();
        [Header("Rules")]
        [Tooltip("One to four objectives, all required.")]
        public List<QuestObjectiveEntry> Objectives = new List<QuestObjectiveEntry>();
        [Tooltip("A quest that must be completed first; empty for none.")]
        public QuestAsset? Requires;
        [Tooltip("The level one of the player's characters must have reached before the quest can be taken, the dead and those in the village too; 0 for none. A quest of the training has none.")]
        [Min(0)]
        public int RequiredLevel;
        [Tooltip("Can be taken again after it is claimed. A repeatable quest can't raise the active character limit or give free hires.")]
        public bool IsRepeatable;
        [Tooltip("A step of the training: it can't be abandoned or repeated. All of them are one chain; the one without Requires is taken when a game begins. Those without a Giver come after those with one and are taken by themselves when their Requires is claimed.")]
        public bool IsTraining;
        [Tooltip("No longer given: kept for old saves, where a taken one goes on and one that requires a completed retired one can still be taken. No other quest may require it.")]
        public bool IsRetired;
        [Min(0)]
        public int RewardGold;
        [Min(0)]
        public int RewardActiveCharacterSlots;
        [Tooltip("Hires of any class that cost nothing, on top of the game's own (FreeHires of the config). A repeatable quest can't give one.")]
        [Min(0)]
        public int RewardFreeHires;
        public List<QuestRewardEntry> RewardItems = new List<QuestRewardEntry>();
        [Tooltip("The locations its claim opens; the hub opens the village and Recall.")]
        public List<LocationAsset> OpensLocations = new List<LocationAsset>();
    }
}
