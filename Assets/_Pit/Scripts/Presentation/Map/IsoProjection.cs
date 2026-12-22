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

        /// <summary>The local origin and the steps of the two local axes in the view, for mapping positions, moves and the screen tile.</summary>
        public ViewAxes Axes()
        {
            var origin = ToView(float2.zero);
            return new ViewAxes(origin, ToView(new float2(1f, 0f)) - origin, ToView(new float2(0f, 1f)) - origin);
        }

        /// <summary>The local position under a point of the view root's space.</summary>
        public float2 ToLocal(Vector3 viewPosition)
        {
            return ToLocalFromWorld(_scene.ViewRoot.TransformPoint(viewPosition));
        }

        private float2 ToLocalFromWorld(Vector3 worldPosition)
        {
            var grid = _scene.Grid;
            var cell = grid.LocalToCellInterpolated(grid.transform.InverseTransformPoint(worldPosition));
            return new float2(cell.x, cell.y);
        }
    }
}
