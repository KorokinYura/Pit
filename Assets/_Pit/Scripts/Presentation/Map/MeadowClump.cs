using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>One clump of a meadow, in art pixels of its map.</summary>
    internal struct MeadowClump
    {
        /// <summary>The middle of its lowest row of pixels.</summary>
        public int2 Foot;

        /// <summary>Its index in the meadow's sprites.</summary>
        public int Sprite;

        /// <summary>The height it is drawn at.</summary>
        public int Height;

        /// <summary>Linear, as the shader takes it.</summary>
        public Color32 Tint;
    }
}
