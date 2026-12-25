using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>What blocks the shipped field's cells, by the tiles painted there.</summary>
    public sealed class FieldObstacles
    {
        /// <summary>Of a rat and of a character: the body whose straight way is looked at.</summary>
        private const float BodyRadius = 0.3f;
        private const float LookStep = 0.1f;
        private const string FenceTiles = "fence_";
        private readonly HashSet<int2> _blocked;
        private readonly HashSet<int2> _water;
        private readonly HashSet<int2> _fences;
        private readonly HashSet<int2> _loneTrees;

        public FieldObstacles(LocationDefinition field, LocationMap map)
        {
            _blocked = field.BlockedCells.ToHashSet();
            _water = field.DeepWaterCells.ToHashSet();
            _fences = _blocked.Where(cell => map.Walls.GetTile(new Vector3Int(cell.x, cell.y, 0)) is { } tile && tile.name.StartsWith(FenceTiles)).ToHashSet();
            _loneTrees = _blocked.Where(cell => !_water.Contains(cell) && !_fences.Contains(cell) && IsAlone(cell)).ToHashSet();
        }

        /// <summary>The cells of one kind, in the order of the map.</summary>
        public int2[] CellsOf(ObstacleKind kind)
        {
            return _blocked.Where(cell => KindOf(cell) == kind).OrderBy(cell => cell.y).ThenBy(cell => cell.x).ToArray();
        }

        /// <summary>What a body on the straight line between the two cells would touch.</summary>
        public ObstacleKind Between(FieldPair pair)
        {
            var from = (float2)pair.From + 0.5f;
            var way = (float2)(pair.To - pair.From);
            float length = math.length(way);
            var ahead = way / length;
            var side = new float2(-ahead.y, ahead.x) * BodyRadius;
            var touched = new HashSet<int2>();
            for (float along = 0f; along <= length; along += LookStep)
            {
                for (int i = -1; i <= 1; i++)
                {
                    var cell = (int2)math.floor(from + ahead * along + side * i);
                    if (_blocked.Contains(cell))
                    {
                        touched.Add(cell);
                    }
                }
            }

            var kinds = touched.Select(KindOf).Distinct().ToList();
            if (kinds.Count == 0)
            {
                return ObstacleKind.None;
            }

            if (kinds.All(kind => kind == ObstacleKind.LoneTree || kind == ObstacleKind.Trees))
            {
                return touched.Count == 1 && kinds[0] == ObstacleKind.LoneTree ? ObstacleKind.LoneTree : ObstacleKind.Trees;
            }

            return kinds.Count == 1 ? kinds[0] : ObstacleKind.Mixed;
        }

        private ObstacleKind KindOf(int2 cell)
        {
            return _water.Contains(cell) ? ObstacleKind.Water
                : _fences.Contains(cell) ? ObstacleKind.Fence
                : _loneTrees.Contains(cell) ? ObstacleKind.LoneTree
                : ObstacleKind.Trees;
        }

        private bool IsAlone(int2 cell)
        {
            for (int i = 0; i < 9; i++)
            {
                if (i != 4 && _blocked.Contains(cell + new int2(i % 3 - 1, i / 3 - 1)))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
