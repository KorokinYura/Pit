using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws a map's waters (<see cref="MapTile.Water"/>). Once per drawn map their cells leave the drawn Ground, what lies under
    /// them (<see cref="MapTile.Under"/>) taking their place, and each water becomes one mesh on the ground layer: a diamond for
    /// each of its cells and its bank's, with a small picture baked for it (<see cref="BakeWater"/>) that says how near the shore a
    /// point is and how shallow. The shader (Water.shader) makes the shore, the bank, the ripples and the rest from that, noise and
    /// the wind's clock, so nothing runs for it in a frame but the <see cref="Wind"/>. Which cells are a water:
    /// <see cref="WaterCells"/>. The prefab stays as painted; a map without water gets nothing.
    /// </summary>
    public sealed class WaterSurface
    {
        private const string ObjectName = "Waters";
        private const int Corners = 4;

        private readonly PresentationConfig _config;
        private readonly WaterCells _cells;
        private readonly Wind _wind;
        private readonly ViewDestroyer _destroyer;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.WaterSurface.Draw");
        private readonly ProfilerMarker _findMarker = new ProfilerMarker("Pit.WaterSurface.Find");
        private readonly ProfilerMarker _undersMarker = new ProfilerMarker("Pit.WaterSurface.PutUnders");
        private readonly ProfilerMarker _meshMarker = new ProfilerMarker("Pit.WaterSurface.Mesh");
        private readonly ProfilerMarker _finishMarker = new ProfilerMarker("Pit.WaterSurface.Finish");
        private readonly ProfilerMarker _waitMarker = new ProfilerMarker("Pit.WaterSurface.Wait");
        private readonly VertexAttributeDescriptor[] _layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3) };
        // One of each for every water of the drawn map.
        private readonly List<Texture2D> _pictures = new List<Texture2D>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Material> _materials = new List<Material>();
        // Until Finish: the jobs that bake the pictures, and the cells they read.
        private JobHandle _baking;
        private NativeArray<WaterCellKind> _kinds;

        public WaterSurface(PresentationConfig config, WaterCells cells, Wind wind, ViewDestroyer destroyer)
        {
            _config = config;
            _cells = cells;
            _wind = wind;
            _destroyer = destroyer;
        }

        /// <summary>
        /// Takes the waters of <paramref name="map"/>, a drawn instance (never a prefab), off its Ground: call once, after what
        /// reads the bare ground (<see cref="MeadowStrips"/>) and before the ground blends (<see cref="GroundBlend"/>), so what
        /// lies under the water does too. The pictures are still being baked when it returns: call <see cref="Finish"/> in the
        /// same frame, and leave the time between to other work. The waters of the map before go.
        /// </summary>
        public void Draw(LocationMap map)
        {
            using var scope = _drawMarker.Auto();
            Clear();
            if (!Find(map))
            {
                return;
            }

            _kinds = _cells.CopyKinds(Allocator.TempJob);
            for (int i = 0; i < _cells.Waters.Count; i++)
            {
                _baking = JobHandle.CombineDependencies(_baking, Bake(_cells.Waters[i]));
            }

            JobHandle.ScheduleBatchedJobs();
            PutUnders(map);
            var root = CreateObject(ObjectName, map.transform);
            for (int i = 0; i < _cells.Waters.Count; i++)
            {
                AddWater(i, root);
            }
        }

        /// <summary>
        /// Waits for the pictures of <see cref="Draw"/> and hands them to the graphics card: before the frame is drawn, as late as
        /// it may be. Does nothing on a map without water.
        /// </summary>
        public void Finish()
        {
            if (!_kinds.IsCreated)
            {
                return;
            }

            using var scope = _finishMarker.Auto();
            CompleteBaking();
            foreach (var picture in _pictures)
            {
                // Never read again: only the graphics card keeps it.
                picture.Apply(false, true);
            }
        }

        /// <summary>
        /// Whether a cell of the drawn map is shallow water, waded through, and how that looks. Allocates nothing.
        /// </summary>
        public bool TryGetShallow(int2 cell, out WaterLook look)
        {
            return _cells.TryGetShallow(cell, out look);
        }

        /// <summary>Destroys the drawn map's meshes and pictures and gives the materials back; the objects go with the map.</summary>
        public void Clear()
        {
            // The jobs write into the pictures.
            CompleteBaking();
            foreach (var mesh in _meshes)
            {
                _destroyer.Destroy(mesh);
            }

            foreach (var picture in _pictures)
            {
                _destroyer.Destroy(picture);
            }

            foreach (var material in _materials)
            {
                _wind.Release(material);
            }

            _meshes.Clear();
            _pictures.Clear();
            _materials.Clear();
            _cells.Clear();
        }

        private bool Find(LocationMap map)
        {
            using var scope = _findMarker.Auto();
            return _cells.Find(map);
        }

        private void PutUnders(LocationMap map)
        {
            using var scope = _undersMarker.Auto();
            _cells.PutUnders(map);
        }

        private void CompleteBaking()
        {
            if (!_kinds.IsCreated)
            {
                return;
            }

            using var scope = _waitMarker.Auto();
            _baking.Complete();
            _baking = default;
            _kinds.Dispose();
        }

        /// <summary>Starts baking a water's picture, one row of its cells after the other; nothing may touch it until <see cref="CompleteBaking"/>.</summary>
        private JobHandle Bake(Water water)
        {
            var size = water.End - water.First;
            var picture = new Texture2D(size.x * BakeWater.CellTexels, size.y * BakeWater.CellTexels, TextureFormat.RG16, false, true, true)
            {
                name = water.Look.name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _pictures.Add(picture);
            return new BakeWater
            {
                Cells = _kinds,
                Start = _cells.Start,
                Size = _cells.Size,
                First = water.First,
                Width = size.x,
                Edge = _config.WaterEdge,
                Texels = picture.GetPixelData<WaterTexel>(0),
            }.Schedule(size.y, 1);
        }

        private void AddWater(int index, GameObject root)
        {
            var water = _cells.Waters[index];
            var mesh = CreateMesh(index, water);
            var size = water.End - water.First;
            var material = _wind.CreateWaterMaterial(water.Look, _pictures[index], new Vector4(water.First.x, water.First.y, 1f / size.x, 1f / size.y));
            _materials.Add(material);
            var surface = CreateObject(water.Look.name, root.transform);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = _config.WaterOrder;
        }

        /// <summary>A diamond for each cell of a water and its bank. The shader finds a point's place in the picture by itself.</summary>
        private Mesh CreateMesh(int index, Water water)
        {
            using var scope = _meshMarker.Auto();
            float pixelsPerUnit = _config.ArtPixelsPerUnit;
            var data = Mesh.AllocateWritableMeshData(1);
            var written = data[0];
            int indexCount = water.CellCount * 6;
            written.SetVertexBufferParams(water.CellCount * Corners, _layout);
            written.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
            var corners = written.GetVertexData<float3>();
            var indices = written.GetIndexData<uint>();
            int diamond = 0;
            for (int y = water.First.y; y < water.End.y; y++)
            {
                for (int x = water.First.x; x < water.End.x; x++)
                {
                    if (_cells.IsOf(index, new int2(x, y)))
                    {
                        AddDiamond(corners, indices, diamond++, new int2(x, y), pixelsPerUnit);
                    }
                }
            }

            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            written.subMeshCount = 1;
            written.SetSubMesh(0, new SubMeshDescriptor(0, indexCount) { vertexCount = water.CellCount * Corners }, flags);
            var mesh = new Mesh { name = water.Look.name };
            _meshes.Add(mesh);
            Mesh.ApplyAndDisposeWritableMeshData(data, mesh, flags);
            var low = new float3(PlaceOf(new int2(water.First.x, water.End.y), pixelsPerUnit).x, PlaceOf(water.First, pixelsPerUnit).y, 0f);
            var high = new float3(PlaceOf(new int2(water.End.x, water.First.y), pixelsPerUnit).x, PlaceOf(water.End, pixelsPerUnit).y, 0f);
            mesh.bounds = new Bounds((low + high) * 0.5f, high - low);
            // Never changed again: only the graphics card keeps it.
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void AddDiamond(NativeArray<float3> corners, NativeArray<uint> indices, int diamond, int2 cell, float pixelsPerUnit)
        {
            int corner = diamond * Corners;
            corners[corner] = PlaceOf(cell, pixelsPerUnit);
            corners[corner + 1] = PlaceOf(cell + new int2(0, 1), pixelsPerUnit);
            corners[corner + 2] = PlaceOf(cell + 1, pixelsPerUnit);
            corners[corner + 3] = PlaceOf(cell + new int2(1, 0), pixelsPerUnit);
            int index = diamond * 6;
            indices[index] = (uint)corner;
            indices[index + 1] = (uint)corner + 1;
            indices[index + 2] = (uint)corner + 2;
            indices[index + 3] = (uint)corner;
            indices[index + 4] = (uint)corner + 2;
            indices[index + 5] = (uint)corner + 3;
        }

        /// <summary>Where a cell's lowest corner lies on the map (units).</summary>
        private float3 PlaceOf(int2 cell, float pixelsPerUnit)
        {
            return new float3((cell.x - cell.y) * PlaceClumps.CellAside, (cell.x + cell.y) * PlaceClumps.CellAbove, 0f) / pixelsPerUnit;
        }

        private GameObject CreateObject(string name, Transform parent)
        {
            var created = new GameObject(name);
            created.transform.SetParent(parent, false);
            return created;
        }
    }
}
