using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>
    /// What ends a side of a location past its map: a strip of scenery (the forest) that fades into darkness, or a wall (a
    /// hall's), with darkness right behind it. A location
    /// names one per side in its <see cref="LocationAsset.Edges"/>. Read by presentation only (its MapSurroundings), never
    /// baked and not in the catalog.
    /// </summary>
    [CreateAssetMenu(menuName = "Pit/Content/Map Edge")]
    public sealed class MapEdgeAsset : ScriptableObject
    {
        [Tooltip("How far past the location's outline the strip reaches (cells); it is dark at its end. The last cell's width gets no props.")]
        [Min(1)]
        public int Depth = 1;
        [Tooltip("The ground tile of the strip, blended into the map's as any ground; empty: only the darkness lies there.")]
        public MapTile? Ground;
        [Tooltip("What grows on the strip, each cell's prop picked by weight.")]
        public List<EdgeProp> Props = new List<EdgeProp>();
        [Tooltip("Tiles of the Walls layer, set one after another along the side, on the first cells past the map, and again from the first: a hall's wall. Counted by the cells' own x or y, from 0. An edge has these or props.")]
        public List<MapTile> Row = new List<MapTile>();
        [Tooltip("The tile of the Walls layer on the corner cell at the side's clockwise end, as the screen shows the map: the top corner for the top left side, the right one for the top right, the bottom one for the bottom right, the left one for the bottom left.")]
        public MapTile? Corner;
        [Tooltip("The share of the strip's cells that get a prop.")]
        [Range(0f, 1f)]
        public float Density;
        [Tooltip("Size of the stands (cells): each prop's weight is multiplied by a smooth noise of its own of this size, so there are more pines here, more leaf trees there.")]
        [Min(1f)]
        public float StandSize = 1f;
        [Tooltip("How far a prop may stand off its cell's center along each of the cell's axes (cells), so the strip doesn't show the grid's rows.")]
        [Range(0f, 0.5f)]
        public float PropShift;

        [Serializable]
        public sealed class EdgeProp
        {
            [Tooltip("A Walls tile: it sorts and turns see-through as the map's own trees do.")]
            public MapTile? Tile;
            [Min(0f)]
            public float Weight = 1f;
        }
    }
}
