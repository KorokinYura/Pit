using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.Tilemaps;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A drawn map's waters leave its Ground, each for one mesh with a baked picture. What the shader makes of it: WaterShaderTests
    /// (PlayMode); a watched location's: MapViewTests.
    /// </summary>
    public sealed class WaterSurfaceTests
    {
        private const string Waters = "Waters";
        private const int Half = 128;

        private readonly int2 _size = new int2(16, 16);

        private TestMaps _maps = null!;
        private PresentationConfig _config = null!;
        private Wind _wind = null!;
        private readonly GroundTiles _ground = new GroundTiles();
        private WaterCells _cells = null!;
        private WaterSurface _surface = null!;
        private WaterLook _marsh = null!;
        private MapTile _bed = null!;
        private MapTile _deep = null!;
        private MapTile _shallow = null!;
        private MapTile _covered = null!;
        private MapTile _lake = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _config = Object.Instantiate(new ShippedPresentation().LoadConfig());
            _wind = new Wind(_config, new WindLevel(_config, TestSettings.Make(), 1), new ViewDestroyer());
            _cells = new WaterCells();
            _surface = new WaterSurface(_config, _cells, _wind, new ViewDestroyer());
            _marsh = _maps.CreateWaterLook("marsh");
            _bed = _maps.CreateTile("bed_tile", MapLayer.Ground);
            _deep = _maps.CreateWaterTile("deep_tile", WaterDepth.Deep, _marsh, _bed);
            _shallow = _maps.CreateWaterTile("shallow_tile", WaterDepth.Shallow, _marsh, _bed);
            _covered = _maps.CreateWaterTile("covered_tile", WaterDepth.Covered, _marsh, _bed);
            _lake = _maps.CreateWaterTile("lake_tile", WaterDepth.Deep, _maps.CreateWaterLook("lake"), _maps.GroundTile);
        }

        [TearDown]
        public void DestroyMaps()
        {
            _surface.Clear();
            _wind.Dispose();
            _maps.Dispose();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void NoWater_NothingMade()
        {
            var map = _maps.Create(_size);
            int children = map.transform.childCount;
            int pictures = PictureCount();

            Draw(map);

            Assert.That(map.transform.childCount, Is.EqualTo(children));
            Assert.That(PictureCount(), Is.EqualTo(pictures));
            Assert.That(_surface.TryGetShallow(new int2(3, 3), out _), Is.False);
        }

        [Test]
        public void EmptyMap_NothingMade()
        {
            var map = _maps.CreateEmpty();

            Draw(map);

            Assert.That(map.transform.Find(Waters), Is.Null);
        }

        /// <summary>One object on the ground layer for all depths; its cells hold what lies under the water, the others what they held.</summary>
        [Test]
        public void Draw_OneMesh_TheUndersInItsCells()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(4, 4), new int2(7, 7));
            _maps.Paint(map.Ground, new int2(8, 5), _shallow);
            _maps.Paint(map.Ground, new int2(8, 6), _covered);

            Draw(map);

            var renderer = DrawnOn(map).Single();
            Assert.That(renderer.sortingLayerName, Is.EqualTo(_config.GroundLayer));
            Assert.That(renderer.sortingOrder, Is.EqualTo(_config.WaterOrder));
            Assert.That(renderer.sharedMaterial.shader, Is.SameAs(_config.WaterMaterial.shader));
            Assert.That(renderer.sharedMaterial, Is.Not.SameAs(_config.WaterMaterial), "play never changes the asset");
            for (int y = 0; y < _size.y; y++)
            {
                for (int x = 0; x < _size.x; x++)
                {
                    bool isWater = (x >= 4 && x <= 7 && y >= 4 && y <= 7) || (x == 8 && (y == 5 || y == 6));
                    Assert.That(map.Ground.GetTile(new Vector3Int(x, y, 0)), Is.SameAs(isWater ? _bed : _maps.GroundTile), $"({x}, {y})");
                }
            }
        }

        /// <summary>Who takes the tiles next, as the blend does, finds the ground under the water in them.</summary>
        [Test]
        public void Draw_TheTilesReadHoldTheUnders()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(4, 4), new int2(7, 7));
            _ground.Read(map.Ground);

            _surface.Draw(map, _ground);

            for (int i = 0; i < _ground.Tiles.Length; i++)
            {
                bool isWater = math.all(_ground.CellAt(i) >= 4 & _ground.CellAt(i) <= 7);
                Assert.That(_ground.Tiles[i], Is.SameAs(isWater ? _bed : _maps.GroundTile), _ground.CellAt(i).ToString());
            }
        }

        /// <summary>The map is read once for all: with water or without, only the tiles read before count, not what the map holds since.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void Draw_DoesNotReadTheMapAgain(bool hasWater)
        {
            var map = _maps.Create(_size);
            var water = _maps.Create(_size);
            Fill(water, _deep, new int2(4, 4), new int2(7, 7));
            _ground.Read((hasWater ? water : map).Ground);

            _surface.Draw(hasWater ? map : water, _ground);
            _surface.Finish();

            Assert.That((hasWater ? map : water).transform.Find(Waters) != null, Is.EqualTo(hasWater));
        }

        /// <summary>A diamond for each cell of the water and each one beside it, at a corner too; they lie where the grid has them.</summary>
        [Test]
        public void Mesh_CoversTheWaterAndItsBank()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(4, 5), new int2(6, 6));

            Draw(map);

            var mesh = MeshOf(DrawnOn(map).Single());
            Assert.That(mesh.vertexCount, Is.EqualTo(5 * 4 * 4));
            Assert.That(mesh.GetIndexCount(0), Is.EqualTo(5 * 4 * 6));
            Assert.That(mesh.isReadable, Is.False, "no second copy in memory");
            var grid = map.GetComponent<Grid>();
            Assert.That(mesh.bounds.min.y, Is.EqualTo(grid.CellToLocal(new Vector3Int(3, 4, 0)).y).Within(1e-4f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(grid.CellToLocal(new Vector3Int(8, 8, 0)).y).Within(1e-4f));
            Assert.That(mesh.bounds.min.x, Is.EqualTo(grid.CellToLocal(new Vector3Int(3, 8, 0)).x).Within(1e-4f));
            Assert.That(mesh.bounds.max.x, Is.EqualTo(grid.CellToLocal(new Vector3Int(8, 4, 0)).x).Within(1e-4f));
        }

        [Test]
        public void WaterAtTheMapsCorner_StaysOnTheMap()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, int2.zero, new int2(2, 2));

            Draw(map);

            Assert.That(MeshOf(DrawnOn(map).Single()).vertexCount, Is.EqualTo(4 * 4 * 4), "no bank where there is no ground");
        }

        /// <summary>Cells that touch only at a corner are one water; apart, or of another look, another one.</summary>
        [Test]
        public void Waters_ByTouchAndLook()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(1, 1), new int2(3, 3));
            Fill(map, _shallow, new int2(4, 4), new int2(5, 5));
            Fill(map, _deep, new int2(11, 1), new int2(13, 3));
            Fill(map, _lake, new int2(11, 4), new int2(13, 6));

            Draw(map);

            var drawn = DrawnOn(map);
            Assert.That(drawn.Select(renderer => renderer.name), Is.EquivalentTo(new[] { "marsh", "marsh", "lake" }));
            Assert.That(drawn.Select(renderer => renderer.sharedMaterial), Is.Unique, "each has its own picture");
            Assert.That(map.Ground.GetTile(new Vector3Int(12, 5, 0)), Is.SameAs(_maps.GroundTile), "the lake's own Under");
        }

        /// <summary>A dry cell between two waters belongs to the nearer one, on a tie to the first, or both would draw a shore there.</summary>
        [Test]
        public void BankBetweenTwoWaters_HasOneOwner()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(1, 1), new int2(3, 3));
            Fill(map, _lake, new int2(5, 1), new int2(7, 3));
            // At a corner of the first and a side of the second.
            _maps.Paint(map.Ground, new int2(5, 4), _lake);

            Draw(map);

            Assert.That(OwnersOf(new int2(4, 2)), Is.EqualTo(new[] { "marsh" }), "a tie");
            Assert.That(OwnersOf(new int2(4, 4)), Is.EqualTo(new[] { "lake" }), "nearer");
            for (int y = 0; y < _size.y; y++)
            {
                for (int x = 0; x < _size.x; x++)
                {
                    Assert.That(OwnersOf(new int2(x, y)).Count, Is.LessThan(2), $"({x}, {y})");
                }
            }
        }

        [Test]
        public void TryGetShallow_OnlyTheShallows()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(4, 4), new int2(7, 7));
            _maps.Paint(map.Ground, new int2(5, 5), _shallow);
            _maps.Paint(map.Ground, new int2(6, 6), _covered);

            Draw(map);

            Assert.That(_surface.TryGetShallow(new int2(5, 5), out var look), Is.True);
            Assert.That(_surface.HasShallow, Is.True);
            Assert.That((_surface.TryGetShallow(new float2(5f, 5.9f), out _), _surface.TryGetShallow(new float2(4.9f, 5.9f), out _)), Is.EqualTo((true, false)), "a place is in the cell it lies in");
            Assert.That(look, Is.SameAs(_marsh));
            foreach (var cell in new[] { new int2(4, 4), new int2(6, 6), new int2(3, 5), new int2(0, 0), new int2(-1, 5), new int2(16, 5) })
            {
                Assert.That(_surface.TryGetShallow(cell, out _), Is.False, cell.ToString());
            }

            Assert.That(() => { _surface.TryGetShallow(new int2(5, 5), out _); }, Is.Not.AllocatingGCMemory());
            _surface.Clear();
            Assert.That((_surface.TryGetShallow(new int2(5, 5), out _), _surface.HasShallow), Is.EqualTo((false, false)), "no map is drawn");
        }

        /// <summary>Under the far shore the bank hides as much of the water as it is high; at the near one nothing does.</summary>
        [Test]
        public void IsDrawnAt_InTheWater_NotOnTheBank()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(4, 4), new int2(11, 11));
            _maps.Paint(map.Ground, new int2(7, 9), _covered);
            _ground.Read(map.Ground);
            _surface.Draw(map, _ground);
            Assert.That(_surface.IsDrawnAt(new float2(8f, 8f)), Is.False, "not before the picture is ready");
            _surface.Finish();

            Assert.That(_surface.IsDrawnAt(new float2(8f, 8f)), Is.True);
            Assert.That((_surface.IsDrawnAt(new float2(7.5f, 9.5f)), _surface.IsDrawnAt(new float2(7.5f, 8.5f))), Is.EqualTo((false, true)), "planks lie over a covered cell, not over the one below it");
            Assert.That(_surface.IsDrawnAt(new float2(14.5f, 8f)), Is.False, "ashore");
            Assert.That(_surface.IsDrawnAt(new float2(-5f, 8f)), Is.False, "off the map");
            float withBank = FarEnd();
            _config.WaterEdge.BankHeight = 0f;
            float bank = new ShippedPresentation().LoadConfig().WaterEdge.BankHeight;
            Assert.That(FarEnd() - withBank, Is.EqualTo(bank * 0.5f / PlaceClumps.CellAbove).Within(0.1f));

            _surface.Clear();
            Assert.That(_surface.IsDrawnAt(new float2(8f, 8f)), Is.False, "no map is drawn");

            // Where the water ends straight up the screen from its middle.
            float FarEnd()
            {
                float end = 8f;
                while (end < _size.x && _surface.IsDrawnAt(new float2(end, end)))
                {
                    end += 0.02f;
                }

                return end;
            }
        }

        /// <summary>The look's tone for them with the bed through it; what the shader draws: WaterShaderTests.</summary>
        [Test]
        public void ColorOfShallows_ToneAndBed()
        {
            _config.ShallowTone = 3;
            _config.BedColor = new Color(0.5f, 0.6f, 0.1f);
            _marsh.Tones[3] = new Color(0f, 0.3f, 0.6f);
            _marsh.Clearness = 0.4f;

            var color = _surface.ColorOfShallows(_marsh);

            Assert.That(Vector4.Distance(color, new Color(0.2f, 0.42f, 0.4f, 1f)), Is.LessThan(1e-5f));
        }

        /// <summary>A water tile without a look, without an Under, or whose Under blends stays as painted; one warning for each tile.</summary>
        [Test]
        public void IncompleteTiles_StayAsPainted_OneWarningEach()
        {
            var map = _maps.Create(_size);
            var noLook = _maps.CreateWaterTile("no_look_tile", WaterDepth.Deep);
            noLook.Under = _bed;
            var noUnder = _maps.CreateWaterTile("no_under_tile", WaterDepth.Deep);
            noUnder.WaterLook = _marsh;
            var blending = _maps.CreateWaterTile("blending_tile", WaterDepth.Deep, _marsh, _maps.CreateBlendTile("dirt_tile", _maps.GroundTile, 1));
            var broken = new[] { noLook, noUnder, blending };
            for (int i = 0; i < broken.Length; i++)
            {
                _maps.Paint(map.Ground, new int2(2 * i, 1), broken[i]);
                _maps.Paint(map.Ground, new int2(2 * i, 5), broken[i]);
                LogAssert.Expect(LogType.Warning, new Regex(broken[i].name));
            }

            Draw(map);

            LogAssert.NoUnexpectedReceived();
            Assert.That(map.transform.Find(Waters), Is.Null);
            Assert.That(map.Ground.GetTile(new Vector3Int(2, 5, 0)), Is.SameAs(noUnder));
        }

        [Test]
        public void Clear_DestroysMeshPictureAndMaterial()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(4, 4), new int2(7, 7));
            Draw(map);
            var renderer = DrawnOn(map).Single();
            var mesh = MeshOf(renderer);
            var material = renderer.sharedMaterial;
            var picture = material.GetTexture("_Baked");
            Assert.That(picture != null, Is.True, "precondition");

            _surface.Clear();

            Assert.That(mesh == null, Is.True);
            Assert.That(picture == null, Is.True);
            Assert.That(material == null, Is.True);
        }

        /// <summary>The map may go before its pictures are baked, and another may take its place; there is nothing to finish then.</summary>
        [Test]
        public void ClearBeforeFinish_NothingLeft()
        {
            var map = _maps.Create(_size);
            Fill(map, _deep, new int2(4, 4), new int2(7, 7));
            _ground.Read(map.Ground);
            _surface.Draw(map, _ground);
            _ground.Write();
            var picture = DrawnOn(map).Single().sharedMaterial.GetTexture("_Baked");

            _surface.Clear();
            _surface.Finish();

            Assert.That(picture == null, Is.True);
            var next = _maps.Create(_size);
            Fill(next, _deep, new int2(4, 4), new int2(7, 7));
            Draw(next);
            Assert.That(DrawnOn(next).Single().sharedMaterial.GetTexture("_Baked") != null, Is.True);
        }

        /// <summary>The next map in place of the last: nothing of that one is left, nor any of its cells.</summary>
        [Test]
        public void DrawAgain_OnlyTheNewMapsWaters()
        {
            var first = _maps.Create(_size);
            Fill(first, _deep, new int2(1, 1), new int2(12, 12));
            Draw(first);
            var mesh = MeshOf(DrawnOn(first).Single());
            // Smaller, and not square: a row of it is not a row of the first.
            var size = new int2(9, 7);
            var second = _maps.Create(size);
            Fill(second, _shallow, new int2(4, 3), new int2(5, 4));

            Draw(second);

            Assert.That(mesh == null, Is.True);
            Assert.That(MeshOf(DrawnOn(second).Single()).vertexCount, Is.EqualTo(4 * 4 * 4));
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    bool isWater = x is 4 or 5 && y is 3 or 4;
                    Assert.That(second.Ground.GetTile(new Vector3Int(x, y, 0)), Is.SameAs(isWater ? _bed : _maps.GroundTile), $"({x}, {y}): the arrays kept from the larger map put nothing there");
                    Assert.That(_surface.TryGetShallow(new int2(x, y), out _), Is.EqualTo(isWater), $"({x}, {y})");
                }
            }
        }

        /// <summary>The job itself, on a Ground that starts below zero with two waters: only the second's cells, each where the grid has it.</summary>
        [Test]
        public void BuildWaterMesh_ADiamondForEachCellOfItsWater()
        {
            var start = new int2(-3, -2);
            const int width = 5;
            // From the lowest row up, as the Ground is read.
            using var numbers = new NativeArray<int>(new[]
            {
                1, 1, 0, 2, 2,
                1, 0, 0, 2, 0,
                0, 0, 2, 0, 0,
            }, Allocator.TempJob);
            var cells = new[] { new int2(0, -2), new int2(1, -2), new int2(0, -1), new int2(-1, 0) };
            using var places = new NativeArray<float3>(cells.Length * BuildWaterMesh.Corners, Allocator.TempJob);
            using var order = new NativeArray<uint>(cells.Length * BuildWaterMesh.Indices, Allocator.TempJob);

            new BuildWaterMesh
            {
                Numbers = numbers, Start = start, Width = width, Number = 2, First = new int2(-1, -2), End = new int2(2, 1),
                PixelsPerUnit = _config.ArtPixelsPerUnit, Places = places, Order = order,
            }.Schedule().Complete();

            var grid = _maps.CreateEmpty().GetComponent<Grid>();
            var corners = new[] { new Vector3Int(0, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0), new Vector3Int(1, 0, 0) };
            for (int i = 0; i < cells.Length; i++)
            {
                for (int corner = 0; corner < corners.Length; corner++)
                {
                    var expected = grid.CellToLocal(new Vector3Int(cells[i].x, cells[i].y, 0) + corners[corner]);
                    Assert.That(math.distance(places[i * corners.Length + corner], expected), Is.LessThan(1e-4f), $"corner {corner} of {cells[i]}");
                }

                var drawn = order.Skip(i * BuildWaterMesh.Indices).Take(BuildWaterMesh.Indices).Select(index => (int)index - i * corners.Length);
                Assert.That(drawn, Is.EqualTo(new[] { 0, 1, 2, 0, 2, 3 }), $"the two triangles of {cells[i]}");
            }
        }

        /// <summary>A straight shore runs along the painted cells' edge, and what no water touches is dry, whatever the noise.</summary>
        [Test]
        public void Bake_TheShoreStaysBesideThePaintedOne()
        {
            var kinds = KindsOf(new int2(6, 6), new int2(13, 13));

            var picture = Bake(kinds, int2.zero, _config.WaterEdge);

            for (int y = 0; y < _size.y; y++)
            {
                for (int x = 0; x < _size.x; x++)
                {
                    int beyond = math.max(math.max(6 - x, x - 13), math.max(6 - y, y - 13));
                    for (int i = 0; i < BakeWater.CellTexels * BakeWater.CellTexels; i++)
                    {
                        int water = TexelOf(picture, new int2(x, y), i).Water;
                        if (beyond > 1)
                        {
                            Assert.That(water, Is.Zero, $"no water beside ({x}, {y})");
                        }
                        else if (beyond <= -1)
                        {
                            Assert.That(water, Is.GreaterThanOrEqualTo(Half), $"a cell from the painted shore, at ({x}, {y})");
                        }
                    }
                }
            }
        }

        /// <summary>The cells' corner is cut and their straight side is not.</summary>
        [Test]
        public void Bake_CornersAreRounded()
        {
            var edge = _config.WaterEdge;
            edge.PatchNoise = 0f;

            var picture = Bake(KindsOf(new int2(6, 6), new int2(13, 13)), int2.zero, edge);

            Assert.That(TexelOf(picture, new int2(6, 6), 0).Water, Is.LessThan(Half), "the outermost corner is dry");
            Assert.That(TexelOf(picture, new int2(10, 6), 0).Water, Is.GreaterThanOrEqualTo(Half), "the first row in the middle of a side is water");
            Assert.That(TexelOf(picture, new int2(10, 5), BakeWater.CellTexels * (BakeWater.CellTexels - 1)).Water, Is.LessThan(Half), "the row before it is not");
        }

        /// <summary>The noise comes from the place on the map, so another rectangle shows the same water; two bakes of one are alike.</summary>
        [Test]
        public void Bake_AlikeInAnyRectangle()
        {
            var kinds = KindsOf(new int2(6, 6), new int2(13, 13));

            var whole = Bake(kinds, int2.zero, _config.WaterEdge);
            var part = Bake(kinds, new int2(4, 5), _config.WaterEdge);

            Assert.That(Bake(kinds, int2.zero, _config.WaterEdge), Is.EqualTo(whole));
            int width = _size.x * BakeWater.CellTexels;
            for (int y = 0; y < 4 * BakeWater.CellTexels; y++)
            {
                for (int x = 0; x < 4 * BakeWater.CellTexels; x++)
                {
                    Assert.That(part[y * width + x], Is.EqualTo(whole[(y + 5 * BakeWater.CellTexels) * width + x + 4 * BakeWater.CellTexels]), $"texel ({x}, {y})");
                }
            }
        }

        /// <summary>A ford goes over into the deep slowly, and water far from it has nothing of it.</summary>
        [Test]
        public void Bake_ShallowsFadeIntoTheDeep()
        {
            var kinds = KindsOf(new int2(1, 1), new int2(14, 14));
            for (int y = 1; y <= 14; y++)
            {
                for (int x = 1; x <= 4; x++)
                {
                    kinds[y * _size.x + x] = WaterCellKind.Shallow;
                }
            }

            var picture = Bake(kinds, int2.zero, _config.WaterEdge);

            int last = 256;
            for (int x = 3; x < 14; x++)
            {
                int shallow = TexelOf(picture, new int2(x, 8), 0).Shallow;
                Assert.That(shallow, Is.LessThanOrEqualTo(last), $"at {x}");
                last = shallow;
            }

            Assert.That(TexelOf(picture, new int2(3, 8), 0).Shallow, Is.GreaterThan(Half));
            Assert.That(last, Is.Zero, "far from the ford");
        }

        /// <summary>As the map view does, without the blend.</summary>
        private void Draw(LocationMap map)
        {
            _ground.Read(map.Ground);
            _surface.Draw(map, _ground);
            _ground.Write();
            _surface.Finish();
        }

        private void Fill(LocationMap map, MapTile tile, int2 first, int2 last)
        {
            for (int y = first.y; y <= last.y; y++)
            {
                for (int x = first.x; x <= last.x; x++)
                {
                    _maps.Paint(map.Ground, new int2(x, y), tile);
                }
            }
        }

        private MeshRenderer[] DrawnOn(LocationMap map)
        {
            return map.transform.Find(Waters).GetComponentsInChildren<MeshRenderer>();
        }

        private Mesh MeshOf(MeshRenderer renderer)
        {
            return renderer.GetComponent<MeshFilter>().sharedMesh;
        }

        private int PictureCount()
        {
            return Resources.FindObjectsOfTypeAll<Texture2D>().Length;
        }

        /// <summary>The looks of the waters that a cell belongs to.</summary>
        private List<string> OwnersOf(int2 cell)
        {
            using var numbers = _cells.CopyNumbers(Allocator.Temp);
            int number = numbers[cell.y * _size.x + cell.x];
            return Enumerable.Range(0, _cells.Waters.Count).Where(water => water + 1 == number).Select(water => _cells.Waters[water].Look.name).ToList();
        }

        /// <summary>A map of the test's size with a rectangle of deep water, its bank around it.</summary>
        private WaterCellKind[] KindsOf(int2 first, int2 last)
        {
            var kinds = new WaterCellKind[_size.x * _size.y];
            for (int y = 0; y < _size.y; y++)
            {
                for (int x = 0; x < _size.x; x++)
                {
                    var cell = new int2(x, y);
                    bool isWater = math.all(cell >= first & cell <= last);
                    bool isBank = math.all(cell >= first - 1 & cell <= last + 1);
                    kinds[y * _size.x + x] = isWater ? WaterCellKind.Deep : isBank ? WaterCellKind.Bank : WaterCellKind.Dry;
                }
            }

            return kinds;
        }

        /// <summary>As many cells as the map has, from a cell on.</summary>
        private WaterTexel[] Bake(WaterCellKind[] kinds, int2 first, WaterEdge edge)
        {
            using var cells = new NativeArray<WaterCellKind>(kinds, Allocator.TempJob);
            using var texels = new NativeArray<WaterTexel>(kinds.Length * BakeWater.CellTexels * BakeWater.CellTexels, Allocator.TempJob);
            new BakeWater { Cells = cells, Start = int2.zero, Size = _size, First = first, Width = _size.x, Edge = edge, Texels = texels }.Schedule(_size.y, 1).Complete();
            return texels.ToArray();
        }

        private WaterTexel TexelOf(WaterTexel[] picture, int2 cell, int texel)
        {
            int side = BakeWater.CellTexels;
            return picture[(cell.y * side + texel / side) * _size.x * side + cell.x * side + texel % side];
        }
    }
}
