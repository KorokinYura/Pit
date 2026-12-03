using System;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>An item a quest gives to the stash when it is claimed, and how many.</summary>
    [Serializable]
    public sealed class QuestRewardEntry
    {
        public ItemAsset? Item;
        [Min(1)]
        public int Count = 1;
    }
}
