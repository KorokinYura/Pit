using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A hairstyle or a beard of the <see cref="AppearanceAsset"/>, and how it is drawn.</summary>
    [Serializable]
    public sealed class AppearanceOption
    {
        public string Key = string.Empty;
        [Tooltip("The name the character editor shows; empty shows the key, with a warning.")]
        public string DisplayName = string.Empty;
        [Tooltip("Drawn over the body on its own layer, in its own colors (no tint). Each clip has the bodies' frame count; its frame rate is not used (it plays the body's frames).")]
        public GearClips Look = new GearClips();
    }
}
