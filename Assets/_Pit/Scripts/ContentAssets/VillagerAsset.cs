using System.Collections.Generic;
using Pit.Sim.Roster;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// A villager who walks in the hub's village (presentation only: never baked, the simulation never sees one), put
    /// together from the character art: a body, the hairstyle, beard and skin tone keys of the <see cref="AppearanceAsset"/>,
    /// and an outfit drawn on the gear layers as worn items are. Listed on the hub's <see cref="LocationAsset.Villagers"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Villager")]
    public sealed class VillagerAsset : ScriptableObject
    {
        public BodyType Body;
        [Tooltip("A hairstyle key of the appearance asset; drawn unless the outfit has a helmet-layer piece, which hides it as a helmet does.")]
        public string Hair = "";
        [Tooltip("A beard key of the appearance asset; empty for no beard.")]
        public string Beard = "";
        [Tooltip("A skin tone key of the appearance asset.")]
        public string Skin = "";
        [Tooltip("The pieces worn, one per slot.")]
        public List<VillagerGear> Outfit = new List<VillagerGear>();
    }
}
