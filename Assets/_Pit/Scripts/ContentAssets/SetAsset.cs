using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// An armor set; its key is the asset name. Its items are a helmet, an armor, gloves and boots, one of each at most; sets
    /// that share an item have a body armor each, of different types, the same first step, and later steps only for all
    /// their pieces. Each step gives its modifiers while at least its piece count of the items is worn (steps in ascending piece
    /// counts), but of sets with a worn item in common only one's do.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Set")]
    public sealed class SetAsset : ScriptableObject
    {
        [Header("Interface")]
        [Tooltip("What the item card calls it (\"Cloth set\"); empty: its key. Presentation only: no rule reads it.")]
        public string DisplayName = "";
        [Header("Rules")]
        public List<ItemAsset> Items = new List<ItemAsset>();
        public List<SetStepEntry> Steps = new List<SetStepEntry>();
    }
}
