using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The options a character's look is made of; the game has one, listed in the catalog. Each option has a key that is
    /// never renamed (saves keep its id); the first hairstyle and skin tone are the defaults. No beard is not an entry:
    /// it is the default. Also how they are drawn (presentation only): the two bare bodies on one shared rig, so every
    /// piece of gear, hairstyle and beard is drawn once and fits both, each hairstyle's and beard's clips, each skin
    /// tone's color.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Appearance")]
    public sealed class AppearanceAsset : ScriptableObject
    {
        [Tooltip("The bare male body a character with the male body is drawn with. A missing or incomplete clip is drawn from PresentationConfig.FallbackLook.")]
        public BodyLook MaleBody = new BodyLook();
        [Tooltip("The bare female body: the same rig as the male body, so each clip has as many frames as the male body's.")]
        public BodyLook FemaleBody = new BodyLook();
        [Tooltip("At least one; the first is the default.")]
        public List<AppearanceOption> Hairstyles = new List<AppearanceOption>();
        [Tooltip("Male bodies only.")]
        public List<AppearanceOption> Beards = new List<AppearanceOption>();
        [Tooltip("At least one; the first is the default.")]
        public List<SkinTone> SkinTones = new List<SkinTone>();
    }
}
