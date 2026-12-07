using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Converts between simulation positions local to a location (one unit per tile) and the view. A local position is
    /// the continuous cell coordinate of the isometric grid, so tile (i, j) has its center at (i + 0.5, j + 0.5).
    /// </summary>
    public sealed class IsoProjection
    {
        private readonly PresentationScene _scene;

        public IsoProjection(PresentationScene scene)
        {
            _scene = scene;
        }

        /// <summary>A local position in the view root's space.</summary>
        public Vector3 ToView(float2 localPosition)
        {
            var grid = _scene.Grid;
            var gridPosition = grid.CellToLocalInterpolated(new Vector3(localPosition.x, localPosition.y, 0f));
            return _scene.ViewRoot.InverseTransformPoint(grid.transform.TransformPoint(gridPosition));
        }

        /// <summary>
        /// The width in the view root's space of a ground circle with this local diameter (in tiles): the horizontal extent
        /// of its projected ellipse, the length of the projection's x row times the diameter.
        /// </summary>
        public float ToViewWidth(float localDiameter)
        {
            var axes = Axes();
            return localDiameter * math.sqrt(axes.AlongX.x * axes.AlongX.x + axes.AlongY.x * axes.AlongY.x);
        }

        /// <summary>The view steps of the two local axes, for mapping local moves and the screen tile.</summary>
        public ViewAxes Axes()
        {
            var origin = ToView(float2.zero);
            return new ViewAxes(ToView(new float2(1f, 0f)) - origin, ToView(new float2(0f, 1f)) - origin);
        }

        /// <summary>The local position under a point of the view root's space.</summary>
        public float2 ToLocal(Vector3 viewPosition)
        {
            return ToLocalFromWorld(_scene.ViewRoot.TransformPoint(viewPosition));
        }

        /// <summary>The normalized local direction that moves along a direction on the screen; zero for zero.</summary>
        public float2 ToLocalDirection(Vector2 screenDirection)
        {
            var camera = _scene.Camera.transform;
            var worldDirection = camera.right * screenDirection.x + camera.up * screenDirection.y;
            var origin = _scene.Grid.transform.position;
            return math.normalizesafe(ToLocalFromWorld(origin + worldDirection) - ToLocalFromWorld(origin));
        }

        private float2 ToLocalFromWorld(Vector3 worldPosition)
        {
            var grid = _scene.Grid;
            var cell = grid.LocalToCellInterpolated(grid.transform.InverseTransformPoint(worldPosition));
            return new float2(cell.x, cell.y);
        }
    }
}
