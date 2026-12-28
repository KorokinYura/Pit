using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A loot table definition; its key is the asset name. Every entry and every roll is rolled on its own.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Loot Table")]
    public sealed class LootTableAsset : ScriptableObject
    {
        public List<LootEntry> Entries = new List<LootEntry>();
        [Tooltip("Rare drops, whole items above all: each roll has one chance for its whole list and drops one piece of one of its items. They come after the entries.")]
        public List<LootRoll> Rolls = new List<LootRoll>();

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

        [Serializable]
        public sealed class LootRoll
        {
            [Tooltip("The chance of a kill to drop one of the items, for all of them together, in millionths: 1000 is 0.1%, 1000000 is every kill.")]
            [Range(1, 1_000_000)]
            public int ChancePerMillion = 1;
            [Tooltip("One of these drops, each as likely as the others, however many there are.")]
            public List<ItemAsset> Items = new List<ItemAsset>();
        }
    }
}
