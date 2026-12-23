using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The darkness over the ground past a drawn map's outline: one mesh with a quad per covered cell, its corners shared with
    /// the cells beside it and each as dark as its own distance past the outline makes it, so the shade runs on smoothly over
    /// open ground. <see cref="MapSurroundings"/> says which cells: <see cref="Begin"/>, <see cref="Cover"/> for each, then
    /// <see cref="Build"/>. Built once per drawn map; the next <see cref="Begin"/> or <see cref="Clear"/> destroys the mesh. The buffers only grow.
    /// </summary>
    public sealed class EdgeShade
    {
        private const string LayerName = "EdgeShade";
        // Two triangles.
        private const int IndicesPerCell = 6;

        private readonly PresentationConfig _config;
        private readonly ViewDestroyer _destroyer;
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();
        // Each cell corner's vertex plus one, 0 without one, row by row from _firstCorner on.
        private int[] _corners = Array.Empty<int>();
        private int2 _firstCorner;
        private int _cornersPerRow;
        private LocationEdges _edges = null!;
        private MapOutline _outline;
        private int2 _size;
        private Vector3 _origin;
        private Vector3 _stepX;
        private Vector3 _stepY;
        private Color _darkness;
        private Mesh? _mesh;

        public EdgeShade(PresentationConfig config, ViewDestroyer destroyer)
        {
            _config = config;
            _destroyer = destroyer;
        }

        /// <summary>
        /// Starts the shade of a map of this size, in place of the one before; its cells lie at most <paramref name="reach"/>
        /// cells off the map.
        /// </summary>
        public void Begin(LocationMap map, LocationEdges edges, MapOutline outline, int2 size, int reach)
        {
            Clear();
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();
            _edges = edges;
            _outline = outline;
            _size = size;
            _firstCorner = -reach;
            _cornersPerRow = size.x + 2 * reach + 1;
            int count = _cornersPerRow * (size.y + 2 * reach + 1);
            if (_corners.Length < count)
            {
                _corners = new int[count];
            }
            else
            {
                Array.Clear(_corners, 0, count);
            }

            Reserve(size, reach);
            _origin = map.Ground.CellToLocal(Vector3Int.zero);
            _stepX = map.Ground.CellToLocal(Vector3Int.right) - _origin;
            _stepY = map.Ground.CellToLocal(Vector3Int.up) - _origin;
            // A mesh's colors reach the shader as they are, and the project blends in linear color.
            _darkness = _config.EdgeDarkness.linear;
        }

        /// <summary>
        /// How dark it is this far past the outline, 0 to 1: nothing inside it, then the config's curve over the edge's depth;
        /// nothing on an edge of a single cell, everything past the depth and on a side without an edge.
        /// </summary>
        public float FadeAt(MapEdgeAsset? edge, float distance)
        {
            if (distance <= 0f)
            {
                return 0f;
            }

            if (edge == null || distance > edge.Depth)
            {
                return 1f;
            }

            return edge.Depth <= 1 ? 0f : Mathf.Clamp01(_config.EdgeFade.Evaluate(distance / edge.Depth));
        }

        /// <summary>Covers a cell, or nothing when it lies wholly inside the outline.</summary>
        public void Cover(int2 cell)
        {
            var right = cell + new int2(1, 0);
            var up = cell + new int2(0, 1);
            var far = cell + 1;
            if (_outline.Distance(cell) <= 0f && _outline.Distance(right) <= 0f && _outline.Distance(up) <= 0f && _outline.Distance(far) <= 0f)
            {
                return;
            }

            int a = VertexAt(cell);
            int b = VertexAt(right);
            int c = VertexAt(far);
            int d = VertexAt(up);
            // Split between the corners most alike, so along the arc: across it the splits would show as a zigzag.
            if (math.abs(_colors[a].a - _colors[c].a) <= math.abs(_colors[b].a - _colors[d].a))
            {
                AddTriangle(a, d, c);
                AddTriangle(a, c, b);
            }
            else
            {
                AddTriangle(a, d, b);
                AddTriangle(d, c, b);
            }
        }

        /// <summary>Draws the covered cells onto the map, over its ground and the ground's blends; no object without any.</summary>
        public void Build(LocationMap map)
        {
            if (_triangles.Count == 0)
            {
                return;
            }

            var mesh = new Mesh { name = LayerName };
            _mesh = mesh;
            mesh.indexFormat = _vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetColors(_colors);
            // With the bounds the camera culls by. The shade is a ring round the map, so they hold all of it: it is never left out.
            mesh.SetTriangles(_triangles, 0, true);
            var layer = new GameObject(LayerName);
            layer.transform.SetParent(map.transform, false);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _config.EdgeShadeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = _config.EdgeShadeOrder;
        }

        /// <summary>Destroys the drawn map's mesh; its object goes with the map.</summary>
        public void Clear()
        {
            _destroyer.Destroy(_mesh);
            _mesh = null;
        }

        /// <summary>
        /// Room for every cell that can be covered, so that the first map doesn't grow the lists by doubling: those off the map
        /// and, in each of its corners, the square the outline's arc lies in.
        /// </summary>
        private void Reserve(int2 size, int reach)
        {
            int cut = Mathf.CeilToInt(_outline.LargestRadius);
            var outer = size + 2 * reach;
            int cells = outer.x * outer.y - size.x * size.y + 4 * cut * cut;
            // A ring of cells has as many corners as cells and one more for each cell's length of its two borders.
            int corners = cells + math.csum(outer) + math.csum(size);
            Grow(_vertices, corners);
            Grow(_colors, corners);
            Grow(_triangles, IndicesPerCell * cells);
        }

        private void Grow<T>(List<T> list, int count)
        {
            if (list.Capacity < count)
            {
                list.Capacity = count;
            }
        }

        private int VertexAt(int2 corner)
        {
            var place = corner - _firstCorner;
            ref int known = ref _corners[place.y * _cornersPerRow + place.x];
            if (known == 0)
            {
                _vertices.Add(_origin + corner.x * _stepX + corner.y * _stepY);
                var color = _darkness;
                color.a = FadeAt(_edges.EdgeAt(corner, _size), _outline.Distance(corner));
                _colors.Add(color);
                known = _vertices.Count;
            }

            return known - 1;
        }

        private void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }
    }
}
