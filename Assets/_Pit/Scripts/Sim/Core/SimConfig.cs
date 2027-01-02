using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Singleton with global simulation settings, baked from authoring (tests use TestConfig).</summary>
    public struct SimConfig : IComponentData
    {
        public int TicksPerSecond;
        /// <summary>
        /// The simulation's seed (never 0): SimRandom starts from it, and each hire's look is rolled from it and the new
        /// character's PersistentId without touching SimRandom (AppearanceOptions.Roll).
        /// </summary>
        public uint RandomSeed;
        public int GroundItemDespawnTicks;
        public int InventorySlotCount;
        /// <summary>How many filled slots the shared stash holds (SharedStash.Capacity).</summary>
        public int StashCapacity;
        public int SkillBarSlotCount;
        /// <summary>How many characters the player may have at all, in groups and the pool, the dead too: a hire over it is refused (HireRule). A save with more loads them all.</summary>
        public int CharacterLimit;
        /// <summary>The active character limit at the start of a game; quest rewards raise it (ActiveCharacterLimit).</summary>
        public int StartingActiveCharacterLimit;
        /// <summary>
        /// How near (edge to edge) a living enemy keeps autobattle from walking to a body and from picking up loot, unless it is a
        /// calm passive one (DecisionContext.IsThreatNear), and, calm or not, makes it spend mana on a buff without a target
        /// (DecisionContext.IsEnemyNear), a calm one not on such a walk (DecisionContext.SparesCalm).
        /// </summary>
        public float LootSafeRadius;
        public float PickupRadius;
        /// <summary>Largest offset of a dropped item from the victim's position, on each axis.</summary>
        public float LootScatter;
        public float LocationSpacing;
        /// <summary>How many ticks a location stays awake after its last group left (FreezeLocationsSystem); 0: none ever freezes.</summary>
        public int FreezeDelayTicks;
        /// <summary>A new character's HealThreshold: below this percent of MaxHp autobattle drinks a healing potion.</summary>
        public int DefaultHealThresholdPercent;
        /// <summary>A new character's ManaThreshold: below this percent of MaxMana autobattle drinks a mana potion.</summary>
        public int DefaultManaThresholdPercent;
        /// <summary>How many quests the quest log holds at once.</summary>
        public int MaxActiveQuests;
        /// <summary>How many ticks a character stays fallen before Rejoin can bring it back into its group's location.</summary>
        public int RejoinDelayTicks;
        /// <summary>How many ticks a raised character takes to get up from where it lay (ReviveSystem); until then it is fallen.</summary>
        public int RiseTicks;
        /// <summary>How many ticks a group stays in a boss location once its enemies are dead, to pick up the loot (BossRunSystem).</summary>
        public int BossRunLootTicks;
        /// <summary>How many ticks a group of which nobody lives stays in a boss location (BossRunSystem).</summary>
        public int BossRunWipeTicks;
        /// <summary>
        /// How far apart (edge to edge) two living characters in one location may stand for one to hand the other an item
        /// (HandOverRule).
        /// </summary>
        public float HandOverDistance;
        /// <summary>
        /// How near (from its body's edge) a living character stands to somebody who gives quests in its location to talk (TalkRule).
        /// </summary>
        public float TalkRange;
        /// <summary>
        /// How near (from its body's edge) a living character comes to a passage to find it and to go through it (PassageRule).
        /// </summary>
        public float PassageRange;
    }
}
