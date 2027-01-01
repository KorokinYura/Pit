using System;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A stat change an effect applies while it lasts, an item while it is equipped, or a set step while it is reached.</summary>
    [Serializable]
    public sealed class StatModifierEntry
    {
        public StatType Stat;
        [Tooltip("Added to the stat, in the stat's own unit: points for most; percent points for speeds, crit powers and Resistance; permille for crit chances (50 is 5%); tenths of a tile for ShotRange (10 is one tile); percent points of the final damage of its hits for DamageDealt (-50 is half of it); percent points of its heals' part from magic attack for HealDealt; percent of the magic attack for ShotMagic (60 adds 60% of it to a bow's own shot). HpRegen and ManaRegen are in whole points per regeneration step.")]
        public int Flat;
        public int Percent;
    }
}
