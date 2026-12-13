using System;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// One piece of a villager's outfit: the equipment slot whose layer it is drawn on (as a worn item of that slot is) and
    /// its look, held inline, so each villager keeps its own copy of the piece's clips and tint.
    /// </summary>
    [Serializable]
    public sealed class VillagerGear
    {
        [Tooltip("The slot whose layer draws the piece: Helmet, Armor, Boots and the others drawn on a character (not the jewelry).")]
        public EquipmentSlotKind Slot;
        [Tooltip("Its worn clips (and a cloak's over clips) and its tint, as an item's look; white draws the sprites as they are.")]
        public GearLook Look = new GearLook();
    }
}
