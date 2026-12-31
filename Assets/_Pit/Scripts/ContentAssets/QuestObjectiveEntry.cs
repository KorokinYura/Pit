using System;
using Pit.Sim.Quests;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// One quest objective. Kill uses Enemy and optionally Location, BringItems uses Item (counted in the stash and taken
    /// on claiming), ReachLevel uses only Count as the level, TalkTo uses Npc, HitEnemy uses Enemy and Count, WearItem uses
    /// Item, Craft uses Item (what the recipe takes) and Count, Hire uses only Count, Visit uses Location and Count; LearnSkill and Autobattle use
    /// nothing. Those that use no Count need 1.
    /// </summary>
    [Serializable]
    public sealed class QuestObjectiveEntry
    {
        public QuestObjectiveKind Kind;
        [Tooltip("Kill and HitEnemy only.")]
        public EnemyAsset? Enemy;
        [Tooltip("Kill: empty for any location, as it has to be in a training quest without a giver. Visit: where to go, not the hub.")]
        public LocationAsset? Location;
        [Tooltip("BringItems; WearItem, which needs equipment; Craft, which needs a recipe that takes it.")]
        public ItemAsset? Item;
        [Tooltip("TalkTo only: who to talk to. It has to stand in a location.")]
        public NpcAsset? Npc;
        [Tooltip("Kills, items, hits, crafts, the level to reach, the characters to have (Hire) or to go together (Visit), both at least 2; 1 for the other kinds.")]
        [Min(1)]
        public int Count = 1;
    }
}
