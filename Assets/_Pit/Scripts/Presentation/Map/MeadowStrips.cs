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
    /// Meshes are made when a meadow first comes near the screen (<see cref="Sync"/>), for each of the two band heights
    /// (<see cref="PresentationConfig.GrassWideZoom"/>) by itself, and stay until the map goes. All share one material
    /// (<see cref="Wind.CreateGrassMaterial"/>). Which cells are a meadow: <see cref="MeadowFinder"/>; where clumps stand and how
    /// high: <see cref="PlaceClumps"/>.
    /// </summary>
    public sealed class MeadowStrips
    {
        // Not in the config: they follow the cells. A line of cells (x + y the same) lies CellAbove over the last one, so what stands
        // in the middle of a cell has its foot where a band starts or, in a wide one, also in its middle.
        private const int NearBand = PlaceClumps.CellAbove;
        private const int WideBand = 2 * PlaceClumps.CellAbove;
        // The most Wind.hlsl's WindBend gives.
        private const float MostBend = 2f;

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
        /// Shows the strips of the camera's zoom. A meadow on the screen gets them at once; what lies within a screen of it is built
        /// ahead, one meadow in one band height a frame, in the height shown now before the other one, the nearest first. On a
        /// new map the screen is the one around the camera's target, where it jumps in this frame. Call every frame, after the
        /// target has moved. Allocates nothing when nothing is built.
        /// </summary>
        /// <param name="isTickFrame">The simulation ticked in this frame. Such frames are the longest ones: nothing is built ahead in one, but never twice in a row.</param>
        public void Sync(bool isTickFrame)
        {
            if (_meadows.Count == 0)
            {
                return;
            }

            bool isWide = _scene.Camera.orthographicSize >= _config.GrassWideZoom;
            if (isWide != _isWide)
            {
                _isWide = isWide;
                foreach (var meadow in _meadows)
                {
                    meadow.Show(isWide);
                }
            }

            var screen = _scene.ScreenRect();
            if (_isNew)
            {
                screen.center = _scene.ViewRoot.InverseTransformPoint(_scene.CameraTarget.position);
                _isNew = false;
            }

            _hasWaited = isTickFrame && !_hasWaited;
            if (!BuildOnScreen(screen) && !_hasWaited)
            {
                BuildNext(screen);
            }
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
                if (!meadow.IsBuilt(_isWide) && meadow.View.Overlaps(screen))
                {
                    Build(meadow, _isWide);
                    isBuilt = true;
                }
            }

            return isBuilt;
        }

        /// <summary>Builds the next of what may be shown soon: a meadow within a screen of the screen, in one band height.</summary>
        private void BuildNext(Rect screen)
        {
            var around = new Rect(screen.min - screen.size, 3f * screen.size);
            Meadow? next = null;
            bool isNextShown = false;
            float nextDistance = 0f;
            foreach (var meadow in _meadows)
            {
                bool isShownMissing = !meadow.IsBuilt(_isWide);
                if ((!isShownMissing && meadow.IsBuilt(!_isWide)) || !meadow.View.Overlaps(around))
                {
                    continue;
                }

                float distance = SquareDistance(meadow.View, screen.center);
                if (next == null || (isShownMissing && !isNextShown) || (isShownMissing == isNextShown && distance < nextDistance))
                {
                    next = meadow;
                    isNextShown = isShownMissing;
                    nextDistance = distance;
                }
            }

            if (next != null)
            {
                Build(next, isNextShown ? _isWide : !_isWide);
            }
        }

        private float SquareDistance(Rect rect, Vector2 point)
        {
            return (Vector2.Min(Vector2.Max(point, rect.min), rect.max) - point).sqrMagnitude;
        }

        /// <summary>
        /// Makes a meadow's strips of one band height. The clumps are placed anew for the other one rather than kept in
        /// memory until then.
        /// </summary>
        private void Build(Meadow meadow, bool isWide)
        {
            using var scope = _buildMarker.Auto();
            var lowSprites = meadow.Low.Clumps;
            var highSprites = meadow.High != null ? meadow.High.Clumps : Array.Empty<Sprite>();
            using var sprites = new NativeArray<int4>(lowSprites.Length + highSprites.Length, Allocator.TempJob);
            using var heights = new NativeArray<int>(sprites.Length, Allocator.TempJob);
            int highest = ReadSprites(lowSprites, sprites, heights, 0);
            highest = math.max(highest, ReadSprites(highSprites, sprites, heights, lowSprites.Length));

            // A cell's lowest corner is a line of cells above the map's origin for each cell on either axis.
            const int rowsPerLine = PlaceClumps.CellAbove / PlaceClumps.RowHeight;
            int bottomRow = (meadow.First.x + meadow.First.y) * rowsPerLine;
            int topRow = (meadow.End.x + meadow.End.y) * rowsPerLine - 1;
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
            AddStrips(strips, rowStarts, topRow, bottomRow, isWide ? WideBand : NearBand);
            int firstMesh = _meshes.Count;
            CreateMeshes(strips.AsArray(), clumps.AsArray(), sprites, highest * _config.GrassBesideHigh);

            if (meadow.Root == null)
            {
                meadow.Root = CreateObject("Meadow", _root!).transform;
            }

            var built = CreateStrips(isWide ? "Wide" : "Near", meadow.Root, firstMesh, isWide == _isWide);
            if (isWide)
            {
                meadow.Wide = built;
            }
            else
            {
                meadow.Near = built;
            }
        }

        /// <summary>Writes a kind's sprites from an index on; returns the height of the highest.</summary>
        private int ReadSprites(Sprite[] clumps, NativeArray<int4> sprites, NativeArray<int> heights, int start)
        {
            int highest = 0;
            for (int i = 0; i < clumps.Length; i++)
            {
                var rect = clumps[i].rect;
                sprites[start + i] = new int4((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                heights[start + i] = (int)rect.height;
                highest = math.max(highest, heights[start + i]);
            }

            return highest;
        }

        /// <summary>The bands of one height that have clumps. They start at multiples of it over the whole map, so the meadows' bands are the same.</summary>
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

        private void CreateMeshes(NativeArray<MeadowStrip> strips, NativeArray<MeadowClump> clumps, NativeArray<int4> sprites, float highest)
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
                Highest = highest,
                FarthestLean = highest * math.max(_config.GrassLean * MostBend, _config.GrassPressLean),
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
        private GameObject CreateStrips(string name, Transform parent, int firstMesh, bool isShown)
        {
            var strips = CreateObject(name, parent);
            // First of all: switched off later, every renderer would have been added to the scene and taken out again.
            strips.SetActive(isShown);
            for (int i = firstMesh; i < _meshes.Count; i++)
            {
                var strip = CreateObject("Strip", strips.transform);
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

            return strips;
        }

        private GameObject CreateObject(string name, Transform parent)
        {
            var created = new GameObject(name);
            created.transform.SetParent(parent, false);
            return created;
        }
    }
}
