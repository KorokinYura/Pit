using System.Collections.Generic;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A buff or debuff definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Effect")]
    public sealed class EffectAsset : ScriptableObject
    {
        public bool IsDebuff;
        [Min(1)]
        public int DurationTicks = 1;
        public List<StatModifierEntry> Modifiers = new List<StatModifierEntry>();
        public int DamagePerSecond;
    }
}
