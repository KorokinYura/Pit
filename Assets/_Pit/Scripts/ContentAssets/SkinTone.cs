using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A skin tone of the <see cref="AppearanceAsset"/>: the colour presentation tints the bare body with.</summary>
    [Serializable]
    public sealed class SkinTone
    {
        public string Key = string.Empty;
        [Tooltip("The name the character editor shows (a swatch's tooltip); empty shows the key, with a warning.")]
        public string DisplayName = string.Empty;
        public Color Color = Color.white;
    }
}
