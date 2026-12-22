using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The drawn map's Walls props in the view root's space, read once per map: each tile's cell, and its depth (x + y) and
    /// its sprite's rect where it stands (the cell's center, moved by the tile's own transform), bucketed on a uniform grid of the view root's space (each prop in every
    /// bucket its rect overlaps; one flat array of starts and one of items, filled by a counting pass), so finding the props
    /// over a unit visits only the buckets under its body and calls into no tilemap. Props are numbered 0 to Count - 1; a
    /// frame's covering props are marked with the frame's stamp, so a prop over several units or buckets counts once and
    /// no set is hashed. Each prop keeps its tile's <see cref="MapTile.Building"/> kind and <see cref="MapTile.HoverSprite"/>,
    /// so what a point is over is read here, never from the live tilemap (whose tiles the hover swaps). Its arrays only
    /// grow, so a rebuild for a map no bigger than one before allocates nothing. One index per drawn map: MapView builds it
    /// after drawing and clears it when the map goes; PropFade, HubPointer and BuildingHover read it.
    /// </summary>
    public sealed class PropIndex
    {
        // View units per bucket side: about a prop's width, so a body overlaps a few buckets. A lookup grid, not a look.
        private const float BucketSize = 2f;

        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _buildMarker = new ProfilerMarker("Pit.PropIndex.Build");
        // Each Walls sprite's rect relative to its cell's center, in the view root's space.
        private readonly Dictionary<Sprite, Rect> _spriteRects = new Dictionary<Sprite, Rect>();
        private Vector3Int[] _cells = Array.Empty<Vector3Int>();
        private TileBase[] _tiles = Array.Empty<TileBase>();
        private Prop[] _props = Array.Empty<Prop>();
        private int[] _bucketStarts = Array.Empty<int>();
        private int[] _cursors = Array.Empty<int>();
        private int[] _items = Array.Empty<int>();
        // The frame stamp a prop was last found covering at; the current frame's is _stamp.
        private int[] _stamps = Array.Empty<int>();
        private int _stamp;
        private int _count;
        private CellSpace _space;
        private Vector2 _gridOrigin;
        private int _columns;
        private int _rows;

        /// <summary>The props read, one per Walls tile with a sprite.</summary>
        public int Count => _count;

        public Vector3Int CellOf(int prop)
        {
            return _props[prop].Cell;
        }

        /// <summary>The building with a window the prop is a strip of; None for any other prop.</summary>
        public BuildingKind KindOf(int prop)
        {
            return _props[prop].Kind;
        }

        /// <summary>A building strip's lit copy; null for a prop without one.</summary>
        public Sprite? HoverSpriteOf(int prop)
        {
            return _props[prop].HoverSprite;
        }

        /// <summary>Whether the prop was found covering a unit since the last <see cref="BeginFrame"/>.</summary>
        public bool IsCovering(int prop)
        {
            return _stamps[prop] == _stamp;
        }

        /// <summary>Starts a frame: no prop is covering until <see cref="FindCovering"/> finds it.</summary>
        public void BeginFrame()
        {
            _stamp++;
        }

        /// <summary>Reads <paramref name="walls"/>, whose local space maps into the view root's by <paramref name="toView"/>.</summary>
        public void Build(Tilemap walls, Matrix4x4 toView)
        {
            using var scope = _buildMarker.Auto();
            Clear();
            var origin = toView.MultiplyPoint3x4(walls.GetCellCenterLocal(Vector3Int.zero));
            _space = new CellSpace(origin,
                (Vector2)toView.MultiplyPoint3x4(walls.GetCellCenterLocal(Vector3Int.right)) - (Vector2)origin,
                (Vector2)toView.MultiplyPoint3x4(walls.GetCellCenterLocal(Vector3Int.up)) - (Vector2)origin);
            var bounds = walls.cellBounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
            {
                return;
            }

            // Both ends inclusive.
            var end = bounds.max - Vector3Int.one;
            int tileCount = walls.GetTilesRangeCount(bounds.min, end);
            Grow(ref _cells, tileCount);
            Grow(ref _tiles, tileCount);
            Grow(ref _props, tileCount);
            Grow(ref _stamps, tileCount);
            Array.Clear(_stamps, 0, tileCount);
            // Above every cleared stamp: nothing is covering before the first frame.
            _stamp = 1;
            tileCount = walls.GetTilesRangeNonAlloc(bounds.min, end, _cells, _tiles);
            for (int i = 0; i < tileCount; i++)
            {
                var cell = _cells[i];
                var sprite = walls.GetSprite(cell);
                if (sprite == null)
                {
                    continue;
                }

                var rect = RectOf(sprite, toView);
                // A tile may stand off its cell's center by its own transform (the props past the map do).
                Vector2 offset = toView.MultiplyVector(walls.GetTransformMatrix(cell).GetColumn(3));
                rect.position += _space.CenterOf(cell.x, cell.y) + offset;
                var tile = _tiles[i] as MapTile;
                var kind = tile != null ? tile.Building : BuildingKind.None;
                var hover = tile != null ? tile.HoverSprite : null;
                _props[_count++] = new Prop(cell, rect, cell.x + cell.y + _space.DepthAlong(offset), kind, hover);
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_tiles, 0, tileCount);
            Bucket();
        }

        public void Clear()
        {
            // The hover sprites are assets; no reason to keep them referenced.
            Array.Clear(_props, 0, _count);
            _count = 0;
            _columns = 0;
            _rows = 0;
            _spriteRects.Clear();
        }

        /// <summary>
        /// Marks every prop nearer to the viewer than <paramref name="feet"/> (its cell center's x + y below the feet's, in
        /// continuous cell coordinates) whose rect overlaps <paramref name="body"/> (both in the view root's space) as covering
        /// this frame, and adds the ones not yet marked this frame to <paramref name="found"/>.
        /// </summary>
        public void FindCovering(Rect body, Vector2 feet, List<int> found)
        {
            if (_count == 0)
            {
                return;
            }

            float depth = DepthOf(feet);
            int firstColumn = Mathf.Max(ColumnOf(body.xMin), 0);
            int lastColumn = Mathf.Min(ColumnOf(body.xMax), _columns - 1);
            int firstRow = Mathf.Max(RowOf(body.yMin), 0);
            int lastRow = Mathf.Min(RowOf(body.yMax), _rows - 1);
            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    int bucket = row * _columns + column;
                    for (int item = _bucketStarts[bucket]; item < _bucketStarts[bucket + 1]; item++)
                    {
                        int index = _items[item];
                        ref var prop = ref _props[index];
                        if (_stamps[index] != _stamp && prop.Depth < depth && prop.Rect.Overlaps(body))
                        {
                            _stamps[index] = _stamp;
                            found.Add(index);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The prop drawn in front (the lowest x + y, then the lowest number) whose sprite's rect holds
        /// <paramref name="viewPoint"/> (the view root's space), only among buildings with a window when
        /// <paramref name="buildingsOnly"/>; -1 for none. Looks only in the point's bucket.
        /// </summary>
        public int FindAt(Vector2 viewPoint, bool buildingsOnly)
        {
            int column = ColumnOf(viewPoint.x);
            int row = RowOf(viewPoint.y);
            if (_count == 0 || column < 0 || row < 0 || column >= _columns || row >= _rows)
            {
                return -1;
            }

            int bucket = row * _columns + column;
            int found = -1;
            for (int item = _bucketStarts[bucket]; item < _bucketStarts[bucket + 1]; item++)
            {
                int index = _items[item];
                ref var prop = ref _props[index];
                if ((buildingsOnly && prop.Kind == BuildingKind.None) || !prop.Rect.Contains(viewPoint))
                {
                    continue;
                }

                // Items are filed in prop order, so the first of a depth has the lowest number.
                if (found < 0 || prop.Depth < _props[found].Depth)
                {
                    found = index;
                }
            }

            return found;
        }

        /// <summary>
        /// Whether a prop nearer to the viewer than <paramref name="feet"/> (as <see cref="FindCovering"/> compares them) is
        /// drawn at <paramref name="viewPoint"/> (its sprite's rect holds it; both in the view root's space): what stands there
        /// is hidden behind it. Looks only in the point's bucket; allocates nothing.
        /// </summary>
        public bool IsDrawnInFront(Vector2 viewPoint, Vector2 feet)
        {
            int column = ColumnOf(viewPoint.x);
            int row = RowOf(viewPoint.y);
            if (_count == 0 || column < 0 || row < 0 || column >= _columns || row >= _rows)
            {
                return false;
            }

            float depth = DepthOf(feet);
            int bucket = row * _columns + column;
            for (int item = _bucketStarts[bucket]; item < _bucketStarts[bucket + 1]; item++)
            {
                ref var prop = ref _props[_items[item]];
                if (prop.Depth < depth && prop.Rect.Contains(viewPoint))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The depth of a point of the view root's space: its x + y in continuous cell coordinates (cell centers at whole numbers), compared with a prop's cell x + y.</summary>
        private float DepthOf(Vector2 feet)
        {
            var feetCell = _space.ToCell(feet);
            return feetCell.x + feetCell.y;
        }

        /// <summary>Puts every prop into each bucket its rect overlaps: count, prefix sums, fill.</summary>
        private void Bucket()
        {
            if (_count == 0)
            {
                return;
            }

            var min = _props[0].Rect.min;
            var max = _props[0].Rect.max;
            for (int i = 1; i < _count; i++)
            {
                min = Vector2.Min(min, _props[i].Rect.min);
                max = Vector2.Max(max, _props[i].Rect.max);
            }

            _gridOrigin = min;
            _columns = Mathf.FloorToInt((max.x - min.x) / BucketSize) + 1;
            _rows = Mathf.FloorToInt((max.y - min.y) / BucketSize) + 1;
            int buckets = _columns * _rows;
            Grow(ref _bucketStarts, buckets + 1);
            Grow(ref _cursors, buckets);
            Array.Clear(_bucketStarts, 0, buckets + 1);
            for (int i = 0; i < _count; i++)
            {
                ForEachBucket(i, isCounting: true);
            }

            for (int bucket = 0; bucket < buckets; bucket++)
            {
                _bucketStarts[bucket + 1] += _bucketStarts[bucket];
            }

            Grow(ref _items, _bucketStarts[buckets]);
            Array.Copy(_bucketStarts, _cursors, buckets);
            for (int i = 0; i < _count; i++)
            {
                ForEachBucket(i, isCounting: false);
            }
        }

        /// <summary>Counts prop <paramref name="index"/> in (the next start of) each bucket it overlaps, or files it there.</summary>
        private void ForEachBucket(int index, bool isCounting)
        {
            var rect = _props[index].Rect;
            int lastColumn = ColumnOf(rect.xMax);
            int lastRow = RowOf(rect.yMax);
            for (int row = RowOf(rect.yMin); row <= lastRow; row++)
            {
                for (int column = ColumnOf(rect.xMin); column <= lastColumn; column++)
                {
                    int bucket = row * _columns + column;
                    if (isCounting)
                    {
                        _bucketStarts[bucket + 1]++;
                    }
                    else
                    {
                        _items[_cursors[bucket]++] = index;
                    }
                }
            }
        }

        private int ColumnOf(float x)
        {
            return Mathf.FloorToInt((x - _gridOrigin.x) / BucketSize);
        }

        private int RowOf(float y)
        {
            return Mathf.FloorToInt((y - _gridOrigin.y) / BucketSize);
        }

        /// <summary>A sprite's drawn rect relative to its pivot (the cell's center), in the view root's space; read once per sprite.</summary>
        private Rect RectOf(Sprite sprite, Matrix4x4 toView)
        {
            if (_spriteRects.TryGetValue(sprite, out var rect))
            {
                return rect;
            }

            // A vector, not a point: relative to the pivot. Mirroring would swap the corners, so take min and max.
            var bounds = sprite.bounds;
            var a = toView.MultiplyVector(bounds.min);
            var b = toView.MultiplyVector(bounds.max);
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            _spriteRects.Add(sprite, rect);
            return rect;
        }

        private void Grow<T>(ref T[] array, int length)
        {
            if (array.Length < length)
            {
                array = new T[length];
            }
        }

        private readonly struct Prop
        {
            public readonly Vector3Int Cell;
            public readonly Rect Rect;
            public readonly float Depth;
            public readonly BuildingKind Kind;
            public readonly Sprite? HoverSprite;

            public Prop(Vector3Int cell, Rect rect, float depth, BuildingKind kind, Sprite? hoverSprite)
            {
                Cell = cell;
                Rect = rect;
                Depth = depth;
                Kind = kind;
                HoverSprite = hoverSprite;
            }
        }

        /// <summary>
        /// The tilemap's cells in the view root's space: cell (x, y)'s center is the origin (cell (0, 0)'s) plus x steps
        /// along one cell axis and y along the other, since the tilemap's layout is linear.
        /// </summary>
        private readonly struct CellSpace
        {
            private readonly Vector2 _origin;
            private readonly Vector2 _stepX;
            private readonly Vector2 _stepY;
            private readonly float _determinant;

            public CellSpace(Vector2 origin, Vector2 stepX, Vector2 stepY)
            {
                _origin = origin;
                _stepX = stepX;
                _stepY = stepY;
                _determinant = stepX.x * stepY.y - stepX.y * stepY.x;
            }

            public Vector2 CenterOf(int x, int y)
            {
                return _origin + x * _stepX + y * _stepY;
            }

            /// <summary>How much farther (x + y, in cells) a step of the view root's space leads; exactly 0 for none.</summary>
            public float DepthAlong(Vector2 step)
            {
                return (step.x * (_stepY.y - _stepX.y) + step.y * (_stepX.x - _stepY.x)) / _determinant;
            }

            /// <summary>The continuous cell coordinates (centers at whole numbers) of a point of the view root's space.</summary>
            public Vector2 ToCell(Vector2 viewPosition)
            {
                var offset = viewPosition - _origin;
                return new Vector2(
                    (offset.x * _stepY.y - offset.y * _stepY.x) / _determinant,
                    (_stepX.x * offset.y - _stepX.y * offset.x) / _determinant);
            }
        }
    }
}
