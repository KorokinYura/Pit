using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A buff or debuff definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Effect")]
    public sealed class EffectAsset : ScriptableObject
    {
        [Header("Interface")]
        [Tooltip("What the interface calls it; empty: its key. Presentation only, like the icon: no rule reads it.")]
        public string DisplayName = "";
        [TextArea]
        [Tooltip("One line without numbers (they live in the fields below), shown in its tooltip.")]
        public string Description = "";
        [Tooltip("Small, in a buff's or a debuff's frame. Empty: the frame alone.")]
        public Sprite? Icon;
        [Header("Rules")]
        public bool IsDebuff;
        [Min(1)]
        public int DurationTicks = 1;
        public List<StatModifierEntry> Modifiers = new List<StatModifierEntry>();
        public int DamagePerSecond;
    }
}
