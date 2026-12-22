using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>The clips and tint a gear layer shows (no clips: hidden) and the trail the item leaves when it is swung.</summary>
    public readonly struct WornGear
    {
        public readonly GearClips? Clips;
        public readonly Color Tint;
        public readonly SwingTrail Trail;

        public WornGear(GearClips? clips, Color tint, SwingTrail trail = SwingTrail.None)
        {
            Clips = clips;
            Tint = tint;
            Trail = trail;
        }
    }
}
