using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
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
        private const MeshUpdateFlags MeshFlags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        private readonly PresentationConfig _config;
        private readonly WaterCells _cells;
        private readonly Wind _wind;
        private readonly ViewDestroyer _destroyer;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.WaterSurface.Draw");
        private readonly ProfilerMarker _findMarker = new ProfilerMarker("Pit.WaterSurface.Find");
        private readonly ProfilerMarker _bakeMarker = new ProfilerMarker("Pit.WaterSurface.Bake");
        private readonly ProfilerMarker _meshMarker = new ProfilerMarker("Pit.WaterSurface.Mesh");
        private readonly ProfilerMarker _objectsMarker = new ProfilerMarker("Pit.WaterSurface.Objects");
        private readonly ProfilerMarker _finishMarker = new ProfilerMarker("Pit.WaterSurface.Finish");
        private readonly ProfilerMarker _waitMarker = new ProfilerMarker("Pit.WaterSurface.Wait");
        private readonly VertexAttributeDescriptor[] _layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3) };
        // One of each for every water of the drawn map.
        private readonly List<Texture2D> _pictures = new List<Texture2D>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Material> _materials = new List<Material>();
        // Until Finish: the jobs that bake the pictures and build the meshes, the cells they read, and the meshes' memory.
        private JobHandle _baking;
        private NativeArray<WaterCellKind> _kinds;
        private NativeArray<int> _numbers;
        private Mesh.MeshDataArray _built;

        public WaterSurface(PresentationConfig config, WaterCells cells, Wind wind, ViewDestroyer destroyer)
        {
            _config = config;
            _cells = cells;
            _wind = wind;
            _destroyer = destroyer;
        }

        /// <summary>
        /// Draws the waters of <paramref name="map"/>, a drawn instance (never a prefab), and puts what lies under them in their
        /// place in <paramref name="ground"/>, its tiles: call once. The pictures and the meshes are still being made when it returns:
        /// call <see cref="Finish"/> in the same frame, and leave the time between to other work. The waters of the map before go.
        /// </summary>
        public void Draw(LocationMap map, GroundTiles ground)
        {
            using var scope = _drawMarker.Auto();
            Clear();
            if (!Find(ground))
            {
                return;
            }

            _cells.PutUnders(ground);
            StartBaking();
            StartMeshes();
            AddWaters(map);
            JobHandle.ScheduleBatchedJobs();
        }

        /// <summary>
        /// Waits for the pictures and the meshes of <see cref="Draw"/> and hands them to the graphics card: before the frame is
        /// drawn, as late as it may be. Does nothing on a map without water.
        /// </summary>
        public void Finish()
        {
            if (!_kinds.IsCreated)
            {
                return;
            }

            using var scope = _finishMarker.Auto();
            Complete();
            Mesh.ApplyAndDisposeWritableMeshData(_built, _meshes, MeshFlags);
            LetGo();
            foreach (var mesh in _meshes)
            {
                // Never changed again: only the graphics card keeps it.
                mesh.UploadMeshData(true);
            }

            foreach (var picture in _pictures)
            {
                // Still read: where water is drawn (IsDrawnAt).
                picture.Apply(false, false);
            }
        }

        /// <summary>
        /// Whether a cell of the drawn map is shallow water, waded through, and how that looks. Allocates nothing.
        /// </summary>
        public bool TryGetShallow(int2 cell, out WaterLook look)
        {
            return _cells.TryGetShallow(cell, out look);
        }

        /// <summary>The same of a place, local to the location: the one rule for whatever is drawn at feet, by where they are drawn.</summary>
        public bool TryGetShallow(float2 place, out WaterLook look)
        {
            return TryGetShallow((int2)math.floor(place), out look);
        }

        /// <summary>
        /// Whether water is drawn at a place, local to the location, in the picture the shader has: a cell of water at the shore is
        /// partly land, and under the far shore stands the bank; nor under a deck. Without the finest noise, a pixel or two; never before
        /// <see cref="Finish"/>. Allocates nothing.
        /// </summary>
        public bool IsDrawnAt(float2 place)
        {
            // Straight up the screen both axes go on alike.
            float bank = _config.WaterEdge.BankHeight * 0.5f / PlaceClumps.CellAbove;
            return !_kinds.IsCreated && !_cells.IsCovered((int2)math.floor(place)) && IsWet(place) && IsWet(place + bank);
        }

        /// <summary>Whether the drawn map has shallows at all.</summary>
        public bool HasShallow => _cells.HasShallow;

        /// <summary>
        /// The color a look's shallows have for the most part, as Water.shader draws them: their tone with the bed through it, as far as
        /// the look is clear. For what is drawn over them and must not stand out.
        /// </summary>
        public Color ColorOfShallows(WaterLook look)
        {
            return Color.Lerp(look.Tones[_config.ShallowTone], _config.BedColor, look.Clearness);
        }

        /// <summary>Destroys the drawn map's meshes and pictures and gives the materials back; the objects go with the map.</summary>
        public void Clear()
        {
            if (_kinds.IsCreated)
            {
                // The jobs write into the pictures, and nobody will take the meshes.
                Complete();
                _built.Dispose();
                LetGo();
            }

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

        /// <summary>By the baked share of water at a place, as the shader takes it.</summary>
        private bool IsWet(float2 place)
        {
            int number = _cells.NumberAt((int2)math.floor(place));
            if (number == 0)
            {
                return false;
            }

            var picture = _pictures[number - 1];
            var texel = (int2)math.floor((place - _cells.Waters[number - 1].First) * BakeWater.CellTexels);
            return picture.GetPixelData<WaterTexel>(0)[texel.y * picture.width + texel.x].Water > byte.MaxValue / 2;
        }

        private bool Find(GroundTiles ground)
        {
            using var scope = _findMarker.Auto();
            return _cells.Find(ground);
        }

        private void StartBaking()
        {
            using var scope = _bakeMarker.Auto();
            _kinds = _cells.CopyKinds(Allocator.TempJob);
            foreach (var water in _cells.Waters)
            {
                _baking = JobHandle.CombineDependencies(_baking, Bake(water));
            }
        }

        private void Complete()
        {
            using var scope = _waitMarker.Auto();
            _baking.Complete();
        }

        /// <summary>Of what the jobs worked with; their meshes' memory went before.</summary>
        private void LetGo()
        {
            _baking = default;
            _built = default;
            _kinds.Dispose();
            _numbers.Dispose();
        }

        /// <summary>Starts baking a water's picture, one row of its cells after the other; nothing may touch it until <see cref="Complete"/>.</summary>
        private JobHandle Bake(Water water)
        {
            var size = water.End - water.First;
            // Nothing to hand to the graphics card before the bake is done.
            const TextureCreationFlags flags = TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate;
            var picture = new Texture2D(size.x * BakeWater.CellTexels, size.y * BakeWater.CellTexels, GraphicsFormat.R8G8_UNorm, flags)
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

        private void AddWaters(LocationMap map)
        {
            using var scope = _objectsMarker.Auto();
            var root = CreateObject(ObjectName, map.transform);
            for (int i = 0; i < _cells.Waters.Count; i++)
            {
                AddWater(i, root);
            }
        }

        private void AddWater(int index, GameObject root)
        {
            var water = _cells.Waters[index];
            var size = water.End - water.First;
            var material = _wind.CreateWaterMaterial(water.Look, _pictures[index], new Vector4(water.First.x, water.First.y, 1f / size.x, 1f / size.y));
            _materials.Add(material);
            var surface = CreateObject(water.Look.name, root.transform);
            surface.AddComponent<MeshFilter>().sharedMesh = _meshes[index];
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

        /// <summary>Starts building the waters' meshes, a job each; they are empty until <see cref="Finish"/>.</summary>
        private void StartMeshes()
        {
            using var scope = _meshMarker.Auto();
            _numbers = _cells.CopyNumbers(Allocator.TempJob);
            _built = Mesh.AllocateWritableMeshData(_cells.Waters.Count);
            for (int i = 0; i < _cells.Waters.Count; i++)
            {
                var water = _cells.Waters[i];
                int cornerCount = water.CellCount * BuildWaterMesh.Corners;
                int indexCount = water.CellCount * BuildWaterMesh.Indices;
                var data = _built[i];
                data.SetVertexBufferParams(cornerCount, _layout);
                data.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
                data.subMeshCount = 1;
                data.SetSubMesh(0, new SubMeshDescriptor(0, indexCount) { vertexCount = cornerCount }, MeshFlags);
                var build = new BuildWaterMesh
                {
                    Numbers = _numbers,
                    Start = _cells.Start,
                    Width = _cells.Size.x,
                    Number = i + 1,
                    First = water.First,
                    End = water.End,
                    PixelsPerUnit = _config.ArtPixelsPerUnit,
                    Places = data.GetVertexData<float3>(),
                    Order = data.GetIndexData<uint>(),
                };
                _baking = JobHandle.CombineDependencies(_baking, build.Schedule());
                var low = new float3(build.PlaceOf(new int2(water.First.x, water.End.y)).x, build.PlaceOf(water.First).y, 0f);
                var high = new float3(build.PlaceOf(new int2(water.End.x, water.First.y)).x, build.PlaceOf(water.End).y, 0f);
                _meshes.Add(new Mesh { name = water.Look.name, bounds = new Bounds((low + high) * 0.5f, high - low) });
            }
        }

        private GameObject CreateObject(string name, Transform parent)
        {
            var created = new GameObject(name);
            created.transform.SetParent(parent, false);
            return created;
        }
    }
}
