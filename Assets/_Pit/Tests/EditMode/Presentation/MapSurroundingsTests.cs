using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.Tilemaps;
using Is = UnityEngine.TestTools.Constraints.Is;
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
            _config.EdgeWallsOrder = 8;
            _config.RoadGapDepth = 7;
            _config.RoadGapAside = 2;
            _config.RoadGapOnMap = 8;
            _config.EdgeShadeMaterial = new Material(Shader.Find(PresentationRig.PathShader));
            _created.Add(_config.EdgeShadeMaterial);
            _surroundings = new MapSurroundings(_config, new EdgeShade(_config, new ViewDestroyer()), new EdgeWalls(_config));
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

            var shade = new DrawnShade(map);
            for (int y = 0; y < _size.y; y++)
            {
                var past = new Vector3Int(_size.x, y, 0);
                Assert.That(map.Ground.HasTile(past) || map.Walls.HasTile(past), Is.False, $"nothing at {past}");
                Assert.That(shade.Covers(past), Is.False, "the camera's background is the darkness");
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
            var shade = new DrawnShade(map);
            Assert.That(shade.Covers(cell), Is.True);
            Assert.That(shade.At(cut.x, cut.y + 1), Is.GreaterThan(0f).And.LessThan(1f), "its outer corner");
            Assert.That(map.Walls.GetTile(cell), Is.SameAs(_tree));
            Assert.That(map.Walls.GetColor(cell).r, Is.LessThan(1f), "a wall prop darkens");
            Assert.That(map.Decor.GetTile(cell), Is.SameAs(_birch));
            Assert.That(map.Decor.GetColor(cell), Is.EqualTo(map.Walls.GetColor(cell)), "and decor as much");
            var inner = new Vector3Int(kept.x, kept.y, 0);
            Assert.That(shade.Covers(inner), Is.False);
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

            var shade = new DrawnShade(map);
            int leftOut = 0;
            int darkened = 0;
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    float distance = outline.Distance(Center(cell));
                    // Props darken by half cells, so the last quarter of one rounds up to the depth.
                    bool isWhollyDark = distance >= (hasEdge ? Depth - 0.25f : 1e-4f);
                    Assert.That(map.Walls.HasTile(cell), Is.EqualTo(!isWhollyDark), $"the tree at {cell}, {distance} past the arc");
                    Assert.That(map.Decor.HasTile(cell), Is.EqualTo(!isWhollyDark), $"the decor at {cell}");
                    Assert.That(map.Ground.GetTile(cell), Is.SameAs(_maps.GroundTile), $"the ground at {cell}");
                    if (distance <= 0f)
                    {
                        Assert.That(map.Walls.GetColor(cell), Is.EqualTo(Color.white), $"{cell} is inside the outline");
                    }

                    if (distance > Depth + 1f)
                    {
                        Assert.That(shade.IsWhollyDark(cell), Is.True, $"{cell}, {distance} past the arc");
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
            var shade = new DrawnShade(map);
            Assert.That(shade.IsWhollyDark(beside), Is.True);
            Assert.That(shade.Covers(new Vector3Int(-2, 38, 0)), Is.False, "no farther");
        }

        /// <summary>Nor does the strip's own ground shine past its last cells.</summary>
        [Test]
        public void StripsRim_Dark()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var shade = new DrawnShade(map);
            Assert.That(shade.IsWhollyDark(new Vector3Int(10, -Depth - 1, 0)), Is.True);
            Assert.That(shade.Covers(new Vector3Int(10, -Depth - 2, 0)), Is.False);
        }

        /// <summary>A side without an edge is dark from the outline on: every cell corner past the arc, and only those.</summary>
        [Test]
        public void CutCorner_EmptySide_DarkAtOnce()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(null, sideRadius: 8f));

            var shade = new DrawnShade(map);
            var outline = new MapOutline(_size, 8f, 0f);
            Assert.That(shade.IsWhollyDark(new Vector3Int(0, _size.y - 1, 0)), Is.True);
            foreach (var (corner, alpha) in shade.Alphas)
            {
                Assert.That(alpha, Is.EqualTo(outline.Distance(corner) > 0f ? 1f : 0f), $"{corner}");
            }

            Assert.That(shade.Covers(new Vector3Int(10, 8, 0)), Is.False);
        }

        [Test]
        public void ZeroRadius_SquareCorner()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Walls, new int2(0, 0), _tree);

            _surroundings.Draw(map, Location(Edge()));

            Assert.That(new DrawnShade(map).Covers(Vector3Int.zero), Is.False);
            Assert.That(map.Walls.GetColor(Vector3Int.zero), Is.EqualTo(Color.white));
            Assert.That(map.Ground.HasTile(new Vector3Int(-1, -1, 0)), Is.True);
        }

        [Test]
        public void Shade_DarkerWithDistance()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var shade = new DrawnShade(map);
            for (int past = 0; past < Depth; past++)
            {
                Assert.That(shade.At(10, -past), Is.EqualTo((float)past / Depth).Within(1e-5f), $"the corner {past} cells past the map");
                var cell = new Vector3Int(10, -1 - past, 0);
                // The curve at the cell's center, as a share of the depth; here it is a straight line, so the shade is as dark there.
                float expected = (past + 0.5f) / Depth;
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

        /// <summary>
        /// Every corner of the shade has the curve's value at its own distance, not rounded: none inside the outline, all from
        /// the depth on, round the arcs too.
        /// </summary>
        [Test]
        public void Shade_EachCornerByItsOwnDistance()
        {
            var map = _maps.Create(_size);
            var location = Location(Edge(), sideRadius: 8f, endRadius: 3f);
            var outline = location.Edges.OutlineOf(_size);

            _surroundings.Draw(map, location);

            var shade = new DrawnShade(map);
            int inside = 0;
            int between = 0;
            int dark = 0;
            foreach (var (corner, alpha) in shade.Alphas)
            {
                float distance = outline.Distance(corner);
                Assert.That(alpha, Is.EqualTo(math.saturate(distance / Depth)).Within(1e-5f), $"{corner}, {distance} past the outline");
                Assert.That(distance > 0f || alpha == 0f, Is.True, $"{corner} is inside");
                Assert.That(distance < Depth || alpha == 1f, Is.True, $"{corner} is past the depth");
                inside += distance < 0f ? 1 : 0;
                between += distance > 0f && distance < Depth && math.abs(distance * 2f - math.round(distance * 2f)) > 0.1f ? 1 : 0;
                dark += distance > Depth ? 1 : 0;
            }

            Assert.That(inside, Is.GreaterThan(0), "the arc's cells reach into the map");
            Assert.That(between, Is.GreaterThan(0), "precondition: distances that are no half cells");
            Assert.That(dark, Is.GreaterThan(0));
        }

        /// <summary>
        /// Sides of different depths and one without an edge, on a map that isn't square: every corner of the shade is as dark as
        /// the side it is farthest past makes it, not as another side or the cell it was first covered for.
        /// </summary>
        [Test]
        public void Shade_EachCornerByItsOwnSide()
        {
            var map = _maps.Create(_size);
            var deep = Edge();
            var shallow = Edge();
            shallow.Depth = 2;
            var location = Location(deep);
            location.Edges.TopRight = shallow;
            location.Edges.BottomRight = null;

            _surroundings.Draw(map, location);

            var sharp = new MapOutline(_size, 0f, 0f);
            var sides = new HashSet<string>();
            foreach (var (corner, alpha) in new DrawnShade(map).Alphas)
            {
                float distance = sharp.Distance(corner);
                if (distance <= 0f)
                {
                    Assert.That(alpha, Is.EqualTo(0f), $"{corner} is on the map");
                    continue;
                }

                var edge = location.Edges.EdgeAt(corner, _size);
                float expected = edge != null ? math.saturate(distance / edge.Depth) : 1f;
                Assert.That(alpha, Is.EqualTo(expected).Within(1e-5f), $"{corner}, {distance} past the map");
                if (distance < 2f)
                {
                    sides.Add(edge == null ? "none" : edge == shallow ? "shallow" : "deep");
                }
            }

            Assert.That(sides, Is.EquivalentTo(new[] { "none", "shallow", "deep" }), "precondition: corners where the three differ");
        }

        /// <summary>
        /// Two triangles on every cell that lies past the outline wholly or in part, up to the row past the strip: no gap and no
        /// cell of its own brightness, since the corners are shared (<see cref="DrawnShade"/> refuses two vertices on one).
        /// </summary>
        [Test]
        public void Shade_EveryCellPastTheOutline_WhollyOrPartly()
        {
            var map = _maps.Create(_size);
            var location = Location(Edge(), sideRadius: 8f, endRadius: 3f);
            var outline = location.Edges.OutlineOf(_size);

            _surroundings.Draw(map, location);

            var shade = new DrawnShade(map);
            int crossed = 0;
            foreach (var cell in Around())
            {
                var low = new float2(cell.x, cell.y);
                float farthest = math.max(math.max(outline.Distance(low), outline.Distance(low + 1f)), math.max(outline.Distance(low + new float2(1f, 0f)), outline.Distance(low + new float2(0f, 1f))));
                float center = outline.Distance(low + 0.5f);
                if (center <= Depth + 1f)
                {
                    Assert.That(shade.Covers(cell), Is.EqualTo(farthest > 0f), $"{cell}, its farthest corner {farthest} past the outline");
                }

                crossed += center <= 0f && farthest > 0f ? 1 : 0;
            }

            Assert.That(crossed, Is.GreaterThan(0), "precondition: cells the arc cuts, their centers inside");
            foreach (var cell in shade.Cells)
            {
                var triangles = shade.TrianglesOf(cell);
                Assert.That(triangles, Has.Count.EqualTo(6), $"{cell}");
                Assert.That(math.abs(Cross(triangles, 0)) + math.abs(Cross(triangles, 3)), Is.EqualTo(2), $"{cell} covered whole");
                Assert.That(new HashSet<int2>(triangles), Has.Count.EqualTo(4), $"{cell}: all its corners");
            }

            int Cross(IReadOnlyList<int2> corners, int first)
            {
                var a = corners[first + 1] - corners[first];
                var b = corners[first + 2] - corners[first];
                return a.x * b.y - a.y * b.x;
            }
        }

        /// <summary>Each cell is split between its two corners most alike, along the arc and not across it, so the splits show as no zigzag.</summary>
        [Test]
        public void Shade_SplitAlongTheArc()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge(), sideRadius: 8f, endRadius: 3f));

            var shade = new DrawnShade(map);
            var ways = new HashSet<bool>();
            foreach (var cell in shade.Cells)
            {
                float rising = math.abs(shade.At(cell.x, cell.y) - shade.At(cell.x + 1, cell.y + 1));
                float falling = math.abs(shade.At(cell.x + 1, cell.y) - shade.At(cell.x, cell.y + 1));
                if (math.abs(rising - falling) < 1e-3f)
                {
                    continue;
                }

                // The corners on the split are in both triangles.
                int uses = 0;
                foreach (var corner in shade.TrianglesOf(cell))
                {
                    uses += corner.Equals(cell) ? 1 : 0;
                }

                Assert.That(uses == 2, Is.EqualTo(rising < falling), $"{cell}");
                ways.Add(uses == 2);
            }

            Assert.That(ways, Has.Count.EqualTo(2), "precondition: both ways");
        }

        /// <summary>The renderer's box holds the whole shade, so the camera never leaves out a part it sees.</summary>
        [Test]
        public void Shade_BoundsHoldEveryVertex()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var shade = new DrawnShade(map);
            Assert.That(shade.Mesh, Is.Not.Null);
            var bounds = shade.Renderer!.bounds;
            bounds.Expand(1e-3f);
            foreach (var vertex in shade.Mesh!.vertices)
            {
                Assert.That(bounds.Contains(shade.Renderer.transform.TransformPoint(vertex)), Is.True, $"{vertex}");
            }
        }

        /// <summary>The next map's shade is its own: nothing of the one before is left in it.</summary>
        [Test]
        public void Shade_DrawnAgain_OnlyItsOwn()
        {
            var first = _maps.Create(_size);
            var second = _maps.Create(new int2(12, 12));
            _surroundings.Draw(first, Location(Edge(), sideRadius: 8f));
            _surroundings.Clear();

            _surroundings.Draw(second, Location(Edge()));

            var alphas = new DrawnShade(second).Alphas;
            Assert.That(alphas, Is.Not.Empty);
            var outline = new MapOutline(new int2(12, 12), 0f, 0f);
            foreach (var (corner, alpha) in alphas)
            {
                Assert.That(alpha, Is.EqualTo(math.saturate(outline.Distance(corner) / Depth)).Within(1e-5f), $"{corner}");
            }
        }

        /// <summary>The shade is the config's darkness, thinned by its alpha; in linear color, which the project blends in and a mesh's colors are taken for.</summary>
        [Test]
        public void Shade_InTheDarknessOfTheConfig()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var darkness = _config.EdgeDarkness.linear;
            var colors = new DrawnShade(map).Colors;
            Assert.That(colors, Is.Not.Empty);
            foreach (var color in colors)
            {
                Assert.That(color.r, Is.EqualTo(darkness.r).Within(1e-5f));
                Assert.That(color.g, Is.EqualTo(darkness.g).Within(1e-5f));
                Assert.That(color.b, Is.EqualTo(darkness.b).Within(1e-5f));
            }
        }

        /// <summary>Black comes out as black, not as the nearest color.</summary>
        [Test]
        public void BlackDarkness_ShadeExactlyBlack()
        {
            _config.EdgeDarkness = Color.black;
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var colors = new DrawnShade(map).Colors;
            Assert.That(colors, Has.Some.EqualTo(Color.black));
            Assert.That(colors, Has.All.Matches<Color>(color => color.r == 0f && color.g == 0f && color.b == 0f));
        }

        /// <summary>A curve that is whole before the depth: the strip's props go on up to there and no farther, its ground up to the depth.</summary>
        [Test]
        public void WhollyDarkBeforeTheDepth_StripsPropsEndThere()
        {
            _config.EdgeFade = new AnimationCurve(new Keyframe(0f, 0f, 0f, 2f), new Keyframe(0.5f, 1f, 2f, 0f), new Keyframe(1f, 1f, 0f, 0f));
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            var shade = new DrawnShade(map);
            for (int past = 0; past < Depth; past++)
            {
                var cell = new Vector3Int(10, -1 - past, 0);
                bool isWhollyDark = past + 0.5f >= Depth * 0.5f;
                Assert.That(shade.IsWhollyDark(cell), Is.EqualTo(isWhollyDark), $"{past} cells past the map");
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

            var renderer = new DrawnShade(map).Renderer;
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer!.sortingLayerName, Is.EqualTo("Ground"));
            Assert.That(renderer.sortingOrder, Is.EqualTo(_config.EdgeShadeOrder));
            // Shared, not a copy: a copy would be left behind.
            Assert.That(renderer.sharedMaterial, Is.SameAs(_config.EdgeShadeMaterial));
            Assert.That(renderer.transform.localToWorldMatrix, Is.EqualTo(map.transform.localToWorldMatrix));

            var shipped = new ShippedPresentation().LoadConfig();
            // A hall's walls (EdgeWallsTests), paths, loot and shadows (MainSceneTests) follow on this layer in that order; props, decor and units have a layer above it.
            Assert.That(shipped.EdgeShadeOrder, Is.LessThan(shipped.PathOrder));
            Assert.That(shipped.GroundLayer, Is.EqualTo("Ground"));
            Assert.That(SortingLayer.GetLayerValueFromName("Ground"), Is.LessThan(SortingLayer.GetLayerValueFromName("Units")));
            // In one render queue, or the queue would decide before the order does.
            Assert.That(shipped.EdgeShadeMaterial.renderQueue, Is.EqualTo((int)UnityEngine.Rendering.RenderQueue.Transparent));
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

                var ground = painted.Ground.GetComponent<TilemapRenderer>();
                Assert.That(ground.sortingLayerName, Is.EqualTo(shipped.GroundLayer), location.name);
                Assert.That(ground.sharedMaterial.renderQueue, Is.EqualTo(shipped.EdgeShadeMaterial.renderQueue), location.name);
                Assert.That(shipped.EdgeShadeOrder, Is.GreaterThan(ground.sortingOrder + blending.Count), location.name);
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
            var shade = new DrawnShade(map);
            Assert.That(shade.At(10, 0), Is.EqualTo(0f));
            Assert.That(shade.At(10, -1), Is.EqualTo(0f), "to its end");
            Assert.That(shade.At(10, -2), Is.EqualTo(1f), "past it");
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
        public void Clear_DestroysTheShadesMesh()
        {
            var map = _maps.Create(_size);
            _surroundings.Draw(map, Location(Edge()));
            var mesh = new DrawnShade(map).Mesh;
            Assert.That(mesh != null, Is.True, "precondition: shaded");

            _surroundings.Clear();

            Assert.That(mesh == null, Is.True);
        }

        /// <summary>
        /// A hall's walls: each side's tiles one after another on the first cells past the map, by the cells' own x or y, and
        /// from the first again.
        /// </summary>
        [Test]
        public void Row_RepeatsAlongTheSide()
        {
            var map = _maps.Create(_size);
            var location = HallLocation();

            _surroundings.Draw(map, location);

            var walls = EdgeWallsOf(map);
            for (int x = 0; x < _size.x; x++)
            {
                Assert.That(NameAt(walls, x, _size.y), Is.EqualTo($"top_left_{x % 3}"));
                Assert.That(NameAt(walls, x, -1), Is.EqualTo($"bottom_right_{x % 3}"));
            }

            for (int y = 0; y < _size.y; y++)
            {
                Assert.That(NameAt(walls, _size.x, y), Is.EqualTo($"top_right_{y % 3}"));
                Assert.That(NameAt(walls, -1, y), Is.EqualTo($"bottom_left_{y % 3}"));
            }

            Assert.That(CellsOf(walls), Has.Count.EqualTo(2 * (_size.x + _size.y) + 4), "the four corners and no other cell");
            Assert.That(CellsOf(map.Walls), Is.Empty, "the fade and the pointer read these");
            Assert.That(CellsOf(map.Ground), Has.Count.EqualTo(_size.x * _size.y), "no ground under a wall");
        }

        /// <summary>Clockwise as the screen shows the map, whichever side the corner's cell belongs to.</summary>
        [Test]
        public void Corners_AtTheClockwiseEnd()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, HallLocation());

            var walls = EdgeWallsOf(map);
            Assert.That(NameAt(walls, _size.x, _size.y), Is.EqualTo("top_left_corner"), "the top corner");
            Assert.That(NameAt(walls, _size.x, -1), Is.EqualTo("top_right_corner"), "the right corner");
            Assert.That(NameAt(walls, -1, -1), Is.EqualTo("bottom_right_corner"), "the bottom corner");
            Assert.That(NameAt(walls, -1, _size.y), Is.EqualTo("bottom_left_corner"), "the left corner");
            float Height(int x, int y) => map.Ground.GetCellCenterWorld(new Vector3Int(x, y, 0)).y;
            Assert.That(Height(_size.x, _size.y), Is.GreaterThan(Height(-1, _size.y)), "the top corner is the highest on the screen");
            Assert.That(Height(-1, -1), Is.LessThan(Height(_size.x, -1)), "and the bottom one the lowest");
        }

        /// <summary>A wall is neither tinted nor moved, on whatever tile flags, and the map's own props beside it stay.</summary>
        [Test]
        public void RowTiles_FullColor()
        {
            var map = _maps.Create(_size);
            var beside = new int2(0, _size.y - 1);
            _maps.Paint(map.Walls, beside, _tree);

            _surroundings.Draw(map, HallLocation());

            var walls = EdgeWallsOf(map);
            foreach (var cell in CellsOf(walls))
            {
                Assert.That(walls.GetColor(cell), Is.EqualTo(Color.white), $"{cell}");
                Assert.That(walls.GetTransformMatrix(cell), Is.EqualTo(Matrix4x4.identity), $"{cell}");
            }

            var own = new Vector3Int(beside.x, beside.y, 0);
            Assert.That(map.Walls.GetTile(own), Is.SameAs(_tree));
            Assert.That(map.Walls.GetColor(own), Is.EqualTo(Color.white));
            Assert.That(new DrawnShade(map).Alphas, Has.All.Matches<KeyValuePair<int2, float>>(corner => corner.Value == 0f || Outside(corner.Key) > 1f), "no shade on the floor or under a wall");

            float Outside(int2 corner) => new MapOutline(_size, 0f, 0f).Distance(corner);
        }

        /// <summary>A side without walls gets none, and its corner with them.</summary>
        [Test]
        public void ForestSideBesideAHalls_NoWallOnIt()
        {
            var map = _maps.Create(_size);
            var location = HallLocation();
            location.Edges.TopRight = Edge();

            _surroundings.Draw(map, location);

            var walls = EdgeWallsOf(map);
            Assert.That(walls.HasTile(new Vector3Int(_size.x, 5, 0)), Is.False);
            Assert.That(walls.HasTile(new Vector3Int(_size.x, -1, 0)), Is.False, "the right corner is that side's");
            Assert.That(walls.HasTile(new Vector3Int(5, _size.y, 0)), Is.True);
        }

        /// <summary>A forest's edge adds no layer for walls.</summary>
        [Test]
        public void NoRow_NoWallsLayer()
        {
            var map = _maps.Create(_size);

            _surroundings.Draw(map, Location(Edge()));

            Assert.That(map.transform.Find("EdgeWalls") == null, Is.True);
        }

        /// <summary>A map drawn over another without a <see cref="MapSurroundings.Clear"/> between them leaves no mesh behind.</summary>
        [Test]
        public void DrawnAgainWithoutClear_EarlierMeshDestroyed()
        {
            var first = _maps.Create(_size);
            var second = _maps.Create(_size);
            _surroundings.Draw(first, Location(Edge()));
            var mesh = new DrawnShade(first).Mesh;
            Assert.That(mesh != null, Is.True, "precondition: shaded");

            _surroundings.Draw(second, Location(Edge()));

            Assert.That(mesh == null, Is.True, "the first map's");
            Assert.That(new DrawnShade(second).Mesh != null, Is.True, "the second has its own");
        }

        /// <summary>The first map of a session, too: the shade makes room for all its cells at the start and not cell by cell.</summary>
        [Test]
        public void Shade_CoveringCells_AllocatesNothing()
        {
            var map = _maps.Create(_size);
            var edges = Location(Edge(), sideRadius: 8f, endRadius: 3f).Edges;
            CoverAll(new EdgeShade(_config, new ViewDestroyer()));
            var shade = new EdgeShade(_config, new ViewDestroyer());
            shade.Begin(map, edges, edges.OutlineOf(_size), _size, Margin);

            Assert.That(() => CoverCells(shade), Is.Not.AllocatingGCMemory());

            // Once before, so that nothing is measured on its first call.
            void CoverAll(EdgeShade warm)
            {
                warm.Begin(map, edges, edges.OutlineOf(_size), _size, Margin);
                CoverCells(warm);
            }

            void CoverCells(EdgeShade covering)
            {
                for (int y = -Margin; y < _size.y + Margin; y++)
                {
                    for (int x = -Margin; x < _size.x + Margin; x++)
                    {
                        covering.Cover(new int2(x, y));
                    }
                }
            }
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

        /// <summary>Walls on every side: three tiles and a corner of its own for each, named by the side.</summary>
        private LocationAsset HallLocation()
        {
            var location = Location(null, name: "cellar");
            location.Edges.TopLeft = HallEdge("top_left");
            location.Edges.TopRight = HallEdge("top_right");
            location.Edges.BottomRight = HallEdge("bottom_right");
            location.Edges.BottomLeft = HallEdge("bottom_left");
            return location;
        }

        private MapEdgeAsset HallEdge(string side)
        {
            var edge = Create<MapEdgeAsset>(side);
            for (int i = 0; i < 3; i++)
            {
                edge.Row.Add(_maps.CreateTile($"{side}_{i}", MapLayer.Walls, 64));
            }

            edge.Corner = _maps.CreateTile(side + "_corner", MapLayer.Walls, 64);
            return edge;
        }

        private Tilemap EdgeWallsOf(LocationMap map)
        {
            var layer = map.transform.Find("EdgeWalls");
            Assert.That(layer != null, Is.True, "a layer for the walls");
            return layer!.GetComponent<Tilemap>();
        }

        private string NameAt(Tilemap tilemap, int x, int y)
        {
            var tile = tilemap.GetTile(new Vector3Int(x, y, 0));
            return tile != null ? tile.name : "none";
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
