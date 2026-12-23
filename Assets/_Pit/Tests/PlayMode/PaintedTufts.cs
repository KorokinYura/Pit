using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>The short tufts of a map, read off the prefab's Decor: the drawn map has them in one mesh (TuftLayers), which no longer knows their cells.</summary>
    public sealed class PaintedTufts
    {
        private readonly LocationMap _painted;

        public PaintedTufts(LocationMap painted)
        {
            _painted = painted;
        }

        /// <summary>How many of these cells have a tuft.</summary>
        public int CountOn(IEnumerable<int2> cells)
        {
            return cells.Count(cell => _painted.Decor.GetTile(new Vector3Int(cell.x, cell.y, 0)) is MapTile { IsTuft: true });
        }
    }
}
