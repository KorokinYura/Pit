using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// How a main-slot item is drawn on a character: its clips when worn in its own slot, the clips of a one-handed
    /// weapon held in the off hand (dual wield), and a tint.
    /// </summary>
    [Serializable]
    public sealed class GearLook
    {
        [Tooltip("Drawn in the item's own slot (a two-handed weapon, a shield and armor pieces always; a one-handed weapon in the main hand).")]
        public GearClips Worn = new GearClips();
        [Tooltip("Used only by a one-handed weapon held in the off hand.")]
        public GearClips OffHand = new GearClips();
        [Tooltip("Multiplies the gear's colors; white draws the sprites as they are.")]
        public Color Tint = Color.white;
    }
}
