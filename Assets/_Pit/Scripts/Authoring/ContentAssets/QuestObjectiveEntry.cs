using System;
using Pit.Sim.Quests;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>
    /// One quest objective. Kill uses Enemy and optionally Location, BringItems uses Item (counted in the stash and taken
    /// on claiming), ReachLevel uses only Count as the level.
    /// </summary>
    [Serializable]
    public sealed class QuestObjectiveEntry
    {
        public QuestObjectiveKind Kind;
        public EnemyAsset? Enemy;
        [Tooltip("Kill only; empty for any location.")]
        public LocationAsset? Location;
        public ItemAsset? Item;
        [Tooltip("Kills, items, or the level to reach.")]
        [Min(1)]
        public int Count = 1;
    }
}
