using Pit.Sim.Content;
using UnityEngine;

namespace Pit.Authoring.ContentAssets
{
    /// <summary>A skill definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Skill")]
    public sealed class SkillAsset : ScriptableObject
    {
        public SkillTarget Target = SkillTarget.Enemy;
        [Tooltip("Edge distance in world units.")]
        public float Range;
        public int CooldownTicks;
        public int DamagePercent;
        public EffectAsset? Effect;
        [Range(0, 1000)]
        public int EffectChancePermille = 1000;
        [Range(0, 100)]
        [Tooltip("Percent of each target's MaxHp restored at once.")]
        public int HealPercent;
    }
}
