using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Pit.ContentAssets
{
    /// <summary>
    /// The options a character's look is made of; the game has one, listed in the catalog. Each option has a key that is
    /// never renamed (saves keep its id) and unique across every list; each hairstyle belongs to one body (Yura,
    /// 2026-12-18), each body's first hairstyle and the first skin tone are the defaults. No beard is not an entry: it is
    /// the default. Also how they are drawn (presentation only): the two bare bodies on one shared rig, so every piece of
    /// gear, hairstyle and beard is drawn once and would fit both (a hairstyle is worn only by its body), each hairstyle's
    /// and beard's clips, each skin tone's color.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Appearance")]
    public sealed class AppearanceAsset : ScriptableObject
    {
        [Tooltip("The bare male body a character with the male body is drawn with, for each set of held weapons. A missing or incomplete clip is drawn from PresentationConfig.FallbackLook.")]
        public BodySets MaleBody = new BodySets();
        [Tooltip("The bare female body: the same rig as the male body, so each clip has as many frames as the male body's.")]
        public BodySets FemaleBody = new BodySets();
        [Tooltip("The male body's hairstyles, worn by no female body. At least one; the first is the male body's default.")]
        [FormerlySerializedAs("Hairstyles")]
        public List<AppearanceOption> MaleHairstyles = new List<AppearanceOption>();
        [Tooltip("The female body's hairstyles, worn by no male body. At least one; the first is the female body's default. A key in both lists is refused.")]
        public List<AppearanceOption> FemaleHairstyles = new List<AppearanceOption>();
        [Tooltip("Male bodies only.")]
        public List<AppearanceOption> Beards = new List<AppearanceOption>();
        [Tooltip("At least one; the first is the default.")]
        public List<SkinTone> SkinTones = new List<SkinTone>();
        [Tooltip("The chance, in permille, that a look rolled for a hire without a chosen one (Quick start) has the female body.")]
        [Range(0, 1000)]
        public int FemaleChancePermille = 500;
        [Tooltip("The chance, in permille, that such a rolled look with the male body has a beard.")]
        [Range(0, 1000)]
        public int BeardChancePermille = 500;
        [Tooltip("The names the character editor draws a new male-bodied character's name from (presentation only, never baked).")]
        public List<string> MaleNames = new List<string>();
        [Tooltip("The names the character editor draws a new female-bodied character's name from (presentation only, never baked).")]
        public List<string> FemaleNames = new List<string>();
    }
}
