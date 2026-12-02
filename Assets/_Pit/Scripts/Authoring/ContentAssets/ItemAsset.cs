using System.Collections.Generic;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>An item definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Item")]
    public sealed class ItemAsset : ScriptableObject
    {
        public ItemKind Kind;
        [Min(1)]
        public int MaxStack = 1;
        [Header("Equipment")]
        public EquipmentType Equipment;
        [Min(0)]
        public int Rank;
        public List<StatModifierEntry> Modifiers = new List<StatModifierEntry>();
    }
}
