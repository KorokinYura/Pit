using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The view steps of the two local axes: the projection is affine, so a local move maps to a view move through them
    /// without projecting two positions. Read once per frame from <see cref="IsoProjection.Axes"/>.
    /// </summary>
    public readonly struct ViewAxes
    {
        /// <summary>The view move of one local tile along x.</summary>
        public readonly Vector2 AlongX;

        /// <summary>The view move of one local tile along y.</summary>
        public readonly Vector2 AlongY;

        public ViewAxes(Vector2 alongX, Vector2 alongY)
        {
            AlongX = alongX;
            AlongY = alongY;
        }

        /// <summary>One screen tile in the view: a grid cell's width, from its left corner (local (0, 1)) to its right one (local (1, 0)).</summary>
        public float ScreenTile => AlongX.x - AlongY.x;

        /// <summary>The view move of a local move.</summary>
        public Vector2 ToView(float2 localStep) => localStep.x * AlongX + localStep.y * AlongY;
    }
}
