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
        [Min(0)]
        [Tooltip("The base price in gold: what a shop charges; selling pays a share of it.")]
        public int Price;
        public bool IsSellable = true;
        [Header("Equipment")]
        public EquipmentType Equipment;
        [Min(0)]
        public int Rank;
        public List<StatModifierEntry> Modifiers = new List<StatModifierEntry>();
    }
}
