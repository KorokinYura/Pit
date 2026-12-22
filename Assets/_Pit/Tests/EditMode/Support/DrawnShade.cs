using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The darkness drawn over a map's ground, read back from its mesh: the alpha at each cell corner and the cells it covers.
    /// The corner (x, y) is the low end of the cell (x, y). Reading it checks that every vertex lies on a corner and none twice.
    /// </summary>
    public sealed class DrawnShade
    {
        private readonly Dictionary<int2, float> _alphas = new Dictionary<int2, float>();
        private readonly Dictionary<int2, List<int2>> _triangles = new Dictionary<int2, List<int2>>();

        public DrawnShade(LocationMap map)
        {
            var layer = map.transform.Find("EdgeShade");
            if (layer == null || !layer.TryGetComponent<MeshFilter>(out var filter))
            {
                return;
            }

            Mesh = filter.sharedMesh;
            Renderer = layer.GetComponent<MeshRenderer>();
            var vertices = Mesh.vertices;
            Colors = Mesh.colors;
            var corners = new int2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var cell = map.Ground.layoutGrid.LocalToCellInterpolated(vertices[i]);
                corners[i] = new int2(Mathf.RoundToInt(cell.x), Mathf.RoundToInt(cell.y));
                Assert.That(math.cmax(math.abs(new float2(cell.x, cell.y) - corners[i])), Is.LessThan(1e-3f), $"vertex {i} on a cell corner");
                Assert.That(_alphas.TryAdd(corners[i], Colors[i].a), Is.True, $"one vertex for the corner {corners[i]}, shared by its cells");
            }

            var triangles = Mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var (a, b, c) = (corners[triangles[i]], corners[triangles[i + 1]], corners[triangles[i + 2]]);
                var cell = math.min(math.min(a, b), c);
                if (!_triangles.TryGetValue(cell, out var own))
                {
                    own = new List<int2>();
                    _triangles.Add(cell, own);
                }

                own.Add(a);
                own.Add(b);
                own.Add(c);
            }
        }

        /// <summary>The shade's mesh; null when the map has none.</summary>
        public Mesh? Mesh { get; }

        public MeshRenderer? Renderer { get; }

        public Color[] Colors { get; } = System.Array.Empty<Color>();

        public IReadOnlyDictionary<int2, float> Alphas => _alphas;

        public IReadOnlyCollection<int2> Cells => _triangles.Keys;

        /// <summary>The alpha at a cell corner; 0 where nothing is drawn.</summary>
        public float At(int x, int y)
        {
            return _alphas.TryGetValue(new int2(x, y), out float alpha) ? alpha : 0f;
        }

        public bool Covers(Vector3Int cell)
        {
            return _triangles.ContainsKey(new int2(cell.x, cell.y));
        }

        /// <summary>Whether a cell is covered by the darkness alone, from corner to corner.</summary>
        public bool IsWhollyDark(Vector3Int cell)
        {
            return Covers(cell) && math.min(math.min(At(cell.x, cell.y), At(cell.x + 1, cell.y)), math.min(At(cell.x, cell.y + 1), At(cell.x + 1, cell.y + 1))) == 1f;
        }

        /// <summary>The corners of a cell's triangles, three by three.</summary>
        public IReadOnlyList<int2> TrianglesOf(int2 cell)
        {
            return _triangles[cell];
        }
    }
}
