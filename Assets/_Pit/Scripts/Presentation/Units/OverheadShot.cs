using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>One shot that waits over a view's head, and the values last written to it (<see cref="OverheadShots"/>).</summary>
    public sealed class OverheadShot
    {
        public OverheadShot(SpriteRenderer renderer)
        {
            Renderer = renderer;
        }

        public SpriteRenderer Renderer { get; }

        /// <summary>The frame it shows; null while it is away.</summary>
        public Sprite? Sprite { get; set; }

        /// <summary>When it begins to grow into its place, in the presentation's (scaled) seconds; it is away until then.</summary>
        public float GrowsAt { get; set; }

        /// <summary>The tick its last known launch lets it be back in; 0 when none is known.</summary>
        public uint BackTick { get; set; }
    }
}
