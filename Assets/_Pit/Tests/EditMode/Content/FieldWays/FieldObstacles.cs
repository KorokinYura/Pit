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
        private readonly HashSet<int2> _crossings;
        private readonly HashSet<int2> _entrySide;

        public FieldObstacles(LocationDefinition field, LocationMap map)
        {
            _blocked = field.BlockedCells.ToHashSet();
            _water = _blocked.Where(cell => !map.Walls.HasTile(new Vector3Int(cell.x, cell.y, 0)) && map.Ground.GetTile(new Vector3Int(cell.x, cell.y, 0)) is MapTile { Water: WaterDepth.Deep }).ToHashSet();
            _fences = _blocked.Where(cell => map.Walls.GetTile(new Vector3Int(cell.x, cell.y, 0)) is { } tile && tile.name.StartsWith(FenceTiles)).ToHashSet();
            _loneTrees = _blocked.Where(cell => !_water.Contains(cell) && !_fences.Contains(cell) && IsAlone(cell)).ToHashSet();
            var cells = Enumerable.Range(0, field.Size.x * field.Size.y).Select(i => new int2(i % field.Size.x, i / field.Size.x)).ToList();
            _crossings = cells.Where(cell => !_blocked.Contains(cell) && map.Ground.GetTile(new Vector3Int(cell.x, cell.y, 0)) is MapTile { Water: not WaterDepth.None }).ToHashSet();
            var dry = cells.Where(cell => !_blocked.Contains(cell) && !_crossings.Contains(cell)).ToHashSet();
            _entrySide = PieceOf(dry, (int2)math.floor(field.EntryPosition));
            var stream = PieceOf(_water.Concat(_crossings).ToHashSet(), _crossings.First());
            StreamCells = CellsOf(ObstacleKind.Water).Where(stream.Contains).ToArray();
            PondCells = CellsOf(ObstacleKind.Water).Except(StreamCells).ToArray();
        }

        /// <summary>The deep water of the stream, which has fords and a bridge, in the order of the map.</summary>
        public int2[] StreamCells { get; }

        /// <summary>The deep water of the ponds, which nobody crosses.</summary>
        public int2[] PondCells { get; }

        /// <summary>
        /// The two cells lie on one bank of the stream: a way leads from one to the other over neither a ford nor the bridge. A cell in a
        /// ford or on the bridge is on both.
        /// </summary>
        public bool AreOnOneBank(int2 a, int2 b)
        {
            return _crossings.Contains(a) || _crossings.Contains(b) || _entrySide.Contains(a) == _entrySide.Contains(b);
        }

        public bool IsWater(int2 cell) => _water.Contains(cell);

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

        /// <summary>The cells joined to this one side by side.</summary>
        private HashSet<int2> PieceOf(HashSet<int2> cells, int2 start)
        {
            var piece = new HashSet<int2> { start };
            var open = new Queue<int2>(piece);
            while (open.Count > 0)
            {
                var cell = open.Dequeue();
                foreach (var step in new[] { new int2(1, 0), new int2(-1, 0), new int2(0, 1), new int2(0, -1) })
                {
                    if (cells.Contains(cell + step) && piece.Add(cell + step))
                    {
                        open.Enqueue(cell + step);
                    }
                }
            }

            return piece;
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
