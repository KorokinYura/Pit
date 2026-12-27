using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// How a main-slot item is drawn on a character, each part for every set of held weapons it is worn in: its clips in its own
    /// slot, the clips of a one-handed weapon held in the off hand, a cloak's clips over the shoulders; a tint, and the trail its
    /// swing leaves.
    /// </summary>
    [Serializable]
    public sealed class GearLook
    {
        [Tooltip("Drawn in the item's own slot (a two-handed weapon, a shield, armor pieces and a cloak always; a one-handed weapon in the main hand); a cloak's on the layer behind the body. Each clip has the body's frame count; its frame rate is not used (gear plays the body's frames).")]
        public GearSets Worn = new GearSets();
        [Tooltip("Used only by a one-handed weapon held in the off hand. Each clip has the body's frame count; its frame rate is not used (gear plays the body's frames).")]
        public GearSets OffHand = new GearSets();
        [Tooltip("Used only by a cloak: the part over the shoulders, drawn on the second cloak layer over the armor; empty for every other item. Each clip has the body's frame count; its frame rate is not used (gear plays the body's frames).")]
        public GearSets Over = new GearSets();
        [Tooltip("Multiplies the gear's colors; white draws the sprites as they are.")]
        public Color Tint = Color.white;
        [Tooltip("The trail its swing leaves when it lands: Blade for a one-handed weapon, Wide for a two-handed one, None for everything that doesn't swing. A weapon that isn't drawn (no clips in the hand that holds it, or clips that don't fit the body) leaves none either.")]
        public SwingTrail Trail;
    }
}
