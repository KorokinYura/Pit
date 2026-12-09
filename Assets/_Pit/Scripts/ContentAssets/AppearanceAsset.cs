using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The options a character's look is made of; the game has one, listed in the catalog. Each option has a key that is
    /// never renamed (saves keep its id); the first hairstyle and skin tone are the defaults. No beard is not an entry:
    /// it is the default. The looks of the options come with the presentation (New look Task 8b).
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Appearance")]
    public sealed class AppearanceAsset : ScriptableObject
    {
        [Tooltip("At least one; the first is the default.")]
        public List<AppearanceOption> Hairstyles = new List<AppearanceOption>();
        [Tooltip("Male bodies only.")]
        public List<AppearanceOption> Beards = new List<AppearanceOption>();
        [Tooltip("At least one; the first is the default.")]
        public List<SkinTone> SkinTones = new List<SkinTone>();
    }
}
