using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws what lies past a location's map onto the drawn copy of it, never the prefab, before <see cref="GroundBlend"/>
    /// and <see cref="PropIndex"/> read it: for every cell past the map's rounded outline (<see cref="LocationEdges"/>), up to
    /// the depth of its side's <see cref="MapEdgeAsset"/>, the edge's ground on the Ground tilemap, a prop on the Walls
    /// tilemap (so it blends, sorts and turns see-through as the map's own) and the darkness, thicker with the distance:
    /// over the ground a shade in a tilemap of its own, on the props a tint. The map's own cells past the outline keep their
    /// tiles and only darken. The roads that leave the map go on into the dark with no prop over them.
    /// </summary>
    public sealed class MapSurroundings
    {
        // The darkness goes by half cells, so a few runtime tiles draw all of the shade.
        private const float StepsPerCell = 2f;
        // Ground blends half a cell over the cells beside it, so the ones around the last ground cells are dark too: one row
        // along a side, and round an arc those a diagonal step away.
        private const float RimCells = 1.45f;
        // What a tree covers on the screen, by its sprite: the cells up to 7 straight behind its own and 2 to each side. A road
        // is kept clear past the map and along its last 8 cells on it.
        private const int CoveredUp = 7;
        private const int CoveredAside = 2;
        private const int RoadCellsOnMap = 8;
        // The sprite shaders' tint.
        private const string ColorProperty = "_Color";

        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.MapSurroundings.Draw");
        private readonly PresentationConfig _config;
        private readonly ViewDestroyer _destroyer;
        // The shade tiles of the drawn map, by their alpha.
        private readonly Dictionary<float, Tile> _shadeTiles = new Dictionary<float, Tile>();
        // What the drawn map gets, gathered cell by cell and set at once.
        private readonly Dictionary<int2, TileBase> _roadTiles = new Dictionary<int2, TileBase>();
        private readonly HashSet<int2> _keptClear = new HashSet<int2>();
        private readonly List<Vector3Int> _groundCells = new List<Vector3Int>();
        private readonly List<TileBase> _groundTiles = new List<TileBase>();
        private readonly List<Vector3Int> _shadeCells = new List<Vector3Int>();
        private readonly List<TileBase> _shades = new List<TileBase>();
        private readonly List<TileChangeData> _walls = new List<TileChangeData>();
        private readonly List<TileChangeData> _decor = new List<TileChangeData>();

        public MapSurroundings(PresentationConfig config, ViewDestroyer destroyer)
        {
            _config = config;
            _destroyer = destroyer;
        }

        /// <summary>Draws the location's surroundings onto <paramref name="map"/>, its drawn instance.</summary>
        public void Draw(LocationMap map, LocationAsset location)
        {
            using var scope = _drawMarker.Auto();
            // An erased outer row leaves the bounds as they were.
            map.Ground.CompressBounds();
            var size = new int2(map.Ground.cellBounds.xMax, map.Ground.cellBounds.yMax);
            if (math.any(size <= 0))
            {
                return;
            }

            var edges = location.Edges;
            var outline = edges.OutlineOf(size);
            ReadRoads(map.Ground, edges, outline, size);
            Gather(map, edges, outline, size, new EdgeScatter(new ContentId(location.name).Value));
            Paint(map);
            Forget();
        }

        /// <summary>Destroys the runtime tiles of the drawn map; call when the map goes.</summary>
        public void Clear()
        {
            foreach (var tile in _shadeTiles.Values)
            {
                _destroyer.Destroy(tile);
            }

            _shadeTiles.Clear();
        }

        /// <summary>Walks every leaving road on into the dark: its ground tile on each cell, and the cells no prop may stand on.</summary>
        private void ReadRoads(Tilemap ground, LocationEdges edges, MapOutline outline, int2 size)
        {
            foreach (var road in edges.Roads)
            {
                var tile = ground.GetTile(ToTilemap(road.Cell));
                if (tile == null)
                {
                    continue;
                }

                for (int i = 0; i < RoadCellsOnMap; i++)
                {
                    KeepClear(road.Cell - i * road.Step);
                }

                for (var cell = road.Cell + road.Step; !IsOnMap(cell, size) && IsOnStrip(edges, outline, cell, size); cell += road.Step)
                {
                    _roadTiles[cell] = tile;
                    KeepClear(cell);
                }
            }
        }

        private bool IsOnStrip(LocationEdges edges, MapOutline outline, int2 cell, int2 size)
        {
            var center = CenterOf(cell);
            var edge = EdgeAt(edges, center, size);
            return edge != null && outline.Distance(center) <= edge.Depth;
        }

        /// <summary>No prop on the cells straight down the screen from this one, whose sprites would cover it.</summary>
        private void KeepClear(int2 cell)
        {
            for (int down = 0; down <= CoveredUp; down++)
            {
                for (int aside = -CoveredAside; aside <= CoveredAside; aside++)
                {
                    // Down the screen is one cell back along both axes; aside goes half a cell each, x first.
                    _keptClear.Add(cell + new int2(((aside + 1) >> 1) - down, -(aside >> 1) - down));
                }
            }
        }

        /// <summary>Goes over every cell past the outline, those of the map in its cut corners among them.</summary>
        private void Gather(LocationMap map, LocationEdges edges, MapOutline outline, int2 size, EdgeScatter scatter)
        {
            // One row past the last cell that can be dark.
            int reach = DeepestOf(edges) + 2;
            // The map's cells this far from its sides are all on the outline's inner side.
            int cut = Mathf.CeilToInt(outline.LargestRadius);
            // The cell's axes in the tilemap's space, for a prop's shift.
            var origin = map.Walls.GetCellCenterLocal(Vector3Int.zero);
            var stepX = map.Walls.GetCellCenterLocal(Vector3Int.right) - origin;
            var stepY = map.Walls.GetCellCenterLocal(Vector3Int.up) - origin;
            for (int y = -reach; y < size.y + reach; y++)
            {
                bool isInnerRow = y >= cut && y < size.y - cut;
                int innerStart = isInnerRow ? 0 : cut;
                int innerEnd = isInnerRow ? size.x : size.x - cut;
                for (int x = -reach; x < size.x + reach; x++)
                {
                    if (x == innerStart && innerEnd > innerStart && y >= 0 && y < size.y)
                    {
                        x = innerEnd;
                    }

                    var cell = new int2(x, y);
                    var center = CenterOf(cell);
                    float distance = outline.Distance(center);
                    if (distance <= 0f)
                    {
                        continue;
                    }

                    var edge = EdgeAt(edges, center, size);
                    if (IsOnMap(cell, size) && map.Ground.HasTile(ToTilemap(cell)))
                    {
                        Darken(map, ToTilemap(cell), FadeAt(edge, distance));
                    }
                    else if (edge != null && distance <= edge.Depth)
                    {
                        Grow(edge, cell, distance, scatter, stepX, stepY);
                    }
                    else if ((edge != null && distance <= edge.Depth + RimCells) || IsBesideCutCorner(outline, cell, size))
                    {
                        Shade(ToTilemap(cell), 1f);
                    }
                }
            }
        }

        /// <summary>Whether a cell off the map touches one of the map's that lies past the outline.</summary>
        private bool IsBesideCutCorner(MapOutline outline, int2 cell, int2 size)
        {
            var nearest = math.clamp(cell, 0, size - 1);
            return math.cmax(math.abs(cell - nearest)) == 1 && outline.Distance(CenterOf(nearest)) > 0f;
        }

        /// <summary>One cell of the strip: ground, the shade over it, and a prop unless the cell is a gap, a road's or nearly dark.</summary>
        private void Grow(MapEdgeAsset edge, int2 cell, float distance, EdgeScatter scatter, Vector3 stepX, Vector3 stepY)
        {
            var place = ToTilemap(cell);
            float fade = FadeAt(edge, distance);
            var ground = _roadTiles.TryGetValue(cell, out var road) ? road : edge.Ground;
            if (ground != null)
            {
                _groundCells.Add(place);
                _groundTiles.Add(ground);
            }

            Shade(place, fade);
            if (distance <= edge.Depth - 1f && !_keptClear.Contains(cell) && scatter.TryPick(edge, cell, out var prop, out var offset))
            {
                _walls.Add(new TileChangeData(place, prop, TintAt(fade), Matrix4x4.Translate(offset.x * stepX + offset.y * stepY)));
            }
        }

        /// <summary>One of the map's own cells past the outline: its tiles stay, under the shade or tinted.</summary>
        private void Darken(LocationMap map, Vector3Int cell, float fade)
        {
            Shade(cell, fade);
            Tint(map.Walls, cell, fade, _walls);
            Tint(map.Decor, cell, fade, _decor);
        }

        private void Tint(Tilemap tilemap, Vector3Int cell, float fade, List<TileChangeData> changes)
        {
            var tile = tilemap.GetTile(cell);
            if (tile != null && fade > 0f)
            {
                changes.Add(new TileChangeData(cell, tile, TintAt(fade), tilemap.GetTransformMatrix(cell)));
            }
        }

        private void Shade(Vector3Int cell, float fade)
        {
            if (fade > 0f)
            {
                _shadeCells.Add(cell);
                _shades.Add(ShadeTile(fade));
            }
        }

        /// <summary>
        /// How dark it is this far past the outline, 0 to 1: the config's curve over the edge's depth, in whole steps; nothing on
        /// an edge of a single cell, everything past the depth and on a side without an edge.
        /// </summary>
        private float FadeAt(MapEdgeAsset? edge, float distance)
        {
            if (edge == null || distance > edge.Depth)
            {
                return 1f;
            }

            return edge.Depth <= 1 ? 0f : Mathf.Clamp01(_config.EdgeFade.Evaluate(math.round(distance * StepsPerCell) / StepsPerCell / edge.Depth));
        }

        /// <summary>
        /// The color a white picture has under a shade of this strength. The project blends in linear color and a tile's color is
        /// multiplied there too, so a prop loses as much of its light as the ground beside it.
        /// </summary>
        private Color TintAt(float fade)
        {
            return Color.Lerp(Color.white, _config.EdgeDarkness.linear, fade).gamma;
        }

        /// <summary>The edge of the side the position is farthest past, or nearest to on the map; of two as far, the first in the order below.</summary>
        private MapEdgeAsset? EdgeAt(LocationEdges edges, float2 position, int2 size)
        {
            var edge = edges.TopLeft;
            float farthest = position.y - size.y;
            Compare(position.x - size.x, edges.TopRight);
            Compare(-position.y, edges.BottomRight);
            Compare(-position.x, edges.BottomLeft);
            return edge;

            void Compare(float past, MapEdgeAsset? side)
            {
                if (past > farthest)
                {
                    farthest = past;
                    edge = side;
                }
            }
        }

        private int DeepestOf(LocationEdges edges)
        {
            return math.max(math.max(DepthOf(edges.TopLeft), DepthOf(edges.TopRight)), math.max(DepthOf(edges.BottomRight), DepthOf(edges.BottomLeft)));
        }

        private int DepthOf(MapEdgeAsset? edge)
        {
            return edge != null ? edge.Depth : 0;
        }

        /// <summary>Everything gathered onto the map, one call per tilemap; the props with their tint and place, past the tiles' own locks.</summary>
        private void Paint(LocationMap map)
        {
            if (_groundCells.Count > 0)
            {
                map.Ground.SetTiles(_groundCells.ToArray(), _groundTiles.ToArray());
            }

            if (_walls.Count > 0)
            {
                map.Walls.SetTiles(_walls.ToArray(), true);
            }

            if (_decor.Count > 0)
            {
                map.Decor.SetTiles(_decor.ToArray(), true);
            }

            if (_shadeCells.Count > 0)
            {
                CreateShadeLayer(map).SetTiles(_shadeCells.ToArray(), _shades.ToArray());
            }
        }

        private Tilemap CreateShadeLayer(LocationMap map)
        {
            var layerObject = new GameObject("EdgeShade");
            layerObject.transform.SetParent(map.transform, false);
            var layer = layerObject.AddComponent<Tilemap>();
            layer.tileAnchor = map.Ground.tileAnchor;
            var renderer = layerObject.AddComponent<TilemapRenderer>();
            renderer.mode = TilemapRenderer.Mode.Chunk;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = _config.EdgeShadeOrder;
            if (map.Ground.TryGetComponent<TilemapRenderer>(out var ground))
            {
                renderer.sharedMaterial = ground.sharedMaterial;
            }

            // On the renderer, not on the tiles or the tilemap: their colors are a byte per channel in linear color, too coarse
            // for a near black (it came out green).
            var properties = new MaterialPropertyBlock();
            properties.SetColor(ColorProperty, _config.EdgeDarkness);
            renderer.SetPropertyBlock(properties);

            return layer;
        }

        private Tile ShadeTile(float fade)
        {
            if (!_shadeTiles.TryGetValue(fade, out var tile))
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.name = "EdgeShade";
                tile.sprite = _config.EdgeShadeSprite;
                tile.color = new Color(1f, 1f, 1f, fade);
                tile.colliderType = Tile.ColliderType.None;
                _shadeTiles.Add(fade, tile);
            }

            return tile;
        }

        /// <summary>The tiles are assets; no reason to keep them referenced.</summary>
        private void Forget()
        {
            _roadTiles.Clear();
            _keptClear.Clear();
            _groundCells.Clear();
            _groundTiles.Clear();
            _shadeCells.Clear();
            _shades.Clear();
            _walls.Clear();
            _decor.Clear();
        }

        private bool IsOnMap(int2 cell, int2 size)
        {
            return math.all(cell >= 0) && math.all(cell < size);
        }

        private float2 CenterOf(int2 cell)
        {
            return new float2(cell) + 0.5f;
        }

        private Vector3Int ToTilemap(int2 cell)
        {
            return new Vector3Int(cell.x, cell.y, 0);
        }
    }
}
