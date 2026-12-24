using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws a map's tall grass and wheat (<see cref="MapTile.Clumps"/>): some twenty thousand clumps, far too many for a sprite
    /// each. A meadow, a group of touching cells, is drawn in strips: one mesh for all of its clumps whose feet stand in one band
    /// across the screen, sorted among the units by the band's place, so a unit is behind the grass before it and before the
    /// grass behind it. The bands are cut by the height on the screen, not by lines of cells: neighboring lines overlap in
    /// height, and a farther row would cover a nearer one.
    /// Once per drawn map <see cref="Draw"/> takes the cells off Decor and puts the soil of what is sown on Ground; the prefab stays as painted.
    /// A band's mesh is made when it first comes near the screen (<see cref="Sync"/>), for each of the two band heights
    /// (<see cref="PresentationConfig.GrassWideZoom"/>) by itself, and stays until the map goes. All share one material
    /// (<see cref="Wind.CreateGrassMaterial"/>). Which cells are a meadow: <see cref="MeadowFinder"/>; where clumps stand and how
    /// high: <see cref="PlaceClumps"/>.
    /// </summary>
    public sealed class MeadowStrips
    {
        private readonly PresentationConfig _config;
        private readonly PresentationScene _scene;
        private readonly Wind _wind;
        private readonly MeadowFinder _finder;
        private readonly ViewDestroyer _destroyer;
        // Instance fields (static is kept for const); a profiler recorder finds the markers by their names.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.MeadowStrips.Draw");
        private readonly ProfilerMarker _buildMarker = new ProfilerMarker("Pit.MeadowStrips.Build");
        // As FillStrips.Corner.
        private readonly VertexAttributeDescriptor[] _layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 2),
        };
        private readonly List<Meadow> _meadows = new List<Meadow>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private Transform? _root;
        private Material? _material;
        private bool _isWide;
        // Until the first Sync of a drawn map: the camera still stands where it was on the last one.
        private bool _isNew;
        // Whether the last frame had a tick, so nothing was built ahead in it.
        private bool _hasWaited;

        public MeadowStrips(PresentationConfig config, PresentationScene scene, Wind wind, MeadowFinder finder, ViewDestroyer destroyer)
        {
            _config = config;
            _scene = scene;
            _wind = wind;
            _finder = finder;
            _destroyer = destroyer;
        }

        /// <summary>Whether the last <see cref="Sync"/> found nothing left to build, on the screen or near it (for tests).</summary>
        internal bool IsSettled { get; private set; }

        /// <summary>
        /// Takes the meadows of <paramref name="map"/>, a drawn instance (never a prefab), off its Decor: call once, after what
        /// darkens Decor's tiles past the outline (<see cref="MapSurroundings"/>) and before the ground blends
        /// (<see cref="GroundBlend"/>). The strips of the map before go.
        /// </summary>
        public void Draw(LocationMap map)
        {
            using var scope = _drawMarker.Auto();
            Clear();
            var cells = new List<Vector3Int>();
            var soilCells = new List<Vector3Int>();
            var soils = new List<TileBase>();
            _finder.Find(map, _meadows, cells, soilCells, soils);
            if (_meadows.Count == 0)
            {
                return;
            }

            map.Decor.SetTiles(cells.ToArray(), new TileBase[cells.Count]);
            map.Ground.SetTiles(soilCells.ToArray(), soils.ToArray());
            _material = _wind.CreateGrassMaterial(_meadows[0].Low.Clumps[0].texture);
            _root = CreateObject("Meadows", map.transform).transform;
            _isNew = true;
        }

        /// <summary>
        /// Shows the strips of the camera's zoom. The bands with grass on the screen are built at once; those within a screen of it
        /// ahead, a few of one meadow a frame (<see cref="PresentationConfig.GrassAheadBands"/>), in the height shown now before the
        /// other one, the nearest first. The screen is the one at the frame's end (<see cref="PresentationScene.NextScreenRect"/>).
        /// Call every frame, after the camera's target and zoom are the frame's. Allocates nothing when nothing is built.
        /// </summary>
        /// <param name="isTickFrame">The simulation ticked in this frame. Such frames are the longest ones: nothing is built ahead in one, but never twice in a row.</param>
        public void Sync(bool isTickFrame)
        {
            if (_meadows.Count == 0)
            {
                IsSettled = true;
                return;
            }

            bool isWide = _scene.FollowCamera.Lens.OrthographicSize >= _config.GrassWideZoom;
            if (isWide != _isWide)
            {
                _isWide = isWide;
                foreach (var meadow in _meadows)
                {
                    meadow.Show(isWide);
                }
            }

            // Where the camera goes in this frame: a gliding one shows many cells more at its end.
            var screen = _scene.NextScreenRect(_isNew, Time.deltaTime);
            _isNew = false;
            // The camera's shake may go over from one side to the other.
            float shake = 2f * _config.ShakePixels / _config.ArtPixelsPerUnit;
            screen.min -= shake * Vector2.one;
            screen.max += shake * Vector2.one;
            _hasWaited = isTickFrame && !_hasWaited;
            bool hasBuilt = BuildOnScreen(screen);
            if (!hasBuilt && !_hasWaited)
            {
                hasBuilt = BuildNext(screen, _isWide) || BuildNext(screen, !_isWide);
            }

            IsSettled = !hasBuilt && !_hasWaited;
        }

        /// <summary>The height of the highest blades of the meadows an area of the view root's space touches (units); 0 without one there.</summary>
        public float HighestIn(Rect area)
        {
            float highest = 0f;
            foreach (var meadow in _meadows)
            {
                if (meadow.Highest > highest && meadow.View.Overlaps(area))
                {
                    highest = meadow.Highest;
                }
            }

            return highest;
        }

        /// <summary>Lists where the drawn map's meadows stand, built or not, in place of what was in the list. Allocates nothing once the list has room.</summary>
        internal void ListAreas(NativeList<MeadowArea> areas)
        {
            areas.Clear();
            foreach (var meadow in _meadows)
            {
                areas.Add(new MeadowArea { Low = meadow.View.min, High = meadow.View.max, Highest = meadow.Highest });
            }
        }

        /// <summary>Destroys the drawn map's meshes and gives the material back; the objects go with the map.</summary>
        public void Clear()
        {
            foreach (var mesh in _meshes)
            {
                _destroyer.Destroy(mesh);
            }

            _meshes.Clear();
            _meadows.Clear();
            _root = null;
            _hasWaited = false;
            if (_material != null)
            {
                _wind.Release(_material);
            }

            _material = null;
        }

        /// <summary>Builds what the screen shows and isn't there yet; false when nothing was missing.</summary>
        private bool BuildOnScreen(Rect screen)
        {
            bool isBuilt = false;
            foreach (var meadow in _meadows)
            {
                var bands = meadow.BandsOf(_isWide);
                // Its cells are only looked at when something is missing, so a steady frame costs nothing.
                if (!meadow.TryFindRows(screen, out int firstRow, out int endRow) || !bands.TryFindMissing(firstRow, endRow, out _, out _)
                    || !meadow.TryNarrow(screen, ref firstRow, ref endRow))
                {
                    continue;
                }

                while (bands.TryFindMissing(firstRow, endRow, out int first, out int end))
                {
                    Build(meadow, bands, first, end);
                    isBuilt = true;
                }
            }

            return isBuilt;
        }

        /// <summary>
        /// Builds the next of what may be shown soon: a few bands of one height of one meadow within a screen of the screen, those
        /// nearest to it of all; false when none is missing there.
        /// </summary>
        private bool BuildNext(Rect screen, bool isWide)
        {
            var around = new Rect(screen.min - screen.size, 3f * screen.size);
            Meadow? next = null;
            int nextFirst = 0;
            int nextEnd = 0;
            float nextDistance = float.MaxValue;
            foreach (var meadow in _meadows)
            {
                if (!meadow.TryFindRows(around, out int firstRow, out int endRow))
                {
                    continue;
                }

                // From the row in the screen's middle on.
                float rows = (screen.center.y - meadow.View.yMin) / meadow.View.height * (meadow.EndRow - meadow.FirstRow);
                var bands = meadow.BandsOf(isWide);
                if (!bands.TryFindNearest(firstRow, endRow, meadow.FirstRow + (int)math.floor(rows), _config.GrassAheadBands, out int first, out int end))
                {
                    continue;
                }

                float distance = SquareGap(meadow.ViewOf(bands, first, end), screen);
                if (distance < nextDistance)
                {
                    next = meadow;
                    nextFirst = first;
                    nextEnd = end;
                    nextDistance = distance;
                }
            }

            if (next == null)
            {
                return false;
            }

            Build(next, next.BandsOf(isWide), nextFirst, nextEnd);
            return true;
        }

        /// <summary>The square of the distance between two rectangles; 0 when they touch.</summary>
        private float SquareGap(Rect one, Rect other)
        {
            return Vector2.Max(Vector2.Max(one.min - other.max, other.min - one.max), Vector2.zero).sqrMagnitude;
        }

        /// <summary>
        /// Makes the strips of some of a meadow's bands that follow each other. Only their clumps are placed: where one stands doesn't
        /// depend on the others. For the other band height they are placed anew rather than kept in memory until then.
        /// </summary>
        private void Build(Meadow meadow, MeadowBands bands, int firstBand, int endBand)
        {
            using var scope = _buildMarker.Auto();
            var lowSprites = meadow.Low.Clumps;
            var highSprites = meadow.High != null ? meadow.High.Clumps : Array.Empty<Sprite>();
            using var sprites = new NativeArray<int4>(lowSprites.Length + highSprites.Length, Allocator.TempJob);
            using var heights = new NativeArray<int>(sprites.Length, Allocator.TempJob);
            ReadSprites(lowSprites, sprites, heights, 0);
            ReadSprites(highSprites, sprites, heights, lowSprites.Length);

            int bottomRow = math.max(meadow.FirstRow, firstBand * bands.Rows);
            int topRow = math.min(meadow.EndRow, endBand * bands.Rows) - 1;
            using var cells = new NativeArray<MeadowCell>(meadow.Cells, Allocator.TempJob);
            using var clumps = new NativeList<MeadowClump>(4096, Allocator.TempJob);
            using var rowStarts = new NativeArray<int>(topRow - bottomRow + 2, Allocator.TempJob);
            new PlaceClumps
            {
                Cells = cells,
                Start = meadow.Start,
                Size = meadow.Size,
                First = meadow.First,
                End = meadow.End,
                SpriteHeights = heights,
                LowSprites = lowSprites.Length,
                Edge = meadow.Edge,
                HighEdge = _config.HighGrassEdge,
                HighShare = _config.HighGrassShare,
                BesideHigh = _config.GrassBesideHigh,
                PatchSize = _config.GrassPatchSize,
                TopRow = topRow,
                Clumps = clumps,
                RowStarts = rowStarts,
            }.Run();

            using var strips = new NativeList<MeadowStrip>(64, Allocator.TempJob);
            AddStrips(strips, rowStarts, topRow, bottomRow, bands.Height);
            bands.MarkBuilt(firstBand, endBand);
            // At the frayed edge a band may have no clump.
            if (strips.Length == 0)
            {
                return;
            }

            int firstMesh = _meshes.Count;
            CreateMeshes(strips.AsArray(), clumps.AsArray(), sprites, meadow);
            if (meadow.Root == null)
            {
                meadow.Root = CreateObject("Meadow", _root!).transform;
            }

            if (bands.Root == null)
            {
                bands.Root = CreateObject(bands.Name, meadow.Root);
                // First of all: switched off later, every renderer would have been added to the scene and taken out again.
                bands.Root.SetActive(bands == meadow.BandsOf(_isWide));
            }

            CreateStrips(bands.Root.transform, firstMesh);
        }

        /// <summary>Writes a kind's sprites from an index on.</summary>
        private void ReadSprites(Sprite[] clumps, NativeArray<int4> sprites, NativeArray<int> heights, int start)
        {
            for (int i = 0; i < clumps.Length; i++)
            {
                var rect = clumps[i].rect;
                sprites[start + i] = new int4((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                heights[start + i] = (int)rect.height;
            }
        }

        /// <summary>The bands of one height in some rows that have clumps.</summary>
        private void AddStrips(NativeList<MeadowStrip> strips, NativeArray<int> rowStarts, int topRow, int bottomRow, int height)
        {
            int rows = height / PlaceClumps.RowHeight;
            for (int band = (int)math.floor((float)topRow / rows); band * rows + rows > bottomRow; band--)
            {
                int first = rowStarts[math.max(topRow - (band * rows + rows - 1), 0)];
                int end = rowStarts[math.min(topRow - band * rows, topRow - bottomRow) + 1];
                if (end > first)
                {
                    strips.Add(new MeadowStrip { First = first, Count = end - first, Bottom = band * height, Height = height });
                }
            }
        }

        private void CreateMeshes(NativeArray<MeadowStrip> strips, NativeArray<MeadowClump> clumps, NativeArray<int4> sprites, Meadow meadow)
        {
            using var layout = new NativeArray<VertexAttributeDescriptor>(_layout, Allocator.TempJob);
            using var bounds = new NativeArray<Bounds>(strips.Length, Allocator.TempJob);
            var data = Mesh.AllocateWritableMeshData(strips.Length);
            new FillStrips
            {
                Clumps = clumps,
                Sprites = sprites,
                Strips = strips,
                Layout = layout,
                PixelsPerUnit = _config.ArtPixelsPerUnit,
                Highest = meadow.Highest * _config.ArtPixelsPerUnit,
                Aside = meadow.Aside * _config.ArtPixelsPerUnit,
                Meshes = data,
                Bounds = bounds,
            }.Schedule(strips.Length, 4).Complete();
            var meshes = new Mesh[strips.Length];
            for (int i = 0; i < meshes.Length; i++)
            {
                meshes[i] = new Mesh();
            }

            _meshes.AddRange(meshes);
            Mesh.ApplyAndDisposeWritableMeshData(data, meshes, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            // Each goes to the graphics card when it is first drawn: those of the other zoom may never be shown.
            for (int i = 0; i < meshes.Length; i++)
            {
                meshes[i].bounds = bounds[i];
            }
        }

        /// <summary>The objects of the meshes from one on.</summary>
        private void CreateStrips(Transform parent, int firstMesh)
        {
            for (int i = firstMesh; i < _meshes.Count; i++)
            {
                var strip = CreateObject("Strip", parent);
                strip.AddComponent<MeshFilter>().sharedMesh = _meshes[i];
                var renderer = strip.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                renderer.sortingLayerName = _config.UnitLayer;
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
