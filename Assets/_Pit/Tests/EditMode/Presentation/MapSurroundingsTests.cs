using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// What a drawn map gets past its outline: the ground, the props and the shade of each side's edge, on maps built in
    /// code (20×16 cells, a plain ground, no walls) with edges whose every cell has a prop.
    /// </summary>
    public sealed class MapSurroundingsTests
    {
        private const int Depth = 4;
        // How far around the map the tests look, past any strip.
        private const int Margin = 8;

        private readonly int2 _size = new int2(20, 16);

        private readonly List<Object> _created = new List<Object>();
        private TestMaps _maps = null!;
        private PresentationConfig _config = null!;
        private MapSurroundings _surroundings = null!;
        private MapTile _ground = null!;
        private MapTile _tree = null!;
        private MapTile _birch = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _config = Create<PresentationConfig>("config");
            _config.GroundLayer = "Ground";
            _config.EdgeDarkness = new Color(0.1f, 0.2f, 0.1f);
            _config.EdgeFade = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            _config.EdgeShadeOrder = 7;
            _config.RoadGapDepth = 7;
            _config.RoadGapAside = 2;
            _config.RoadGapOnMap = 8;
            _config.EdgeShadeSprite = _maps.CreateTile("shade", MapLayer.Ground, 64).sprite;
            _surroundings = new MapSurroundings(_config, new ViewDestroyer());
            _ground = _maps.CreateTile("edge_ground_tile", MapLayer.Ground);
            _tree = _maps.CreateTile("tree_tile", MapLayer.Walls, 144);
            _tree.flags = TileFlags.LockColor;
            _birch = _maps.CreateTile("birch_tile", MapLayer.Walls, 64);
            _birch.flags = TileFlags.LockColor;
        }

        [TearDown]
        public void DestroyMaps()
        {
            _surroundings.Clear();
            _maps.Dispose();
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void EverySide_StripOfItsDepth()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            foreach (var cell in Around())
            {
                float distance = Distance(cell);
                bool isStrip = distance > 0f && distance <= Depth;
                Assert.That(map.Ground.GetTile(cell), Is.SameAs(IsOnMap(cell) ? _maps.GroundTile : isStrip ? _ground : null), $"ground at {cell}");
                // The last cell's width, nearly black, gets no props.
                Assert.That(map.Walls.HasTile(cell), Is.EqualTo(distance > 0f && distance <= Depth - 1), $"prop at {cell}");
            }
        }

        [Test]
        public void EmptySide_NothingPastTheMap()
        {
            var map = _maps.Create(_size);
            var location = Location(Edge());
            location.Edges.TopRight = null;

            _surroundings.Draw(map, location);

            for (int y = 0; y < _size.y; y++)
            {
                var past = new Vector3Int(_size.x, y, 0);
                Assert.That(map.Ground.HasTile(past) || map.Walls.HasTile(past), Is.False, $"nothing at {past}");
                Assert.That(ShadeAt(map, past), Is.EqualTo(0f), "the camera's background is the darkness");
            }

            Assert.That(map.Ground.HasTile(new Vector3Int(3, _size.y, 0)), Is.True, "the other sides have theirs");
        }

        [Test]
        public void NoEdges_SharpCorners_NothingAdded()
        {
            var map = _maps.Create(_size);
            int children = map.transform.childCount;

            _surroundings.Draw(map, Location(null));

            Assert.That(map.transform.childCount, Is.EqualTo(children));
            Assert.That(CellsOf(map.Ground), Has.Count.EqualTo(_size.x * _size.y));
            Assert.That(CellsOf(map.Walls), Is.Empty);
        }

        [Test]
        public void CornerTie_FirstSideInOrder()
        {
            var map = _maps.Create(_size);
            var location = Location(null);
            location.Edges.TopLeft = Edge(_maps.CreateTile("top_left", MapLayer.Ground));
            location.Edges.TopRight = Edge(_maps.CreateTile("top_right", MapLayer.Ground));
            location.Edges.BottomRight = Edge(_maps.CreateTile("bottom_right", MapLayer.Ground));
            location.Edges.BottomLeft = Edge(_maps.CreateTile("bottom_left", MapLayer.Ground));

            _surroundings.Draw(map, location);

            var last = _size - 1;
            Assert.That(NameAt(-1, last.y + 1), Is.EqualTo("top_left"), "left corner");
            Assert.That(NameAt(last.x + 1, last.y + 1), Is.EqualTo("top_left"), "top corner");
            Assert.That(NameAt(last.x + 1, -1), Is.EqualTo("top_right"), "right corner");
            Assert.That(NameAt(-1, -1), Is.EqualTo("bottom_right"), "bottom corner");
            Assert.That(NameAt(-2, last.y + 1), Is.EqualTo("bottom_left"), "farther past x = 0 than past the last y");
            Assert.That(NameAt(last.x + 2, last.y + 1), Is.EqualTo("top_right"), "farther past the last x");
            Assert.That(NameAt(last.x + 1, -2), Is.EqualTo("bottom_right"), "farther past y = 0");

            string NameAt(int x, int y) => map.Ground.GetTile(new Vector3Int(x, y, 0)).name;
        }

        /// <summary>An erased outer row leaves the tilemap's bounds as they were; the strip starts where tiles end.</summary>
        [Test]
        public void ErasedOuterRow_StripStartsAtTheMap()
        {
            var map = _maps.Create(_size);
            for (int y = 0; y < _size.y; y++)
            {
                map.Ground.SetTile(new Vector3Int(_size.x - 1, y, 0), null);
            }

            Assert.That(map.Ground.cellBounds.xMax, Is.EqualTo(_size.x), "precondition: the bounds are too large");

            _surroundings.Draw(map, Location(Edge()));

            Assert.That(map.Ground.GetTile(new Vector3Int(_size.x - 1, 5, 0)), Is.SameAs(_ground), "the strip's first cell");
            Assert.That(map.Ground.GetTile(new Vector3Int(_size.x - 2 + Depth, 5, 0)), Is.SameAs(_ground), "its last");
            Assert.That(map.Ground.HasTile(new Vector3Int(_size.x - 1 + Depth, 5, 0)), Is.False);
        }

        [Test]
        public void RoundedCorner_StripFollowsTheArc()
        {
            var map = _maps.Create(_size);
            var location = Location(Edge(), sideRadius: 8f, endRadius: 3f);

            _surroundings.Draw(map, location);

            var outline = location.Edges.OutlineOf(_size);
            int droppedByTheArc = 0;
            foreach (var cell in Around())
            {
                if (IsOnMap(cell))
                {
                    continue;
                }

                float distance = outline.Distance(Center(cell));
                Assert.That(map.Ground.HasTile(cell), Is.EqualTo(distance <= Depth), $"ground at {cell}, {distance} past the arc");
                droppedByTheArc += distance > Depth && Distance(cell) <= Depth ? 1 : 0;
            }

            Assert.That(droppedByTheArc, Is.GreaterThan(0), "the arc takes cells a sharp corner would have");
        }

        /// <summary>The map's own cells past the arc keep their tiles until it is wholly dark, under the shade, their props tinted.</summary>
        [Test]
        public void CutCorner_MapsOwnCellsDarken()
        {
            var cut = new int2(0, _size.y - 1);
            var kept = new int2(10, 8);
            var map = _maps.Create(_size);
            _maps.Paint(map.Walls, cut, _tree);
            _maps.Paint(map.Walls, kept, _tree);
            _maps.Paint(map.Decor, cut, _birch);
            var location = Location(Edge(), sideRadius: 8f);

            _surroundings.Draw(map, location);

            var cell = new Vector3Int(cut.x, cut.y, 0);
            Assert.That(location.Edges.OutlineOf(_size).Distance(Center(cell)), Is.GreaterThan(1f).And.LessThan(Depth), "precondition: past the arc, on the map");
            Assert.That(map.Ground.GetTile(cell), Is.SameAs(_maps.GroundTile));
            Assert.That(ShadeAt(map, cell), Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(map.Walls.GetTile(cell), Is.SameAs(_tree));
            Assert.That(map.Walls.GetColor(cell).r, Is.LessThan(1f), "a wall prop darkens");
            Assert.That(map.Decor.GetTile(cell), Is.SameAs(_birch));
            Assert.That(map.Decor.GetColor(cell), Is.EqualTo(map.Walls.GetColor(cell)), "and decor as much");
            var inner = new Vector3Int(kept.x, kept.y, 0);
            Assert.That(ShadeAt(map, inner), Is.EqualTo(0f));
            Assert.That(map.Walls.GetColor(inner), Is.EqualTo(Color.white));
        }

        /// <summary>
        /// Where it is wholly dark past the arc, the map's own props are left out: only their black shapes would show. Its ground stays under the shade, the rest of its props stay, and the prefab keeps them all.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void CutCorner_WhollyDark_MapsOwnPropsLeftOut(bool hasEdge)
        {
            var size = new int2(40, 40);
            var prefab = _maps.Create(size);
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    _maps.Paint(prefab.Walls, new int2(x, y), _tree);
                    _maps.Paint(prefab.Decor, new int2(x, y), _birch);
                }
            }

            var map = Object.Instantiate(prefab);
            _created.Add(map.gameObject);
            var location = Location(hasEdge ? Edge() : null, sideRadius: 30f);
            var outline = location.Edges.OutlineOf(size);

            _surroundings.Draw(map, location);

            int leftOut = 0;
            int darkened = 0;
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    float distance = outline.Distance(Center(cell));
                    bool isWhollyDark = ShadeAt(map, cell) == 1f;
                    Assert.That(map.Walls.HasTile(cell), Is.EqualTo(!isWhollyDark), $"the tree at {cell}, {distance} past the arc");
                    Assert.That(map.Decor.HasTile(cell), Is.EqualTo(!isWhollyDark), $"the decor at {cell}");
                    Assert.That(map.Ground.GetTile(cell), Is.SameAs(_maps.GroundTile), $"the ground at {cell}");
                    if (distance <= 0f)
                    {
                        Assert.That(map.Walls.GetColor(cell), Is.EqualTo(Color.white), $"{cell} is inside the outline");
                    }

                    if (distance > Depth)
                    {
                        Assert.That(isWhollyDark, Is.True, $"{cell}, {distance} past the arc");
                    }

                    leftOut += isWhollyDark ? 1 : 0;
                    darkened += distance > 0f && !isWhollyDark ? 1 : 0;
                }
            }

            Assert.That(leftOut, Is.GreaterThan(0), "precondition: the arc leaves cells in the dark");
            Assert.That(darkened, hasEdge ? Is.GreaterThan(0) : Is.EqualTo(0), "between the arc and the dark they only darken");
            Assert.That(CellsOf(prefab.Walls), Has.Count.EqualTo(size.x * size.y), "the prefab's own");
            Assert.That(CellsOf(prefab.Decor), Has.Count.EqualTo(size.x * size.y));
        }

        /// <summary>
        /// The map's ground blends half a cell past its own cells, so where those lie past the outline, the cells beside them are
        /// dark, however far past the strip.
        /// </summary>
        [Test]
        public void CutCorner_CellsBesideItsGround_Dark()
        {
            var map = _maps.Create(new int2(40, 40));
            var location = Location(Edge(), sideRadius: 30f);
            var beside = new Vector3Int(-1, 38, 0);

            _surroundings.Draw(map, location);

            Assert.That(location.Edges.OutlineOf(new int2(40, 40)).Distance(Center(beside)), Is.GreaterThan(Depth + 2f), "precondition: far past the strip");
            Assert.That(ShadeAt(map, beside), Is.EqualTo(1f));
            Assert.That(ShadeAt(map, new Vector3Int(-2, 38, 0)), Is.EqualTo(0f), "no farther");
        }

        /// <summary>Nor does the strip's own ground shine past its last cells.</summary>
        [Test]
        public void StripsRim_Dark()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            Assert.That(ShadeAt(map, new Vector3Int(10, -Depth - 1, 0)), Is.EqualTo(1f));
            Assert.That(ShadeAt(map, new Vector3Int(10, -Depth - 2, 0)), Is.EqualTo(0f));
        }

        /// <summary>A side without an edge is dark from the outline on: what the map has past its arc is covered whole.</summary>
        [Test]
        public void CutCorner_EmptySide_DarkAtOnce()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(null, sideRadius: 8f));

            Assert.That(ShadeAt(map, new Vector3Int(0, _size.y - 1, 0)), Is.EqualTo(1f));
            Assert.That(ShadeAt(map, new Vector3Int(10, 8, 0)), Is.EqualTo(0f));
        }

        [Test]
        public void ZeroRadius_SquareCorner()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Walls, new int2(0, 0), _tree);

            _surroundings.Draw(map, Location(Edge()));

            Assert.That(ShadeAt(map, Vector3Int.zero), Is.EqualTo(0f));
            Assert.That(map.Walls.GetColor(Vector3Int.zero), Is.EqualTo(Color.white));
            Assert.That(map.Ground.HasTile(new Vector3Int(-1, -1, 0)), Is.True);
        }

        [Test]
        public void Shade_DarkerWithDistance()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            for (int past = 0; past < Depth; past++)
            {
                var cell = new Vector3Int(10, -1 - past, 0);
                // The curve at the cell's center, as a share of the depth; here it is a straight line.
                float expected = (past + 0.5f) / Depth;
                Assert.That(ShadeAt(map, cell), Is.EqualTo(expected).Within(1e-3f), $"{past} cells past the map");
                if (past < Depth - 1)
                {
                    // Tint and shade darken alike in linear color: what is left of the picture's own light is the same.
                    var tint = map.Walls.GetColor(cell).linear;
                    var light = Color.Lerp(Color.white, _config.EdgeDarkness.linear, expected);
                    Assert.That(tint.r, Is.EqualTo(light.r).Within(1e-3f), $"{past} cells past the map");
                    Assert.That(tint.g, Is.EqualTo(light.g).Within(1e-3f), $"{past} cells past the map");
                    Assert.That(tint.a, Is.EqualTo(1f));
                }
            }
        }

        /// <summary>The shade is the config's darkness, thinned by the tile's alpha; a byte per channel in linear color, so within its step.</summary>
        [Test]
        public void Shade_InTheDarknessOfTheConfig()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var shade = map.transform.Find("EdgeShade").GetComponent<Tilemap>().GetColor(new Vector3Int(10, -1, 0));
            Assert.That(shade.r, Is.EqualTo(_config.EdgeDarkness.r).Within(0.02f));
            Assert.That(shade.g, Is.EqualTo(_config.EdgeDarkness.g).Within(0.02f));
            Assert.That(shade.b, Is.EqualTo(_config.EdgeDarkness.b).Within(0.02f));
        }

        /// <summary>Black comes out as black, not as the nearest color.</summary>
        [Test]
        public void BlackDarkness_ShadeExactlyBlack()
        {
            _config.EdgeDarkness = Color.black;
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var shade = map.transform.Find("EdgeShade").GetComponent<Tilemap>().GetColor(new Vector3Int(10, -Depth - 1, 0));
            Assert.That(shade, Is.EqualTo(Color.black));
        }

        /// <summary>A curve that is whole before the depth: the strip's props go on up to there and no farther, its ground up to the depth.</summary>
        [Test]
        public void WhollyDarkBeforeTheDepth_StripsPropsEndThere()
        {
            _config.EdgeFade = new AnimationCurve(new Keyframe(0f, 0f, 0f, 2f), new Keyframe(0.5f, 1f, 2f, 0f), new Keyframe(1f, 1f, 0f, 0f));
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            for (int past = 0; past < Depth; past++)
            {
                var cell = new Vector3Int(10, -1 - past, 0);
                bool isWhollyDark = past + 0.5f >= Depth * 0.5f;
                Assert.That(ShadeAt(map, cell), isWhollyDark ? Is.EqualTo(1f) : Is.LessThan(1f), $"{past} cells past the map");
                Assert.That(map.Walls.HasTile(cell), Is.EqualTo(!isWhollyDark), $"the tree {past} cells past the map");
                Assert.That(map.Ground.HasTile(cell), Is.True, $"the ground {past} cells past the map");
            }
        }

        /// <summary>One order for the shade, over every shipped map's floor with its blends and its edges', under the paths.</summary>
        [Test]
        public void ShadeOrder_AboveBlendsBelowPath()
        {
            var map = _maps.Create(_size);
            _surroundings.Draw(map, Location(Edge()));

            var renderer = map.transform.Find("EdgeShade").GetComponent<TilemapRenderer>();
            Assert.That(renderer.sortingLayerName, Is.EqualTo("Ground"));
            Assert.That(renderer.sortingOrder, Is.EqualTo(_config.EdgeShadeOrder));
            Assert.That(renderer.mode, Is.EqualTo(TilemapRenderer.Mode.Chunk));

            var shipped = new ShippedPresentation().LoadConfig();
            Assert.That(shipped.EdgeShadeOrder, Is.LessThan(shipped.PathOrder));
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is not LocationAsset { Map: { } painted } location)
                {
                    continue;
                }

                var blending = new HashSet<TileBase>();
                foreach (var cell in painted.Ground.cellBounds.allPositionsWithin)
                {
                    AddBlending(blending, painted.Ground.GetTile(cell) as MapTile);
                }

                foreach (var edge in new[] { location.Edges.TopLeft, location.Edges.TopRight, location.Edges.BottomRight, location.Edges.BottomLeft })
                {
                    AddBlending(blending, edge != null ? edge.Ground : null);
                }

                Assert.That(shipped.EdgeShadeOrder, Is.GreaterThan(painted.Ground.GetComponent<TilemapRenderer>().sortingOrder + blending.Count), location.name);
            }
        }

        [Test]
        public void OneCellDeep_NoDarkness()
        {
            var map = _maps.Create(_size);
            var edge = Edge();
            edge.Depth = 1;

            _surroundings.Draw(map, Location(edge));

            var past = new Vector3Int(10, -1, 0);
            Assert.That(map.Ground.GetTile(past), Is.SameAs(_ground));
            Assert.That(ShadeAt(map, past), Is.EqualTo(0f));
            Assert.That(map.Ground.HasTile(new Vector3Int(10, -2, 0)), Is.False);
        }

        [Test]
        public void EmptyGround_OnlyTheDarkness()
        {
            var map = _maps.Create(_size);
            var edge = Edge();
            edge.Ground = null;
            edge.Props.Clear();

            _surroundings.Draw(map, Location(edge));

            Assert.That(CellsOf(map.Ground), Has.Count.EqualTo(_size.x * _size.y));
            Assert.That(CellsOf(map.Walls), Is.Empty);
        }

        [Test]
        public void Prefab_Untouched()
        {
            var prefab = _maps.Create(_size);
            _maps.Paint(prefab.Walls, new int2(0, _size.y - 1), _tree);
            int children = prefab.transform.childCount;
            var drawn = Object.Instantiate(prefab);
            _created.Add(drawn.gameObject);

            _surroundings.Draw(drawn, Location(Edge(), sideRadius: 8f));

            Assert.That(CellsOf(drawn.Ground).Count, Is.GreaterThan(_size.x * _size.y), "precondition: drawn");
            Assert.That(CellsOf(prefab.Ground), Has.Count.EqualTo(_size.x * _size.y));
            Assert.That(CellsOf(prefab.Walls), Has.Count.EqualTo(1));
            Assert.That(prefab.Walls.GetColor(new Vector3Int(0, _size.y - 1, 0)), Is.EqualTo(Color.white));
            Assert.That(prefab.transform.childCount, Is.EqualTo(children));
        }

        [Test]
        public void SameLocation_SameTrees()
        {
            var location = Location(MixedEdge());
            var first = _maps.Create(_size);
            var second = _maps.Create(_size);

            _surroundings.Draw(first, location);
            _surroundings.Clear();
            _surroundings.Draw(second, location);

            Assert.That(Trees(second), Is.EqualTo(Trees(first)));
        }

        [Test]
        public void OtherLocation_OtherTrees()
        {
            var first = _maps.Create(_size);
            var second = _maps.Create(_size);

            _surroundings.Draw(first, Location(MixedEdge(), name: "field"));
            _surroundings.Clear();
            _surroundings.Draw(second, Location(MixedEdge(), name: "hub"));

            Assert.That(Trees(second), Is.Not.EqualTo(Trees(first)));
        }

        /// <summary>The strip isn't an even mix on the grid: gaps by the density, every prop there, off its cell's center by no more than the shift.</summary>
        [Test]
        public void MixedEdge_DensityWeightsAndShift()
        {
            var map = _maps.Create(new int2(60, 60));
            var edge = MixedEdge();

            _surroundings.Draw(map, Location(edge));

            int trees = 0;
            int birches = 0;
            int cells = 0;
            var offsets = new HashSet<Vector3>();
            var outline = new MapOutline(new int2(60, 60), 0f, 0f);
            for (int y = -Margin; y < 60 + Margin; y++)
            {
                for (int x = -Margin; x < 60 + Margin; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    float distance = outline.Distance(Center(cell));
                    if (distance <= 0f || distance > Depth - 1)
                    {
                        continue;
                    }

                    cells++;
                    var tile = map.Walls.GetTile(cell);
                    trees += tile == _tree ? 1 : 0;
                    birches += tile == _birch ? 1 : 0;
                    if (tile != null)
                    {
                        Vector3 offset = map.Walls.GetTransformMatrix(cell).GetColumn(3);
                        offsets.Add(offset);
                        // The cell's axes on the grid: half a unit across and a quarter up each.
                        Assert.That(Mathf.Abs(offset.x), Is.LessThanOrEqualTo(edge.PropShift + 1e-4f));
                        Assert.That(Mathf.Abs(offset.y), Is.LessThanOrEqualTo(edge.PropShift / 2f + 1e-4f));
                    }
                }
            }

            Assert.That((trees + birches) / (float)cells, Is.EqualTo(edge.Density).Within(0.08f));
            Assert.That(trees, Is.GreaterThan(birches), "the heavier prop is the commoner");
            Assert.That(birches, Is.GreaterThan(cells / 20));
            // Many places, but not one per prop: a tilemap searches its distinct transforms for every tile set.
            Assert.That(offsets.Count, Is.InRange(30, 64), "places in a cell");
        }

        [Test]
        public void Road_RunsOnByItsStep()
        {
            var road = _maps.CreateTile("road_tile", MapLayer.Ground);
            var map = _maps.Create(_size);
            _maps.Paint(map.Ground, new int2(0, 6), road);
            _maps.Paint(map.Ground, new int2(5, 0), road);
            var location = Location(Edge());
            AddRoad(location, new int2(0, 6), new int2(-1, 0));
            AddRoad(location, new int2(5, 0), new int2(-1, -1));

            _surroundings.Draw(map, location);

            for (int step = 1; step <= Depth; step++)
            {
                Assert.That(map.Ground.GetTile(new Vector3Int(-step, 6, 0)), Is.SameAs(road), $"{step} past the gate");
                Assert.That(map.Ground.GetTile(new Vector3Int(5 - step, -step, 0)), Is.SameAs(road), $"{step} down the diagonal");
                Assert.That(map.Ground.GetTile(new Vector3Int(-step, 5, 0)), Is.SameAs(_ground), "beside it the strip's ground");
            }

            Assert.That(map.Ground.HasTile(new Vector3Int(-Depth - 1, 6, 0)), Is.False, "it ends with the strip");
        }

        [Test]
        public void Road_NothingCoversIt()
        {
            var map = _maps.Create(_size);
            var location = Location(Edge());
            var start = new int2(0, 6);
            var step = new int2(-1, 0);
            AddRoad(location, start, step);

            _surroundings.Draw(map, location);

            int open = 0;
            foreach (var cell in Around())
            {
                float distance = Distance(cell);
                if (distance <= 0f || distance > Depth - 1)
                {
                    continue;
                }

                // The road's cells past the map and its last 8 on it.
                bool covers = false;
                for (int along = -7; along <= Depth; along++)
                {
                    covers |= Covers(new int2(cell.x, cell.y), start + along * step);
                }

                Assert.That(map.Walls.HasTile(cell), Is.EqualTo(!covers), $"{cell}");
                open += covers ? 1 : 0;
            }

            Assert.That(open, Is.GreaterThan(0), "precondition: there is a gap");
        }

        /// <summary>A road down the screen out of a rounded corner, as the field's will: clear past the arc too.</summary>
        [Test]
        public void DiagonalRoad_OutOfARoundedCorner_NothingCoversIt()
        {
            var road = _maps.CreateTile("road_tile", MapLayer.Ground);
            var map = _maps.Create(_size);
            _maps.Paint(map.Ground, int2.zero, road);
            var location = Location(Edge(), sideRadius: 6f, endRadius: 4f);
            var step = new int2(-1, -1);
            AddRoad(location, int2.zero, step);
            var outline = location.Edges.OutlineOf(_size);
            Assert.That(outline.Distance(new float2(0.5f, 0.5f)), Is.GreaterThan(0f), "precondition: its last cell on the map lies past the arc");

            _surroundings.Draw(map, location);

            var way = new List<int2>();
            for (int along = -7; along <= 0 || outline.Distance(new float2(along * step) + 0.5f) <= Depth; along++)
            {
                way.Add(along * step);
                if (along >= 0)
                {
                    Assert.That(map.Ground.GetTile(new Vector3Int(-along, -along, 0)), Is.SameAs(road), $"{along} down the road");
                }
            }

            Assert.That(way, Has.Count.GreaterThan(9), "precondition: it goes on past the map");
            int open = 0;
            foreach (var cell in Around())
            {
                float distance = outline.Distance(Center(cell));
                if (IsOnMap(cell) || distance <= 0f || distance > Depth - 1)
                {
                    continue;
                }

                bool covers = way.Exists(place => Covers(new int2(cell.x, cell.y), place));
                Assert.That(map.Walls.HasTile(cell), Is.EqualTo(!covers), $"{cell}");
                open += covers ? 1 : 0;
            }

            Assert.That(open, Is.GreaterThan(0), "precondition: there is a gap");
        }

        [Test]
        public void RoadGap_AsWideAsTheConfigSays()
        {
            _config.RoadGapDepth = 0;
            _config.RoadGapAside = 0;
            _config.RoadGapOnMap = 0;
            var map = _maps.Create(_size);
            var location = Location(Edge());
            AddRoad(location, new int2(0, 6), new int2(-1, 0));

            _surroundings.Draw(map, location);

            for (int past = 1; past < Depth; past++)
            {
                Assert.That(map.Walls.HasTile(new Vector3Int(-past, 6, 0)), Is.False, $"the road's own cell {past} past the map");
                Assert.That(map.Walls.HasTile(new Vector3Int(-past, 5, 0)), Is.True, "beside it");
                Assert.That(map.Walls.HasTile(new Vector3Int(-past, 7, 0)), Is.True, "on its other side");
            }
        }

        /// <summary>A draw that threw on the way left its cells gathered; the next map doesn't get them.</summary>
        [Test]
        public void DrawAfterAFailedOne_OnlyItsOwnCells()
        {
            var broken = _maps.Create(_size);
            Object.DestroyImmediate(broken.Decor.gameObject);
            Assert.That(() => _surroundings.Draw(broken, Location(Edge(), sideRadius: 8f)), Throws.Exception, "precondition: it fails halfway");
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(null));

            Assert.That(CellsOf(map.Ground), Has.Count.EqualTo(_size.x * _size.y));
            Assert.That(map.transform.Find("EdgeShade") == null, Is.True);
        }

        [Test]
        public void Clear_DestroysTheRuntimeTiles()
        {
            var map = _maps.Create(_size);
            _surroundings.Draw(map, Location(Edge()));
            var tile = map.transform.Find("EdgeShade").GetComponent<Tilemap>().GetTile(new Vector3Int(10, -2, 0));
            Assert.That(tile != null, Is.True, "precondition: shaded");

            _surroundings.Clear();

            Assert.That(tile == null, Is.True);
        }

        /// <summary>A prop's crown, some 7 cells tall and a cell to each side on the screen, is over the road's cell.</summary>
        private bool Covers(int2 prop, int2 road)
        {
            var offset = prop - road;
            int across = offset.x - offset.y;
            int up = offset.x + offset.y;
            return math.abs(across) <= 2 && up <= 1 && up >= -14;
        }

        private void AddBlending(HashSet<TileBase> blending, MapTile? tile)
        {
            if (tile != null && tile.Blend.Length > 0)
            {
                blending.Add(tile);
            }
        }

        private void AddRoad(LocationAsset location, int2 cell, int2 step)
        {
            location.Edges.Roads.Add(new LocationEdges.LeavingRoad { Cell = cell, Step = step });
        }

        /// <summary>An edge with the same prop on every cell, exactly on its center.</summary>
        private MapEdgeAsset Edge(MapTile? ground = null)
        {
            var edge = Create<MapEdgeAsset>("edge");
            edge.Depth = Depth;
            edge.Ground = ground != null ? ground : _ground;
            edge.Props.Add(new MapEdgeAsset.EdgeProp { Tile = _tree, Weight = 1f });
            edge.Density = 1f;
            return edge;
        }

        private MapEdgeAsset MixedEdge()
        {
            var edge = Edge();
            edge.Props[0].Weight = 3f;
            edge.Props.Add(new MapEdgeAsset.EdgeProp { Tile = _birch, Weight = 1f });
            edge.Density = 0.7f;
            edge.StandSize = 5f;
            edge.PropShift = 0.2f;
            return edge;
        }

        private LocationAsset Location(MapEdgeAsset? edge, float sideRadius = 0f, float endRadius = 0f, string name = "field")
        {
            var location = Create<LocationAsset>(name);
            location.Edges = new LocationEdges { TopLeft = edge, TopRight = edge, BottomRight = edge, BottomLeft = edge, SideRadius = sideRadius, EndRadius = endRadius };
            return location;
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            var created = ScriptableObject.CreateInstance<T>();
            created.name = name;
            _created.Add(created);
            return created;
        }

        private IEnumerable<Vector3Int> Around()
        {
            for (int y = -Margin; y < _size.y + Margin; y++)
            {
                for (int x = -Margin; x < _size.x + Margin; x++)
                {
                    yield return new Vector3Int(x, y, 0);
                }
            }
        }

        private bool IsOnMap(Vector3Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < _size.x && cell.y < _size.y;
        }

        private float2 Center(Vector3Int cell)
        {
            return new float2(cell.x + 0.5f, cell.y + 0.5f);
        }

        /// <summary>How far a cell's center is past the test map with sharp corners.</summary>
        private float Distance(Vector3Int cell)
        {
            return new MapOutline(_size, 0f, 0f).Distance(Center(cell));
        }

        /// <summary>The shade's alpha at a cell; 0 where there is none.</summary>
        private float ShadeAt(LocationMap map, Vector3Int cell)
        {
            var layer = map.transform.Find("EdgeShade");
            return layer != null && layer.GetComponent<Tilemap>().HasTile(cell) ? layer.GetComponent<Tilemap>().GetColor(cell).a : 0f;
        }

        private List<Vector3Int> CellsOf(Tilemap tilemap)
        {
            var cells = new List<Vector3Int>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(cell))
                {
                    cells.Add(cell);
                }
            }

            return cells;
        }

        private List<(Vector3Int Cell, string Tile, Matrix4x4 Transform)> Trees(LocationMap map)
        {
            var trees = new List<(Vector3Int, string, Matrix4x4)>();
            foreach (var cell in CellsOf(map.Walls))
            {
                trees.Add((cell, map.Walls.GetTile(cell).name, map.Walls.GetTransformMatrix(cell)));
            }

            Assert.That(trees, Is.Not.Empty);
            return trees;
        }
    }
}
