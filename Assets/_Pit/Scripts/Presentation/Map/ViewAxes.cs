using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The view place of the local origin and the view steps of the two local axes: the projection is affine, so a local
    /// position or move maps to the view through them without asking the grid. Read once per frame from <see cref="IsoProjection.Axes"/>.
    /// </summary>
    public readonly struct ViewAxes
    {
        /// <summary>The local origin in the view root's space.</summary>
        public readonly Vector3 Origin;

        /// <summary>The view move of one local tile along x.</summary>
        public readonly Vector2 AlongX;

        /// <summary>The view move of one local tile along y.</summary>
        public readonly Vector2 AlongY;

        public ViewAxes(Vector3 origin, Vector2 alongX, Vector2 alongY)
        {
            Origin = origin;
            AlongX = alongX;
            AlongY = alongY;
        }

        /// <summary>One screen tile in the view: a grid cell's width, from its left corner (local (0, 1)) to its right one (local (1, 0)).</summary>
        public float ScreenTile => AlongX.x - AlongY.x;

        /// <summary>
        /// A local position in the view root's space, as <see cref="IsoProjection.ToView"/> gives it, in plain arithmetic: for
        /// a sync that places every view every frame.
        /// </summary>
        public Vector3 PlaceOf(float2 localPosition) => Origin + (Vector3)ToView(localPosition);

        /// <summary>The local position under a place of the view root's space, the inverse of <see cref="PlaceOf"/>.</summary>
        public float2 ToLocal(Vector3 place)
        {
            var way = (Vector2)(place - Origin);
            float area = AlongX.x * AlongY.y - AlongY.x * AlongX.y;
            return new float2(way.x * AlongY.y - AlongY.x * way.y, AlongX.x * way.y - way.x * AlongX.y) / area;
        }

        /// <summary>The view move of a local move.</summary>
        public Vector2 ToView(float2 localStep) => localStep.x * AlongX + localStep.y * AlongY;
    }
}
