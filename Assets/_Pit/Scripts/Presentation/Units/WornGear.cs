using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>The clips and tint a gear layer shows; no clips: hidden.</summary>
    public readonly struct WornGear
    {
        public readonly GearClips? Clips;
        public readonly Color Tint;

        public WornGear(GearClips? clips, Color tint)
        {
            Clips = clips;
            Tint = tint;
        }
    }
}
