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
        [Tooltip("Which crit stats the skill uses and which speed times its hit: AttackSpeed (Physical) or CastSpeed (Magic). The user's basic attack always uses the basic crit stats and AttackSpeed.")]
        [FormerlySerializedAs("DamageKind")]
        public SkillKind Kind;
        [Min(0)]
        [Tooltip("Ticks from the swing's start to its impact, where the hit lands, at a speed of 100; 0 lands at once. Shortened by AttackSpeed (basic attack, Physical) or CastSpeed (Magic). Using a consumable ignores it; a passive skill keeps 0.")]
        public int ImpactTicks;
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
