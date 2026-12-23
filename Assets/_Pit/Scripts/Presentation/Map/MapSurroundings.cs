using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
    /// over the ground the <see cref="EdgeShade"/>, on the props a tint. The map's own cells past the outline keep their
    /// tiles and only darken. Where it is wholly dark no prop is drawn, the map's own neither: nothing of it would show but
    /// its shape, over the trees behind it. The roads that leave the map go on into the dark with no prop over them. A side
    /// that ends in a wall gets it from <see cref="EdgeWalls"/>.
    /// </summary>
    public sealed class MapSurroundings
    {
        // The props darken by half cells: a tilemap searches its distinct colors for every tile set, so they stay few.
        private const float StepsPerCell = 2f;
        // Ground blends half a cell over the cells beside it, so the ones around the last ground cells are dark too: one row
        // along a side, and round an arc those a diagonal step away.
        private const float RimCells = 1.45f;
        // Half a cell's diagonal, rounded up: a cell whose center lies this deep inside the outline has no corner past it.
        private const float CornerReach = 0.71f;

        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.MapSurroundings.Draw");
        private readonly PresentationConfig _config;
        private readonly EdgeShade _shade;
        private readonly EdgeWalls _edgeWalls;
        // What the drawn map gets, gathered cell by cell and set at once.
        private readonly Dictionary<int2, TileBase> _roadTiles = new Dictionary<int2, TileBase>();
        private readonly HashSet<int2> _keptClear = new HashSet<int2>();
        private readonly List<Vector3Int> _groundCells = new List<Vector3Int>();
        private readonly List<TileBase> _groundTiles = new List<TileBase>();
        private readonly List<TileChangeData> _walls = new List<TileChangeData>();
        private readonly List<TileChangeData> _decor = new List<TileChangeData>();

        public MapSurroundings(PresentationConfig config, EdgeShade shade, EdgeWalls edgeWalls)
        {
            _config = config;
            _shade = shade;
            _edgeWalls = edgeWalls;
        }

        /// <summary>Draws the location's surroundings onto <paramref name="map"/>, its drawn instance.</summary>
        public void Draw(LocationMap map, LocationAsset location)
        {
            using var scope = _drawMarker.Auto();
            // A draw that threw left its cells.
            Forget();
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
            _edgeWalls.Draw(map, edges, size);
            Forget();
        }

        /// <summary>Destroys the drawn map's shade; call when the map goes.</summary>
        public void Clear()
        {
            _shade.Clear();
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

                for (int i = 0; i < _config.RoadGapOnMap; i++)
                {
                    KeepClear(road.Cell - i * road.Step);
                }

                for (var cell = road.Cell + road.Step; !IsOnMap(cell, size) && IsOnStrip(edges.EdgeAt(CenterOf(cell), size), outline.Distance(CenterOf(cell))); cell += road.Step)
                {
                    _roadTiles[cell] = tile;
                    KeepClear(cell);
                }
            }
        }

        /// <summary>Whether a place this far past the outline still has the edge's scenery; never on a side without an edge.</summary>
        private bool IsOnStrip([NotNullWhen(true)] MapEdgeAsset? edge, float distance)
        {
            return edge != null && distance <= edge.Depth;
        }

        /// <summary>No prop on the cells straight down the screen from this one, whose sprites would cover it.</summary>
        private void KeepClear(int2 cell)
        {
            int beside = _config.RoadGapAside;
            for (int down = 0; down <= _config.RoadGapDepth; down++)
            {
                for (int aside = -beside; aside <= beside; aside++)
                {
                    // Down the screen is one cell back along both axes; aside goes half a cell each, x first.
                    _keptClear.Add(cell + new int2(((aside + 1) >> 1) - down, -(aside >> 1) - down));
                }
            }
        }

        /// <summary>Goes over every cell past the outline, those of the map in its cut corners among them, and those the outline cuts.</summary>
        private void Gather(LocationMap map, LocationEdges edges, MapOutline outline, int2 size, EdgeScatter scatter)
        {
            // One row past the last cell that can be dark.
            int reach = edges.LargestDepth() + 2;
            // The map's cells this far from its sides are all on the outline's inner side.
            int cut = Mathf.CeilToInt(outline.LargestRadius);
            _shade.Begin(map, edges, outline, size, reach);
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
                        if (distance > -CornerReach)
                        {
                            // Its far corners may lie past the arc.
                            _shade.Cover(cell);
                        }

                        continue;
                    }

                    var edge = edges.EdgeAt(center, size);
                    if (IsOnMap(cell, size) && map.Ground.HasTile(ToTilemap(cell)))
                    {
                        Darken(map, cell, PropFadeAt(edge, distance));
                    }
                    else if (IsOnStrip(edge, distance))
                    {
                        Grow(edge, cell, distance, scatter, stepX, stepY);
                    }
                    else if ((edge != null && distance <= edge.Depth + RimCells) || IsBesideCutCorner(outline, cell, size))
                    {
                        _shade.Cover(cell);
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

        /// <summary>One cell of the strip: ground, the shade over it, and a prop unless the cell is a gap, a road's, wholly dark or in the last cell's width.</summary>
        private void Grow(MapEdgeAsset edge, int2 cell, float distance, EdgeScatter scatter, Vector3 stepX, Vector3 stepY)
        {
            var place = ToTilemap(cell);
            float fade = PropFadeAt(edge, distance);
            var ground = _roadTiles.TryGetValue(cell, out var road) ? road : edge.Ground;
            if (ground != null)
            {
                _groundCells.Add(place);
                _groundTiles.Add(ground);
            }

            _shade.Cover(cell);
            if (fade < 1f && distance <= edge.Depth - 1f && !_keptClear.Contains(cell) && scatter.TryPick(edge, cell, out var prop, out var offset))
            {
                _walls.Add(new TileChangeData(place, prop, TintAt(fade), Matrix4x4.Translate(offset.x * stepX + offset.y * stepY)));
            }
        }

        /// <summary>One of the map's own cells past the outline: its tiles stay, under the shade or tinted; in full darkness its props go.</summary>
        private void Darken(LocationMap map, int2 cell, float fade)
        {
            _shade.Cover(cell);
            Tint(map.Walls, ToTilemap(cell), fade, _walls);
            Tint(map.Decor, ToTilemap(cell), fade, _decor);
        }

        private void Tint(Tilemap tilemap, Vector3Int cell, float fade, List<TileChangeData> changes)
        {
            var tile = tilemap.GetTile(cell);
            if (tile == null || fade <= 0f)
            {
                return;
            }

            changes.Add(fade < 1f
                ? new TileChangeData(cell, tile, TintAt(fade), tilemap.GetTransformMatrix(cell))
                : new TileChangeData(cell, null, Color.white, Matrix4x4.identity));
        }

        /// <summary>How dark a prop this far past the outline is: as the shade there, in whole steps up to the edge's depth.</summary>
        private float PropFadeAt(MapEdgeAsset? edge, float distance)
        {
            return _shade.FadeAt(edge, IsOnStrip(edge, distance) ? math.round(distance * StepsPerCell) / StepsPerCell : distance);
        }

        /// <summary>
        /// The color a white picture has under a shade of this strength. The project blends in linear color and a tile's color is
        /// multiplied there too, so a prop loses as much of its light as the ground beside it.
        /// </summary>
        private Color TintAt(float fade)
        {
            return Color.Lerp(Color.white, _config.EdgeDarkness.linear, fade).gamma;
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

            _shade.Build(map);
        }

        /// <summary>The tiles are assets; no reason to keep them referenced.</summary>
        private void Forget()
        {
            _roadTiles.Clear();
            _keptClear.Clear();
            _groundCells.Clear();
            _groundTiles.Clear();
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
