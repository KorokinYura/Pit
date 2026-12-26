using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>The stamp that goes with whoever presses.</summary>
    internal struct LiveStamp
    {
        public PressedStamp Now;

        /// <summary>Where it last left a stamp behind, or began.</summary>
        public float2 Anchor;

        /// <summary>The seconds since then.</summary>
        public float SinceLeft;

        /// <summary>The last step it was there in.</summary>
        public uint Step;
    }
}
