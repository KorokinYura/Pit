using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// How a location ends past its map: an edge for each side as seen on the screen, the rounding of its corners and the
    /// roads that leave it. Read by presentation only; the converter refuses nothing here and the blob holds none of it.
    /// </summary>
    [Serializable]
    public sealed class LocationEdges
    {
        [Tooltip("Past the map's last y. Empty on any side: darkness from the outline on.")]
        public MapEdgeAsset? TopLeft;
        [Tooltip("Past the map's last x.")]
        public MapEdgeAsset? TopRight;
        [Tooltip("Past y = 0.")]
        public MapEdgeAsset? BottomRight;
        [Tooltip("Past x = 0.")]
        public MapEdgeAsset? BottomLeft;
        [Tooltip("Radius of the left and the right corner on the screen (cells); 0 keeps them sharp.")]
        [Min(0f)]
        public float SideRadius;
        [Tooltip("Radius of the top and the bottom corner on the screen (cells); 0 keeps them sharp.")]
        [Min(0f)]
        public float EndRadius;
        [Tooltip("The cells where a road leaves the map, one entry per cell of its width.")]
        public List<LeavingRoad> Roads = new List<LeavingRoad>();

        /// <summary>The rounded outline of the location's map of this size.</summary>
        public MapOutline OutlineOf(int2 size)
        {
            return new MapOutline(size, SideRadius, EndRadius);
        }

        [Serializable]
        public struct LeavingRoad
        {
            [Tooltip("A road cell at the map's end.")]
            public int2 Cell;
            [Tooltip("The way the cell's ground tile goes on from there, cell by cell, into the dark.")]
            public int2 Step;
        }
    }
}
