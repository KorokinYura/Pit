using System.Collections.Generic;
using Pit.Sim.Content;
using UnityEngine;
using UnityEngine.Serialization;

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
        [Tooltip("Which crit stats the skill uses, unless it is the user's basic attack. Also picks the speed that times the hit: AttackSpeed (Physical) or CastSpeed (Magic).")]
        [FormerlySerializedAs("DamageKind")]
        public SkillKind Kind;
        public EffectAsset? Effect;
        [Range(0, 1000)]
        public int EffectChancePermille = 1000;
        [Range(0, 100)]
        [Tooltip("Percent of each target's MaxHp restored at once; adds to Heal Amount.")]
        public int HealPercent;
        [Min(0)]
        [Tooltip("HP restored to each target at once; adds to Heal Percent.")]
        public int HealAmount;
        [Header("Passive")]
        [Tooltip("Never used; it works through its passive data while the character knows it.")]
        public bool IsPassive;
        public List<StatModifierEntry> PassiveModifiers = new List<StatModifierEntry>();
        [Min(0)]
        public int InventorySlotBonus;
    }
}
