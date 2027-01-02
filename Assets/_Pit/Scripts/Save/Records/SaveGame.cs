using System.Collections.Generic;
using Newtonsoft.Json;

namespace Pit.Save.Records
{
    /// <summary>
    /// The whole player state in a save file. Holds content ids, PersistentIds and slot indices, never entities. What is not
    /// saved by design is listed in docs/architecture/guidelines/saving.md ("What is not saved").
    /// </summary>
    public sealed class SaveGame
    {
        /// <summary>The save format version this build writes.</summary>
        public const int CurrentVersion = 1;

        /// <summary>Required in the JSON, so an unrelated JSON object is never read as an empty save.</summary>
        [JsonProperty(Required = Required.Always)]
        public int Version = CurrentVersion;
        public uint Tick;
        public ulong NextPersistentId;
        public uint RandomState;
        public long Gold;
        /// <summary>The wallet's, from quests; null in a save from before there were any, which may be owed one (OwedSteps).</summary>
        public int? FreeHires;
        /// <summary>How many characters were ever hired (PlayerWallet.HiredCount); null in a save from before any could be dismissed, which has them all.</summary>
        public int? HiredCount;
        public int ActiveCharacterLimit;
        /// <summary>Ordered by PersistentId.</summary>
        public List<CharacterRecord> Characters = new List<CharacterRecord>();
        /// <summary>Ordered by PersistentId.</summary>
        public List<GroupRecord> Groups = new List<GroupRecord>();
        /// <summary>
        /// PersistentId of the group the player watches, one of <see cref="Groups"/>; 0 = none (the hub view). A save
        /// written before it was kept has no such field and reads as 0.
        /// </summary>
        public ulong ObservedGroupId;
        public List<ItemSlotRecord> Stash = new List<ItemSlotRecord>();
        /// <summary>Every upgraded item, wherever it lies (a slot or the buyback list); ordered by PersistentId.</summary>
        public List<ItemInstanceRecord> Instances = new List<ItemInstanceRecord>();
        /// <summary>The recent sales, oldest first.</summary>
        public List<BuybackRecord> Buyback = new List<BuybackRecord>();
        public List<QuestRecord> ActiveQuests = new List<QuestRecord>();
        public List<int> CompletedQuests = new List<int>();
        /// <summary>
        /// The locations open to the player, the hub among them. Null in a save from before any was closed: it loads with every
        /// location open.
        /// </summary>
        public List<int>? OpenedLocations;
        /// <summary>
        /// The recipes the player has learned, ordered; those known from the start aren't listed. Null in a save from before recipes
        /// were learned: it loads knowing those that were in the game then (RecipeBlob.IsKnownToOldSaves).
        /// </summary>
        public List<int>? LearnedRecipes;
        /// <summary>
        /// The enemy types the player has met, ordered by their ids. Null, as the two lists below, in a save from before the wiki:
        /// it reads as empty, and what the characters and the stash hold opens at the first tick.
        /// </summary>
        public List<MetEnemyRecord>? MetEnemies;
        /// <summary>The drops the player has seen, ordered by the enemy's id, then the item's.</summary>
        public List<FoundDropRecord>? FoundDrops;
        /// <summary>The items the player has found, ordered.</summary>
        public List<int>? FoundItems;
    }
}
