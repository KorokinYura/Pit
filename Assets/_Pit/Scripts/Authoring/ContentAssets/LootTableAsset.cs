using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A loot table definition; its key is the asset name. Every entry rolls on its own.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Loot Table")]
    public sealed class LootTableAsset : ScriptableObject
    {
        public List<LootEntry> Entries = new List<LootEntry>();

        [Serializable]
        public sealed class LootEntry
        {
            public ItemAsset? Item;
            [Range(0, 1000)]
            public int ChancePermille = 1000;
            [Min(1)]
            public int Min = 1;
            [Min(1)]
            public int Max = 1;
        }
    }
}
