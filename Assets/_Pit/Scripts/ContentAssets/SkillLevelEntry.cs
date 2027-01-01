using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A skill's level from 2 up: what raising the skill to it needs and the values the skill has on it. It has level 1's
    /// shape: it damages, heals or applies the skill's effect only if level 1 does, and a passive's modifiers name level 1's
    /// stats in the same order.
    /// </summary>
    [Serializable]
    public sealed class SkillLevelEntry
    {
        [Header("Needs")]
        [Min(1)]
        [Tooltip("The character's level the raise needs; at least the previous raise's.")]
        public int Level = 1;
        [Min(0)]
        public int GoldCost;
        [Tooltip("A skill book taken from the character's inventory, or from the stash in the hub; empty for none.")]
        public ItemAsset? Book;
        [Header("Values")]
        [Min(0f)]
        [Tooltip("How far the skill reaches on this level, in tiles, as its own Range; 0 keeps level 1's.")]
        public float Range;
        [Min(0)]
        public int CooldownTicks;
        [Min(0)]
        [Tooltip("Mana a use costs on this level; may be above, equal to or below the other levels'. It does not count as the change a raise must bring.")]
        public int ManaCost;
        [Min(0)]
        [Tooltip("A toggle's: mana taken every second on this level, in hundredths of a point. Like the cost, it does not count as the change a raise must bring.")]
        public int ManaDrain;
        [Min(0)]
        public int DamagePercent;
        [Min(0)]
        public int MagicDamagePercent;
        [Range(0, 100)]
        public int HealPercent;
        [Min(0)]
        public int HealAmount;
        [Min(0)]
        [Tooltip("Percent of the user's magic attack restored to each target at once, may be above 100; adds to the two above.")]
        public int HealMagicPercent;
        [Range(0, 100)]
        [Tooltip("Percent of each target's MaxMana restored at once; adds to Mana Amount. Every level restores mana, or none.")]
        public int ManaPercent;
        [Min(0)]
        [Tooltip("Points of mana restored to each target at once; adds to Mana Percent.")]
        public int ManaAmount;
        [Range(0, 100)]
        [Tooltip("Percent of its maximum health and mana a dead member of the group gets up with: 1 to 100 on a Fallen Ally skill, 0 on any other.")]
        public int RevivePercent;
        [Min(0)]
        [Tooltip("The strength of the skill's effect on this level: a percent of its effect asset's modifiers and damage over time; above 0 on a skill with an effect, 100 on one without.")]
        public int EffectPowerPercent = 100;
        [Tooltip("A passive's: its stat changes on this level, naming level 1's stats in the same order.")]
        public List<StatModifierEntry> PassiveModifiers = new List<StatModifierEntry>();
    }
}
