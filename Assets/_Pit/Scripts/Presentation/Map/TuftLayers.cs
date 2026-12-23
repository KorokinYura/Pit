using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws a map's short tufts of grass (<see cref="MapTile.IsTuft"/>) together: there are thousands of them, and each would cost
    /// a sprite of its own on Decor. Once per drawn map they leave the drawn Decor for one static mesh, "Tufts", under the map: a
    /// quad where the tilemap would draw each one, a submesh per tile. It lies on the ground layer at
    /// <see cref="PresentationConfig.TuftOrder"/>, over the floor and its blends and under everything that stands or lies on it.
    /// The submeshes are drawn one after another, by the tiles' names, the farthest tuft of each first. A submesh's material is
    /// the wind's (<see cref="Wind.CreateMaterial"/>), so the tufts sway as they would on Decor; a pixel never sways out of its
    /// quad, so the mesh's bounds hold it. A tuft keeps its place and color; a turned or mirrored one stays on Decor, since a
    /// shared material finds the foot only of upright sprites. The prefab stays as painted.
    /// </summary>
    public sealed class TuftLayers
    {
        private const string LayerName = "Tufts";

        private readonly PresentationConfig _config;
        private readonly Wind _wind;
        private readonly ViewDestroyer _destroyer;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.TuftLayers.Draw");
        // The drawn map's tuft tiles, each with how many cells it leaves Decor on.
        private readonly List<(MapTile Tile, int Count)> _tiles = new List<(MapTile, int)>();
        private readonly List<Material> _materials = new List<Material>();
        // The mesh's, filled once per drawn map; they only grow.
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();
        // The drawn Decor's cells, row by row (x first); only grows.
        private TileBase?[] _decor = Array.Empty<TileBase?>();
        private Mesh? _mesh;

        public TuftLayers(PresentationConfig config, Wind wind, ViewDestroyer destroyer)
        {
            _config = config;
            _wind = wind;
            _destroyer = destroyer;
        }

        /// <summary>
        /// Takes the tufts of <paramref name="map"/>, a drawn instance (never a prefab), off its Decor: call once, before what
        /// darkens Decor's tiles (<see cref="MapSurroundings"/>). The mesh of the map before goes.
        /// </summary>
        public void Draw(LocationMap map)
        {
            using var scope = _drawMarker.Auto();
            Clear();
            var bounds = map.Decor.cellBounds;
            var block = new BoundsInt(new Vector3Int(bounds.xMin, bounds.yMin, 0), new Vector3Int(bounds.size.x, bounds.size.y, 1));
            int cellCount = block.size.x * block.size.y;
            if (cellCount == 0)
            {
                return;
            }

            FindTufts(map.Decor, block, cellCount);
            if (_tiles.Count > 0)
            {
                Build(map, block, cellCount);
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_decor, 0, cellCount);
            _tiles.Clear();
        }

        /// <summary>Destroys the drawn map's mesh and gives its materials back; its object goes with the map.</summary>
        public void Clear()
        {
            _destroyer.Destroy(_mesh);
            _mesh = null;
            foreach (var material in _materials)
            {
                _wind.Release(material);
            }

            _materials.Clear();
        }

        /// <summary>Reads Decor, keeps only the cells of the tufts that move, and counts them by tile.</summary>
        private void FindTufts(Tilemap decor, BoundsInt block, int cellCount)
        {
            if (_decor.Length < cellCount)
            {
                _decor = new TileBase?[cellCount];
            }

            _tiles.Clear();
            decor.GetTilesBlockNonAlloc(block, _decor);
            for (int i = 0; i < cellCount; i++)
            {
                if (_decor[i] is MapTile { IsTuft: true } tile && decor.GetTransformMatrix(CellAt(block, i)).isIdentity)
                {
                    Count(tile);
                }
                else
                {
                    _decor[i] = null;
                }
            }

            // By name, so the same tuft is on top on every map and every visit.
            _tiles.Sort((a, b) => string.CompareOrdinal(a.Tile.name, b.Tile.name));
        }

        private void Count(MapTile tile)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                if (ReferenceEquals(_tiles[i].Tile, tile))
                {
                    _tiles[i] = (tile, _tiles[i].Count + 1);
                    return;
                }
            }

            _tiles.Add((tile, 1));
        }

        private void Build(LocationMap map, BoundsInt block, int cellCount)
        {
            int tufts = 0;
            foreach (var (_, count) in _tiles)
            {
                tufts += count;
            }

            _vertices.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();
            var cells = new Vector3Int[tufts];
            var starts = new int[_tiles.Count + 1];
            int found = 0;
            for (int i = 0; i < _tiles.Count; i++)
            {
                found = AddTufts(map.Decor, _tiles[i].Tile, block, cellCount, cells, found);
                starts[i + 1] = _triangles.Count;
                _materials.Add(_wind.CreateMaterial(_tiles[i].Tile.sprite));
            }

            // Read first: their colors go with them.
            map.Decor.SetTiles(cells, new TileBase[tufts]);
            _mesh = CreateMesh(starts);
            AddRenderer(map, _mesh);
        }

        /// <summary>Adds one tile's tufts, the farthest first, so a nearer one covers it; returns how many cells are filled then.</summary>
        private int AddTufts(Tilemap decor, MapTile tile, BoundsInt block, int cellCount, Vector3Int[] cells, int found)
        {
            // Each a copy from the engine.
            var corners = tile.sprite.vertices;
            var uvs = tile.sprite.uv;
            var triangles = tile.sprite.triangles;
            var anchor = decor.tileAnchor;
            // The cells backward: up the screen lie the greater x and y.
            for (int i = cellCount - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_decor[i], tile))
                {
                    continue;
                }

                var cell = CellAt(block, i);
                cells[found++] = cell;
                var foot = decor.CellToLocalInterpolated(cell + anchor);
                // A mesh's colors reach the shader as they are; a tilemap's are made linear on the way. As floats: in Individual
                // mode, as Decor is drawn, they aren't rounded to bytes (TuftPictureTests).
                var color = decor.GetColor(cell).linear;
                int first = _vertices.Count;
                for (int corner = 0; corner < corners.Length; corner++)
                {
                    _vertices.Add(foot + (Vector3)corners[corner]);
                    _uvs.Add(uvs[corner]);
                    _colors.Add(color);
                }

                foreach (ushort corner in triangles)
                {
                    _triangles.Add(first + corner);
                }
            }

            return found;
        }

        /// <summary>The mesh of what was added; submesh i has the triangles from <paramref name="starts"/>[i] to the next one's.</summary>
        private Mesh CreateMesh(int[] starts)
        {
            var mesh = new Mesh
            {
                name = LayerName,
                indexFormat = _vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.subMeshCount = starts.Length - 1;
            for (int i = 0; i < starts.Length - 1; i++)
            {
                mesh.SetTriangles(_triangles, starts[i], starts[i + 1] - starts[i], i, false);
            }

            mesh.RecalculateBounds();
            // Never changed again: only the graphics card keeps it.
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void AddRenderer(LocationMap map, Mesh mesh)
        {
            var layer = new GameObject(LayerName);
            layer.transform.SetParent(map.transform, false);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = _materials.ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = _config.TuftOrder;
        }

        private Vector3Int CellAt(BoundsInt block, int index)
        {
            return new Vector3Int(block.xMin + index % block.size.x, block.yMin + index / block.size.x, 0);
        }
    }
}
