using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.PlayMode
{
    /// <summary>The short tufts of a drawn map: they are not on its Decor but on tilemaps of their own (TuftLayers), drawn in a few chunks.</summary>
    public sealed class DrawnTufts
    {
        public DrawnTufts(LocationMap map)
        {
            Tilemaps = map.GetComponentsInChildren<Tilemap>().Where(HasTufts).ToList();
        }

        /// <summary>The tilemaps with a tuft on them.</summary>
        public IReadOnlyList<Tilemap> Tilemaps { get; }

        /// <summary>How many of these cells have a tuft.</summary>
        public int CountOn(IEnumerable<int2> cells)
        {
            return cells.Count(cell => Tilemaps.Any(tilemap => tilemap.GetTile(new Vector3Int(cell.x, cell.y, 0)) is MapTile { IsTuft: true }));
        }

        private bool HasTufts(Tilemap tilemap)
        {
            var used = new TileBase[tilemap.GetUsedTilesCount()];
            tilemap.GetUsedTilesNonAlloc(used);
            return used.Any(tile => tile is MapTile { IsTuft: true });
        }
    }
}
