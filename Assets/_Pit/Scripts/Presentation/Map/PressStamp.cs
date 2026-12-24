using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The patch of tall grass somebody or something presses down, in the view root's space and units: an ellipse around its foot,
    /// drawn out toward the viewer. Nothing in it says that a unit made it.
    /// </summary>
    internal struct PressStamp
    {
        public StampKey Key;
        public float2 Foot;

        /// <summary>How far it reaches to each side, up the screen, and down it toward the viewer.</summary>
        public float HalfWidth;

        /// <inheritdoc cref="HalfWidth"/>
        public float Behind;

        /// <inheritdoc cref="HalfWidth"/>
        public float Before;

        /// <summary>How much farther it reaches toward the viewer, as a share of the height of the blades there: 1 where they would cover what is behind them.</summary>
        public float Blades;

        /// <summary>The share of its height a blade loses.</summary>
        public float Loss;

        /// <summary>
        /// Half the size of the place over the foot in which nothing of a blade is drawn, wherever it roots, for what lies under all grass;
        /// 0 for none. Its corners are round.
        /// </summary>
        public float2 Bare;

        /// <summary>How far above the foot the middle of the bare place is.</summary>
        public float BareAbove;
    }
}
