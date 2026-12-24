using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// How a water looks (Living world M3): a ground <see cref="MapTile"/> with a <see cref="MapTile.Water"/> depth names it, one
    /// look for its deep, shallow and covered tiles. Touching cells of one look are one water. A new location's water is a new
    /// look and its tiles, no code.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Water Look")]
    public sealed class WaterLook : ScriptableObject
    {
        /// <summary>How many <see cref="Tones"/> a look has.</summary>
        public const int ToneCount = 8;

        [Tooltip("Exactly eight colors, the darkest first: what the far bank throws on the water, the deep, the shallower water, the crests of the ripples.")]
        public Color[] Tones = new Color[ToneCount];

        [Tooltip("The small lights on the highest crests.")]
        public Color Glint;

        [Tooltip("The foam that breathes along the shore.")]
        public Color Foam;

        [Tooltip("How fast the ripples run, times the speed the wind gives every water (PresentationConfig.WaterCalmSpeed and WaterWindSpeed).")]
        [Range(0f, 3f)]
        public float RippleSpeed = 1f;

        [Tooltip("How much of the bed shows through where the water is shallow; the deep never shows it.")]
        [Range(0f, 1f)]
        public float Clearness;

        private void OnValidate()
        {
            Array.Resize(ref Tones, ToneCount);
        }
    }
}
