using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.Tilemaps;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A drawn map's tall grass and wheat leave Decor for strips of clumps. How the shader draws a clump: PlantShaderTests
    /// (PlayMode); that the map view and the loop call it: MapViewTests, PresentationLoopTests.
    /// </summary>
    public sealed class MeadowStripsTests
    {
        private const int KneeHeight = 22;
        private const int WaistHeight = 38;
        private const int WheatHeight = 31;
        private const float NearZoom = 5f;
        private const float WideZoom = 9f;
        // Rows of clumps are four art pixels apart, clumps in a row sixteen; a cell has room for this many.
        private const int FullCell = 16;
        // More than building all bands of the meadows of any case here takes, a few a frame.
        private const int EnoughFrames = 60;
        // The most bands built ahead in a frame.
        private const int FewBands = 4;

        private readonly int2 _size = new int2(56, 56);

        // Below, above, right and left of the screen over (28, 28) at the near zoom, the nearest first; 3 by 3 cells each.
        private readonly int2[] _around = { new int2(10, 10), new int2(45, 45), new int2(42, 14), new int2(12, 42) };
        private TestMaps _maps = null!;
        private PresentationRig _rig = null!;
        private MeadowStrips _meadows = null!;
        private MapTile _furrows = null!;
        private MapTile _grass = null!;
        private MapTile _highGrass = null!;
        private MapTile _wheat = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _rig = new PresentationRig();
            _meadows = _rig.Meadows;
            _furrows = _maps.CreateBlendTile("furrows_tile", _maps.GroundTile, 15);
            _grass = _maps.CreateMeadowTile("grass_tile", 70, KneeHeight);
            _highGrass = _maps.CreateMeadowTile("grass_high_tile", 32, WaistHeight);
            _wheat = _maps.CreateMeadowTile("wheat_tile", 0, WheatHeight, _furrows);
            _wheat.IsSown = true;
        }

        [TearDown]
        public void DestroyMaps()
        {
            _rig.Dispose();
            _maps.Dispose();
        }

        [Test]
        public void NoClumps_NoObject()
        {
            var map = _maps.Create(_size);
            _maps.PaintDecor(map, new int2(1, 1));

            _meadows.Draw(map);
            LookAt(new float2(1f, 1f), NearZoom);
            _meadows.Sync(false);

            Assert.That(new MeadowMeshes(map).Root, Is.Null);
            Assert.That(CellsOf(map.Decor), Has.Count.EqualTo(1));
        }

        [Test]
        public void Draw_CellsLeaveDecor_TheRestStays()
        {
            var map = _maps.Create(_size);
            var bush = new int2(3, 3);
            var other = new int2(20, 20);
            var grass = Block(new int2(4, 4), new int2(3, 2));
            var wheat = Block(new int2(30, 10), new int2(2, 2));
            Paint(map, _grass, grass);
            Paint(map, _wheat, wheat);
            _maps.PaintDecor(map, bush);
            _maps.PaintDecor(map, other);

            _meadows.Draw(map);

            Assert.That(CellsOf(map.Decor), Is.EquivalentTo(new[] { ToTilemap(bush), ToTilemap(other) }), "only the bushes stay");
        }

        /// <summary>Tall grass hides the ground, and more tiles that blend cost time in every frame.</summary>
        [Test]
        public void Draw_Grass_GroundStaysAsPainted()
        {
            var map = _maps.Create(_size);
            var dry = _maps.CreateBlendTile("dry_tile", _maps.GroundTile, 0);
            var onDry = new int2(5, 5);
            _maps.Paint(map.Ground, onDry, dry);
            Paint(map, _grass, Block(new int2(4, 4), new int2(3, 3)));
            Paint(map, _highGrass, Block(new int2(7, 4), new int2(3, 3)));

            _meadows.Draw(map);

            Assert.That(CellsOf(map.Ground, dry), Is.EqualTo(new[] { ToTilemap(onDry) }));
            Assert.That(CellsOf(map.Ground, _maps.GroundTile), Has.Count.EqualTo(_size.x * _size.y - 1), "every other cell");
        }

        [Test]
        public void Draw_Wheat_ItsSoilLiesUnderIt_NotUnderTheGrassBesideIt()
        {
            var map = _maps.Create(_size);
            var wheat = Block(new int2(8, 8), new int2(3, 2));
            Paint(map, _wheat, wheat);
            Paint(map, _grass, Block(new int2(8, 10), new int2(3, 2)));

            _meadows.Draw(map);

            Assert.That(CellsOf(map.Ground, _furrows), Is.EquivalentTo(wheat.Select(ToTilemap)));
            Assert.That(CellsOf(map.Ground, _maps.GroundTile), Has.Count.EqualTo(_size.x * _size.y - wheat.Count));
        }

        /// <summary>All meadows at once would take too long on the frame a map is entered.</summary>
        [Test]
        public void Meadow_BuiltOnceItComesNear_AndOnlyOnce()
        {
            var map = DrawMeadow(_grass, Block(new int2(50, 50), new int2(4, 4)));
            Build(new float2(2f, 2f));
            Assert.That(new MeadowMeshes(map).Count, Is.Zero, "far away");

            Build(new float2(26f, 26f));

            var built = new MeadowMeshes(map);
            Assert.That(built.Count, Is.EqualTo(1), "within a screen of the view");
            Assert.That(built.Near, Is.Not.Empty);
            Assert.That(built.Wide, Is.Not.Empty);
            var meshes = built.Near.Select(strip => strip.Mesh).ToList();

            Build(new float2(2f, 2f));
            Build(new float2(50f, 50f));

            var later = new MeadowMeshes(map);
            Assert.That(later.Count, Is.EqualTo(1));
            Assert.That(later.Near.Select(strip => strip.Mesh), Is.EqualTo(meshes), "the same meshes");
        }

        /// <summary>
        /// On a new map the camera is still where it was on the last one, and jumps to its target after the frame's syncs: what
        /// lies under it now is not seen.
        /// </summary>
        [Test]
        public void FirstSync_CameraAboutToJump_OnlyTheMeadowAtItsTargetIsBuilt()
        {
            var map = _maps.Create(_size);
            Paint(map, _grass, Block(new int2(4, 4), new int2(4, 4)));
            Paint(map, _grass, Block(new int2(48, 48), new int2(4, 4)));
            _meadows.Draw(map);
            LookAt(new float2(6f, 6f), NearZoom);
            _rig.Scene.CameraTarget.position = WorldOf(new float2(50f, 50f));

            _meadows.Sync(false);

            AssertBuilt(new MeadowMeshes(map).Near, new int2(48, 48));
        }

        /// <summary>A step of a glide or a pan moves the follow camera at once, also by more than a screen: the grass is there with it.</summary>
        [Test]
        public void CameraMovedFar_MeadowItWillShow_BuiltAtOnce()
        {
            var map = PaintMeadowsAround();
            _meadows.Draw(map);
            LookAt(new float2(28f, 28f), _rig.Config.MinZoom);
            _meadows.Sync(true);
            Assert.That(new MeadowMeshes(map).Count, Is.Zero, "precondition: no meadow on the screen");
            var target = _rig.Scene.CameraTarget;
            var step = WorldOf(new float2(43.5f, 15.5f)) - target.position;
            Assert.That(step.x, Is.GreaterThan(_rig.Scene.ScreenRect().width), "precondition: by more than a screen");

            target.position += step;
            _rig.Scene.FollowCamera.OnTargetObjectWarped(target, step);
            _meadows.Sync(false);

            var built = new MeadowMeshes(map);
            AssertBuilt(built.Near, new int2(42, 14));
            Assert.That(built.Wide, Is.Empty);
        }

        /// <summary>The way the camera goes damped, too: the grass it may show at the end of the frame is there.</summary>
        [Test]
        public void CameraAboutToMove_MeadowItWillShow_BuiltAtOnce()
        {
            var map = PaintMeadowsAround();
            _meadows.Draw(map);
            LookAt(new float2(28f, 28f), NearZoom);
            // Draws the new map, and nothing ahead.
            _meadows.Sync(true);
            Assert.That(new MeadowMeshes(map).Count, Is.Zero, "precondition: no meadow on the screen");

            _rig.Scene.CameraTarget.position = WorldOf(new float2(36f, 20f));
            _meadows.Sync(false);

            var built = new MeadowMeshes(map);
            AssertBuilt(built.Near, new int2(42, 14));
            Assert.That(built.Wide, Is.Empty);
        }

        /// <summary>Whoever sees a meadow sees its grass; nobody sees the other band height yet, nor what lies beside the screen.</summary>
        [Test]
        public void MeadowsOnScreen_BuiltAtOnce_InTheShownHeightOnly()
        {
            var map = PaintMeadowsAround();
            Paint(map, _grass, Block(new int2(26, 26), new int2(3, 3)));
            Paint(map, _grass, Block(new int2(31, 26), new int2(3, 3)));
            _meadows.Draw(map);
            LookAt(new float2(28f, 28f), NearZoom);

            _meadows.Sync(false);

            var drawn = new MeadowMeshes(map);
            AssertBuilt(drawn.Near, new int2(26, 26), new int2(31, 26));
            Assert.That(drawn.Wide, Is.Empty);
        }

        /// <summary>All at once they would take too long for one frame, and there is time until the camera is there.</summary>
        [Test]
        public void MeadowsBesideTheScreen_FewBandsAFrame_TheShownFirst_TheNearestFirst()
        {
            var map = PaintMeadowsAround();
            _meadows.Draw(map);
            LookAt(new float2(28f, 28f), NearZoom);
            int nearBefore = 0;
            int wideBefore = 0;
            for (int frame = 0; frame < EnoughFrames; frame++)
            {
                _meadows.Sync(false);

                var drawn = new MeadowMeshes(map);
                Assert.That(drawn.Near.Count - nearBefore + drawn.Wide.Count - wideBefore, Is.LessThanOrEqualTo(FewBands));
                Assert.That(drawn.Wide.Count == 0 || drawn.Near.Count == nearBefore, Is.True, "the shown height is whole before the other begins");
                nearBefore = drawn.Near.Count;
                wideBefore = drawn.Wide.Count;
            }

            var built = new MeadowMeshes(map);
            AssertBuilt(built.Near, _around);
            AssertBuilt(built.Wide, _around);
            Assert.That(built.Wide.Select(strip => strip.Renderer.gameObject.activeInHierarchy), Has.None.True, "the height that isn't seen");
            Assert.That(Sorted(built.Near), Is.EqualTo(Sorted(built.Wide)), "each whole in both");
        }

        /// <summary>The frames with a tick are the longest ones; but at a low frame rate every frame has one.</summary>
        [Test]
        public void TickFrame_NothingBuiltAhead_NeverTwiceInARow()
        {
            // Below the screen, with more bands than are built here.
            var map = DrawMeadow(_grass, Block(new int2(2, 2), new int2(10, 10)));
            LookAt(new float2(28f, 28f), NearZoom);
            // The nearest bands are the frayed tip's, where hardly a clump stands.
            _meadows.Sync(false);
            int before = new MeadowMeshes(map).Near.Count;
            foreach (var (isTickFrame, isBuilding) in new[] { (true, false), (true, true), (true, false), (false, true), (false, true), (true, false), (true, true) })
            {
                _meadows.Sync(isTickFrame);

                int built = new MeadowMeshes(map).Near.Count;
                Assert.That(built, isBuilding ? Is.GreaterThan(before) : Is.EqualTo(before));
                before = built;
            }
        }

        [Test]
        public void TickFrame_OnANewMap_WaitsThoughTheLastMapsDid()
        {
            _meadows.Draw(PaintMeadowsAround());
            LookAt(new float2(28f, 28f), NearZoom);
            _meadows.Sync(true);
            var map = PaintMeadowsAround();
            _meadows.Draw(map);

            _meadows.Sync(true);

            Assert.That(new MeadowMeshes(map).Count, Is.Zero);
        }

        /// <summary>What is seen can't wait.</summary>
        [Test]
        public void TickFrame_MeadowOnTheScreen_BuiltAtOnce()
        {
            var map = PaintMeadowsAround();
            Paint(map, _grass, Block(new int2(26, 26), new int2(3, 3)));
            _meadows.Draw(map);
            LookAt(new float2(28f, 28f), NearZoom);

            _meadows.Sync(true);

            AssertBuilt(new MeadowMeshes(map).Near, new int2(26, 26));
        }

        /// <summary>A line of cells runs across the screen on a slant, so most of the rectangle around it is empty.</summary>
        [Test]
        public void OnlyAnEmptyCornerOfItsRectangleOnScreen_NotBuilt()
        {
            var map = DrawMeadow(_grass, Block(new int2(20, 20), new int2(20, 1)));
            // Over the line's nearer half, higher than its farther end.
            LookAt(new float2(35.5f, 42.5f), NearZoom);

            _meadows.Sync(true);

            Assert.That(new MeadowMeshes(map).Count, Is.Zero);
        }

        /// <summary>Wherever the camera jumps, no grass is missing on its first frame there: neither blades, nor the frayed edge.</summary>
        [TestCase(NearZoom)]
        [TestCase(WideZoom)]
        public void CameraJumps_NothingMissingOnItsFirstFrame(float zoom)
        {
            var cells = Block(new int2(18, 22), new int2(16, 3)).Concat(Block(new int2(31, 25), new int2(3, 12))).ToList();
            var whole = BuildWhole(cells, zoom);
            int some = 0;
            for (int y = 4; y < _size.y; y += 6)
            {
                for (int x = 4; x < _size.x; x += 6)
                {
                    var map = DrawMeadow(_grass, cells);
                    LookAt(new float2(x, y), zoom);
                    _meadows.Sync(true);

                    int drawn = AssertNothingMissing(whole, map, zoom);
                    some += drawn > 0 && drawn < whole.Count ? 1 : 0;
                }
            }

            Assert.That(some, Is.Positive, "a part of it is drawn from somewhere");
        }

        /// <summary>A large meadow is walked over band by band: all of the grass is seen on every frame, and none builds many of the bands.</summary>
        [Test]
        public void WalkOverAMeadow_NothingMissing_FewBandsAFrame()
        {
            const float zoom = 2f;
            var cells = Block(new int2(16, 16), new int2(20, 20));
            var whole = BuildWhole(cells, zoom);
            var map = DrawMeadow(_grass, cells);
            int before = 0;
            int mostAtOnce = 0;
            for (float place = 12f; place < 42f; place += 0.25f)
            {
                LookAt(new float2(place, place), zoom);
                // Every frame has a tick, the slowest that is built ahead.
                _meadows.Sync(true);

                int drawn = AssertNothingMissing(whole, map, zoom);
                // The first frame shows what is on the screen at once.
                mostAtOnce = place > 12f ? math.max(mostAtOnce, drawn - before) : 0;
                before = drawn;
            }

            Assert.That(mostAtOnce, Is.InRange(1, FewBands));
            Assert.That(Sorted(new MeadowMeshes(map).Near), Is.EqualTo(whole.SelectMany(strip => strip.Clumps).OrderBy(clump => clump.Foot.y).ThenBy(clump => clump.Foot.x)), "the same grass as built at once");
        }

        /// <summary>The frame a map is entered on is the longest one.</summary>
        [Test]
        public void FirstSync_LargeMeadow_OnlyTheBandsInSightAreBuilt()
        {
            var cells = Block(new int2(16, 16), new int2(20, 20));
            var whole = BuildWhole(cells, NearZoom);
            var map = DrawMeadow(_grass, cells);
            LookAt(new float2(17f, 17f), 1f);

            _meadows.Sync(true);

            // Two units of the ground are on the screen, a band is a quarter high; the reach of the edge and the blades are more.
            Assert.That(AssertNothingMissing(whole, map, 1f), Is.InRange(1, 16));
            Assert.That(whole, Has.Count.GreaterThan(32), "precondition");
        }

        /// <summary>The camera zooms after the frame's syncs, so its own size is still the last frame's.</summary>
        [Test]
        public void ZoomOut_NothingMissingInTheFrameOfTheNotch([Values(NearZoom, WideZoom)] float zoom)
        {
            var cells = Block(new int2(16, 16), new int2(20, 20));
            var whole = BuildWhole(cells, zoom);
            var map = DrawMeadow(_grass, cells);
            LookAt(new float2(17f, 17f), 1f);
            _meadows.Sync(true);
            _rig.Scene.FollowCamera.Lens.OrthographicSize = zoom;

            _meadows.Sync(true);
            FinishFrame(1f);

            AssertNothingMissing(whole, map, zoom);
            AssertShownFor(map, zoom);
        }

        /// <summary>Another character is selected: every frame on the way there shows the grass, not only the last.</summary>
        [Test]
        public void CameraGlides_NothingMissingOnAnyFrame()
        {
            const float zoom = 2f;
            var cells = Block(new int2(16, 16), new int2(20, 20));
            var whole = BuildWhole(cells, zoom);
            var map = DrawMeadow(_grass, cells);
            LookAt(new float2(12f, 12f), zoom);
            _meadows.Sync(true);
            _rig.Scene.CameraTarget.position = WorldOf(new float2(34f, 34f));
            for (int frame = 0; frame < 30; frame++)
            {
                _meadows.Sync(true);
                // Eleven units away: less than half a screen in the first and longest step.
                FinishFrame(0.15f);

                AssertNothingMissing(whole, map, zoom);
            }
        }

        /// <summary>A meadow that reaches far away doesn't keep another one waiting that is nearer than its farther bands.</summary>
        [Test]
        public void TwoMeadowsBesideTheScreen_TheNearestBandsOfBothFirst()
        {
            var map = _maps.Create(_size);
            // Below the screen, going down from it, and one above it.
            Paint(map, _grass, Block(new int2(4, 4), new int2(15, 15)));
            Paint(map, _grass, Block(new int2(41, 41), new int2(3, 3)));
            _meadows.Draw(map);
            LookAt(new float2(28f, 28f), NearZoom);
            int frames = 0;
            while (new MeadowMeshes(map).Near.All(strip => !StandsIn(new[] { strip }, new int2(41, 41))) && frames < EnoughFrames)
            {
                _meadows.Sync(false);
                frames++;
            }

            var before = new MeadowMeshes(map).Near.Where(strip => !StandsIn(new[] { strip }, new int2(41, 41))).ToList();
            Build(new float2(28f, 28f));
            var whole = new MeadowMeshes(map).Near.Where(strip => !StandsIn(new[] { strip }, new int2(41, 41))).ToList();
            Assert.That(before.Count, Is.InRange(1, whole.Count / 2), "the rest of the larger one comes later");
        }

        /// <summary>What was left out comes with the first of its cells, in the same frame, though it is a tick's.</summary>
        [Test]
        public void CameraMovesOntoACell_BuiltInThatFrame()
        {
            var map = DrawMeadow(_grass, Block(new int2(20, 20), new int2(20, 1)));
            LookAt(new float2(35.5f, 42.5f), NearZoom);
            _meadows.Sync(true);
            // This one may build ahead, but nothing is near.
            LookAt(new float2(2f, 54f), 0.1f);
            _meadows.Sync(true);
            Assert.That(new MeadowMeshes(map).Count, Is.Zero, "precondition");

            LookAt(new float2(35.5f, 20.5f), NearZoom);
            _meadows.Sync(true);

            Assert.That(new MeadowMeshes(map).Near, Is.Not.Empty);
        }

        [Test]
        public void ZoomSwitch_BeforeTheOtherHeightIsBuilt_NoMeadowOnScreenBareOrTwice()
        {
            var map = PaintMeadowsAround();
            Paint(map, _grass, Block(new int2(26, 26), new int2(3, 3)));
            Paint(map, _grass, Block(new int2(31, 26), new int2(3, 3)));
            _meadows.Draw(map);
            // From near, out, and back when more is built.
            foreach (float zoom in new[] { NearZoom, WideZoom, WideZoom, WideZoom, NearZoom, WideZoom, NearZoom, NearZoom, WideZoom })
            {
                LookAt(new float2(28f, 28f), zoom);
                _meadows.Sync(false);

                var drawn = new MeadowMeshes(map);
                foreach (var start in new[] { new int2(26, 26), new int2(31, 26) })
                {
                    Assert.That(IsShown(drawn.Near, start), Is.EqualTo(zoom == NearZoom), $"the near strips of {start} at {zoom}");
                    Assert.That(IsShown(drawn.Wide, start), Is.EqualTo(zoom == WideZoom), $"the wide strips of {start} at {zoom}");
                }

                Assert.That(drawn.Near.Any(strip => strip.Renderer.gameObject.activeInHierarchy), Is.EqualTo(zoom == NearZoom), "the near strips of any");
                Assert.That(drawn.Wide.Any(strip => strip.Renderer.gameObject.activeInHierarchy), Is.EqualTo(zoom == WideZoom), "the wide strips of any");
            }
        }

        [Test]
        public void Zoom_SwitchesTheStrips_NothingDrawnTwice()
        {
            var map = DrawMeadow(_grass, Block(new int2(10, 10), new int2(6, 6)));
            Build(new float2(12f, 12f));
            var built = new MeadowMeshes(map);
            AssertShown(built, isWide: false);

            LookAt(new float2(12f, 12f), WideZoom);
            _meadows.Sync(false);
            AssertShown(built, isWide: true);

            LookAt(new float2(12f, 12f), NearZoom);
            _meadows.Sync(false);
            AssertShown(built, isWide: false);
            Assert.That(new MeadowMeshes(map).Near.Select(strip => strip.Mesh), Is.EqualTo(built.Near.Select(strip => strip.Mesh)), "built once");
            Assert.That(Sorted(built.Near), Is.EqualTo(Sorted(built.Wide)), "the same clumps in both");
        }

        [Test]
        public void MeadowBuiltAtTheWideZoom_ShowsTheWideStrips()
        {
            var map = DrawMeadow(_grass, Block(new int2(10, 10), new int2(6, 6)));
            LookAt(new float2(12f, 12f), WideZoom);

            _meadows.Sync(false);

            var drawn = new MeadowMeshes(map);
            Assert.That(drawn.Near, Is.Empty);
            Assert.That(drawn.Wide, Is.Not.Empty);
            Assert.That(drawn.Wide.Select(strip => strip.Renderer.gameObject.activeInHierarchy), Has.All.True);
        }

        /// <summary>A strip is sorted as one, so a row in two of them, or one out of its height, would cover what stands before it.</summary>
        [Test]
        public void EveryRow_WholeInTheBandItStandsIn_TheFarthestFirst()
        {
            var map = DrawMeadow(_grass, Block(new int2(9, 11), new int2(7, 5)));
            Build(new float2(12f, 13f));

            var drawn = new MeadowMeshes(map);
            foreach (var (strips, height) in new[] { (drawn.Near, 16), (drawn.Wide, 32) })
            {
                Assert.That(strips, Is.Not.Empty);
                var bands = new List<int>();
                foreach (var strip in strips)
                {
                    int band = Mathf.FloorToInt((float)strip.Clumps[0].Foot.y / height);
                    bands.Add(band);
                    Assert.That(strip.Clumps.Select(clump => Mathf.FloorToInt((float)clump.Foot.y / height)), Has.All.EqualTo(band), "in one band");
                    Assert.That(strip.Clumps.Select(clump => clump.Foot.y), Is.Ordered.Descending, "a nearer row covers a farther one");
                }

                Assert.That(bands, Is.Unique, "a strip for each band");
            }
        }

        [Test]
        public void EachMeadow_HasItsOwnStrips()
        {
            var map = _maps.Create(_size);
            Paint(map, _grass, Block(new int2(10, 14), new int2(3, 3)));
            // Touches the first only with a corner.
            Paint(map, _highGrass, Block(new int2(13, 17), new int2(2, 2)));
            Paint(map, _grass, Block(new int2(16, 8), new int2(3, 3)));

            _meadows.Draw(map);
            Build(new float2(14f, 13f));

            var drawn = new MeadowMeshes(map);
            Assert.That(drawn.Count, Is.EqualTo(2));
            foreach (var meadow in drawn.Near.GroupBy(strip => strip.Meadow))
            {
                Assert.That(meadow.SelectMany(strip => strip.Clumps).Select(clump => clump.Place.x > 15.5f && clump.Place.y < 12.5f).Distinct().Count(), Is.EqualTo(1), "nothing of the other one");
            }
        }

        /// <summary>
        /// Wheat and grass side by side are two meadows, whichever is found first (the rows are read from the lowest y on). Neither
        /// frays into the other: the same row and place there would be drawn twice, in strips that sort level.
        /// </summary>
        [TestCase(10, 14)]
        [TestCase(14, 10)]
        public void WheatBesideGrass_NeitherStandsOnTheOthersCells(int wheatY, int grassY)
        {
            var map = _maps.Create(_size);
            var wheat = Block(new int2(8, wheatY), new int2(10, 4));
            var grass = Block(new int2(10, grassY), new int2(10, 4));
            Paint(map, _wheat, wheat);
            Paint(map, _grass, grass);

            _meadows.Draw(map);
            Build(new float2(14f, 14f));

            var drawn = new MeadowMeshes(map);
            Assert.That(drawn.Count, Is.EqualTo(2));
            Assert.That(CellsOfClumps(drawn, isWheat: true).Intersect(grass), Is.Empty, "wheat on the grass's cells");
            Assert.That(CellsOfClumps(drawn, isWheat: false).Intersect(wheat), Is.Empty, "grass on the wheat's cells");
            AssertNoFootTwice(drawn);
        }

        /// <summary>Both edges could fray into the bare cells: each has grass on three sides of it and wheat on the fourth.</summary>
        [Test]
        public void BareCellsBetweenWheatAndGrass_NoFootTwice()
        {
            var map = _maps.Create(_size);
            var bare = Enumerable.Range(0, 5).Select(i => new int2(9 + 2 * i, 13)).ToList();
            Paint(map, _grass, Block(new int2(8, 10), new int2(11, 4)).Except(bare));
            Paint(map, _wheat, Block(new int2(8, 14), new int2(11, 4)));

            _meadows.Draw(map);
            Build(new float2(14f, 14f));

            var drawn = new MeadowMeshes(map);
            Assert.That(drawn.Count, Is.EqualTo(2));
            AssertNoFootTwice(drawn);
        }

        /// <summary>
        /// What stands among the clumps sorts by its foot, a strip by the middle of its bounds, near the far edge of its band: so of
        /// the grass behind somebody at most eight pixels are drawn over them, in the high bands too. Cells have their middles at
        /// the multiples of 16, and an exact tie would be drawn either way.
        /// </summary>
        [Test]
        public void Strips_SortByTheirBand_NeverLevelWithACellsMiddle()
        {
            var map = DrawMeadow(_grass, Block(new int2(10, 10), new int2(6, 6)));
            Build(new float2(12f, 12f));

            var drawn = new MeadowMeshes(map);
            foreach (var (strips, height) in new[] { (drawn.Near, 16), (drawn.Wide, 32) })
            {
                Assert.That(strips, Has.Count.GreaterThan(4));
                foreach (var strip in strips)
                {
                    int start = Mathf.FloorToInt((float)strip.Clumps[0].Foot.y / height) * height;
                    Assert.That(strip.SortHeight, Is.EqualTo(start + height * 0.75f - 4.25f).Within(0.01f), "in a wide one above its middle");
                    var renderer = strip.Renderer;
                    Assert.That(renderer.sortingLayerName, Is.EqualTo(_rig.Config.UnitLayer), "among the units");
                    Assert.That(renderer.sortingOrder, Is.Zero);
                    Assert.That(renderer.transform.position, Is.EqualTo(map.transform.position));
                }
            }
        }

        [Test]
        public void TwoDraws_AreAlike()
        {
            var cells = Block(new int2(10, 10), new int2(5, 7));
            var first = DrawMeadow(_grass, cells);
            Build(new float2(12f, 12f));
            var before = new MeadowMeshes(first).Clumps;

            var second = DrawMeadow(_grass, cells);
            Build(new float2(12f, 12f));

            Assert.That(before, Is.Not.Empty);
            Assert.That(new MeadowMeshes(second).Clumps, Is.EqualTo(before));
        }

        [Test]
        public void Clumps_FillAMeadow_NoTwoCellsAlike()
        {
            var map = DrawMeadow(_grass, Block(new int2(8, 8), new int2(9, 9)));
            Build(new float2(12f, 12f));

            var clumps = new MeadowMeshes(map).Clumps;
            var inside = clumps.Where(clump => IsWithin(clump.Cell, new int2(11, 11), new int2(3, 3))).ToList();
            Assert.That(inside, Has.Count.EqualTo(9 * FullCell).Within(9), "every place inside is taken");
            Assert.That(inside.Select(clump => clump.Height), Has.All.EqualTo(KneeHeight), "at its whole height");
            Assert.That(inside.Select(clump => clump.Sprite.x).Distinct().Count(), Is.EqualTo(4), "all sprites of the tile");
            Assert.That(inside.Select(clump => clump.Sprite.y), Has.All.EqualTo(70));
            var looks = inside.GroupBy(clump => clump.Cell).Select(cell => string.Join(" ", cell.Select(clump => clump.Sprite.x))).ToList();
            Assert.That(looks, Is.Unique);
        }

        /// <summary>Not the cells' saw teeth (Yura, 2026-12-23): the corner is rounded off, the sides fray, and the grass gets lower outward.</summary>
        [Test]
        public void GrassEdge_CornersRound_SidesFray_HeightsSlope()
        {
            var corner = new int2(6, 6);
            const int length = 14;
            var map = DrawMeadow(_grass, Block(corner, new int2(length, length)));
            Build(new float2(13f, 13f));

            var clumps = new MeadowMeshes(map).Clumps;
            var far = new Vector2(corner.x + length, corner.y + length);
            foreach (var tip in new[] { new Vector2(corner.x, corner.y), new Vector2(far.x, corner.y), new Vector2(corner.x, far.y), far })
            {
                Assert.That(clumps.Count(clump => Vector2.Distance(clump.Place, tip) < 0.25f), Is.Zero, $"nothing at the corner {tip}");
            }

            // Along a side away from the corners: some of the places within half a cell of it are taken, on both sides of it.
            var beside = clumps.Where(clump => clump.Place.y > corner.y + 2 && clump.Place.y < far.y - 2).ToList();
            Assert.That(beside.Count(clump => clump.Place.x < corner.x), Is.GreaterThan(5), "some stand past the cells");
            Assert.That(beside.Count(clump => clump.Place.x > corner.x && clump.Place.x < corner.x + 0.5f), Is.LessThan((length - 4) * FullCell / 2 - 5), "some within are missing");
            Assert.That(beside.Min(clump => clump.Place.x), Is.GreaterThan(corner.x - 0.8f));
            float edge = beside.Where(clump => clump.Place.x < corner.x + 0.1f).Average(clump => clump.Share);
            float further = beside.Where(clump => clump.Place.x > corner.x + 0.3f && clump.Place.x < corner.x + 0.6f).Average(clump => clump.Share);
            Assert.That(edge, Is.EqualTo(_rig.Config.GrassEdge.EdgeHeight).Within(0.1f));
            Assert.That(further, Is.GreaterThan(edge + 0.1f).And.LessThan(1f));
            Assert.That(beside.Where(clump => clump.Place.x > corner.x + 1.4f && clump.Place.x < far.x - 1.4f).Select(clump => clump.Share), Has.All.EqualTo(1f));
        }

        [Test]
        public void HighGrassEdge_CornersRound_TheTwoMeetHalfway()
        {
            var map = _maps.Create(_size);
            Paint(map, _grass, Block(new int2(5, 5), new int2(18, 18)));
            var corner = new int2(10, 10);
            const int length = 8;
            Paint(map, _highGrass, Block(corner, new int2(length, length)));
            _meadows.Draw(map);
            Build(new float2(14f, 14f));

            var clumps = new MeadowMeshes(map).Clumps;
            var high = clumps.Where(clump => clump.Sprite.height == WaistHeight).ToList();
            Assert.That(high.Count(clump => IsWithin(clump.Cell, new int2(12, 12), new int2(4, 4))), Is.EqualTo(16 * FullCell).Within(16));
            Assert.That(high.Count(clump => Vector2.Distance(clump.Place, new Vector2(corner.x, corner.y)) < 0.25f), Is.Zero, "no high clump at the corner");
            Assert.That(clumps.Count(clump => Vector2.Distance(clump.Place, new Vector2(corner.x, corner.y)) < 0.5f), Is.GreaterThan(8), "but knee-high ones");
            var side = clumps.Where(clump => clump.Place.y > corner.y + 2 && clump.Place.y < corner.y + length - 2 && clump.Place.x > corner.x - 0.7f && clump.Place.x < corner.x + 0.7f).ToList();
            Assert.That(side.Any(clump => clump.Sprite.height == WaistHeight && clump.Place.x < corner.x), Is.True, "they mix");
            Assert.That(side.Any(clump => clump.Sprite.height == KneeHeight && clump.Place.x > corner.x), Is.True, "both ways");
            float highEdge = side.Where(clump => clump.Sprite.height == WaistHeight && clump.Place.x < corner.x + 0.1f).Average(clump => (float)clump.Height);
            float kneeEdge = side.Where(clump => clump.Sprite.height == KneeHeight && clump.Place.x > corner.x - 0.1f).Average(clump => (float)clump.Height);
            Assert.That(highEdge, Is.EqualTo(WaistHeight * 0.6f).Within(4f));
            Assert.That(kneeEdge, Is.GreaterThan(KneeHeight).And.LessThanOrEqualTo(KneeHeight * 1.1f + 0.5f));
            Assert.That(highEdge - kneeEdge, Is.LessThan(5f), "no step");
        }

        /// <summary>However a map paints it, knee-high grass stands around the waist-high, which rises from it without a step.</summary>
        [Test]
        public void HighGrassUpToTheMeadowsEdge_HasAKneeHighRing()
        {
            var map = _maps.Create(_size);
            Paint(map, _grass, Block(new int2(5, 5), new int2(18, 18)));
            Paint(map, _highGrass, Block(new int2(5, 8), new int2(8, 12)));
            _meadows.Draw(map);
            Build(new float2(9f, 14f));

            // Beside the patch's straight side, which is the meadow's too.
            var clumps = new MeadowMeshes(map).Clumps.Where(clump => clump.Place.y > 11f && clump.Place.y < 17f).ToList();
            var high = clumps.Where(clump => clump.Sprite.height == WaistHeight).ToList();
            Assert.That(high.Where(clump => clump.Place.x < 5.5f), Is.Empty, "no high clump by the edge");
            Assert.That(clumps.Count(clump => clump.Sprite.height == KneeHeight && clump.Place.x > 5f && clump.Place.x < 5.5f), Is.GreaterThan(8), "but knee-high ones");
            Assert.That(high.Count(clump => clump.Cell.x == 7), Is.EqualTo(6 * FullCell).Within(6), "all high farther in");
            float lowest = high.Min(clump => clump.Place.x);
            Assert.That(high.Where(clump => clump.Place.x < lowest + 0.1f).Average(clump => (float)clump.Height), Is.LessThan(WaistHeight * 0.85f), "no step");
        }

        [Test]
        public void SownField_KeepsItsSidesStraight()
        {
            var corner = new int2(10, 10);
            var cells = new int2(6, 6);
            var map = DrawMeadow(_wheat, Block(corner, cells));
            Build(new float2(13f, 13f));

            var clumps = new MeadowMeshes(map).Clumps;
            const float loose = 0.12f;
            foreach (var clump in clumps)
            {
                Assert.That(clump.Place.x, Is.InRange(corner.x - loose, corner.x + cells.x + loose));
                Assert.That(clump.Place.y, Is.InRange(corner.y - loose, corner.y + cells.y + loose));
            }

            Assert.That(clumps, Has.Count.EqualTo(36 * FullCell).Within(36), "full to its corners");
            Assert.That(clumps.Select(clump => clump.Sprite.height), Has.All.EqualTo(WheatHeight));
        }

        /// <summary>What blocks inside a meadow stands in the grass, which is as high beside it as elsewhere.</summary>
        [Test]
        public void BlockedCell_StaysBare_TheGrassAroundItIsWhole()
        {
            var boulder = new int2(12, 12);
            var map = _maps.Create(_size, boulder);
            Paint(map, _grass, Block(new int2(8, 8), new int2(9, 9)).Where(cell => !cell.Equals(boulder)));
            _meadows.Draw(map);
            Build(new float2(12f, 12f));

            var clumps = new MeadowMeshes(map).Clumps;
            Assert.That(clumps.Where(clump => clump.Cell == ToTilemap(boulder)), Is.Empty);
            var around = clumps.Where(clump => IsWithin(clump.Cell, new int2(11, 11), new int2(3, 3))).ToList();
            Assert.That(around, Has.Count.EqualTo(8 * FullCell).Within(8));
            Assert.That(around.Select(clump => clump.Share), Has.All.EqualTo(1f));
            Assert.That(map.Walls.HasTile(ToTilemap(boulder)), Is.True);
        }

        /// <summary>The frayed edge goes onto the grass around, not onto a road, nor off the map; in what order the grounds blend doesn't matter.</summary>
        [Test]
        public void EdgePastTheCells_NotOnARoad_NorOffTheMap()
        {
            var map = _maps.Create(_size);
            var road = CreateRoad();
            var dry = _maps.CreateBlendTile("dry_tile", _maps.GroundTile, road.BlendOrder + 10);
            for (int x = 0; x < _size.x; x++)
            {
                _maps.Paint(map.Ground, new int2(x, 9), road);
                _maps.Paint(map.Ground, new int2(x, 14), dry);
            }

            Paint(map, _grass, Block(new int2(0, 10), new int2(20, 4)));
            _meadows.Draw(map);
            Build(new float2(8f, 12f));

            var cells = new MeadowMeshes(map).Clumps.Select(clump => clump.Cell).ToList();
            Assert.That(cells.Where(cell => cell.y == 9), Is.Empty, "the road");
            Assert.That(cells.Where(cell => cell.x < 0), Is.Empty, "off the map");
            Assert.That(cells.Where(cell => cell.y == 14), Is.Not.Empty, "dry grass");
        }

        /// <summary>
        /// Where the edge may not fray outwards it frays only inwards: chance never leaves the corners of a cell standing on a road.
        /// </summary>
        [Test]
        public void CellThatPointsIntoARoad_HasNoGrassInItsCorners()
        {
            var map = _maps.Create(_size);
            var road = CreateRoad();
            var points = Enumerable.Range(0, 8).Select(i => new int2(4 + 5 * i, 14)).ToList();
            var cells = Block(new int2(2, 10), new int2(42, 4)).Concat(points).ToList();
            foreach (var cell in Block(new int2(0, 6), new int2(48, 14)).Except(cells))
            {
                _maps.Paint(map.Ground, cell, road);
            }

            Paint(map, _grass, cells);
            _meadows.Draw(map);
            for (int x = 4; x < 44; x += 8)
            {
                Build(new float2(x, 12f));
            }

            var clumps = new MeadowMeshes(map).Clumps.Where(clump => clump.Cell.y == 14).ToList();
            Assert.That(clumps, Is.Not.Empty);
            foreach (var clump in clumps)
            {
                var inCell = clump.Place - (Vector2)(Vector2Int)clump.Cell;
                Assert.That(inCell.y > 0.8f && Mathf.Abs(inCell.x - 0.5f) > 0.3f, Is.False, $"{clump.Place}");
            }
        }

        /// <summary>Past the map's outline Decor's tiles are tinted dark; the clumps on such a cell are too.</summary>
        [Test]
        public void TintedCell_TintsItsClumps()
        {
            var map = _maps.Create(_size);
            var cells = Block(new int2(10, 10), new int2(5, 5));
            Paint(map, _wheat, cells);
            var dark = new Color(0.5f, 0.25f, 0f, 1f);
            var tinted = new Vector3Int(12, 12, 0);
            // As MapSurroundings darkens them.
            map.Decor.SetTiles(new[] { new TileChangeData(tinted, _wheat, dark, Matrix4x4.identity) }, true);
            Assert.That(map.Decor.GetColor(tinted), Is.EqualTo(dark), "precondition: the tile is tinted");

            _meadows.Draw(map);
            Build(new float2(12f, 12f));

            foreach (var clump in new MeadowMeshes(map).Clumps.Where(clump => IsWithin(clump.Cell, new int2(11, 11), new int2(3, 3))))
            {
                // One on the border of two cells takes either's.
                var inCell = clump.Place - (Vector2)(Vector2Int)clump.Cell;
                if (Mathf.Min(inCell.x, inCell.y, 1f - inCell.x, 1f - inCell.y) < 1e-3f)
                {
                    continue;
                }

                var wanted = clump.Cell == tinted ? dark.linear : Color.white;
                Assert.That(Vector4.Distance(clump.Tint, wanted), Is.LessThan(0.01f), $"{clump.Cell}");
            }
        }

        [Test]
        public void Strips_ShareOneMaterial_TheWindMovesIt()
        {
            var map = _maps.Create(_size);
            Paint(map, _grass, Block(new int2(10, 10), new int2(3, 3)));
            Paint(map, _wheat, Block(new int2(18, 10), new int2(3, 3)));
            _meadows.Draw(map);
            Build(new float2(14f, 11f));
            _rig.Wind.Sync(0.05f);

            var drawn = new MeadowMeshes(map);
            Assert.That(drawn.Count, Is.EqualTo(2));
            var material = drawn.Near.Concat(drawn.Wide).Select(strip => strip.Renderer.sharedMaterial).Distinct().Single();
            Assert.That(material.mainTexture, Is.SameAs(_grass.Clumps[0].texture));
            Assert.That(material.GetFloat("_WindTime"), Is.EqualTo(0.05f).Within(1e-5f));
        }

        [Test]
        public void Clear_DestroysMeshesAndMaterial()
        {
            var map = DrawMeadow(_grass, Block(new int2(10, 10), new int2(4, 4)));
            Build(new float2(12f, 12f));
            var drawn = new MeadowMeshes(map);
            var meshes = drawn.Near.Concat(drawn.Wide).Select(strip => strip.Mesh).ToList();
            var material = drawn.Near[0].Renderer.sharedMaterial;

            _meadows.Clear();

            Assert.That(meshes, Is.Not.Empty);
            Assert.That(meshes.Count(mesh => mesh != null), Is.Zero);
            Assert.That(material == null, Is.True);
            Assert.DoesNotThrow(() => _rig.Wind.Sync(0.05f), "it no longer writes to it");
            Assert.DoesNotThrow(() => _meadows.Sync(false), "nothing left to build");
        }

        [Test]
        public void SteadyFrame_NoAllocation()
        {
            var map = _maps.Create(_size);
            Paint(map, _grass, Block(new int2(10, 10), new int2(3, 3)));
            Paint(map, _grass, Block(new int2(50, 50), new int2(3, 3)));
            _meadows.Draw(map);
            Build(new float2(2f, 2f));
            _meadows.Sync(false);

            var built = new MeadowMeshes(map);
            Assert.That(built.Count, Is.EqualTo(1), "precondition: one built, one far away");
            Assert.That(built.Wide, Is.Not.Empty, "precondition: in both heights");
            Assert.That(() => _meadows.Sync(false), Is.Not.AllocatingGCMemory());
            var later = new MeadowMeshes(map);
            Assert.That(later.Near.Concat(later.Wide).Select(strip => strip.Mesh), Is.EqualTo(built.Near.Concat(built.Wide).Select(strip => strip.Mesh)), "nothing built");
        }

        /// <summary>Meadows beside the screen of a camera over (28, 28) at the near zoom, within a screen of it: <see cref="_around"/>.</summary>
        private LocationMap PaintMeadowsAround()
        {
            var map = _maps.Create(_size);
            // Not in their order, which would hide a wrong one.
            foreach (var start in _around.Reverse())
            {
                Paint(map, _grass, Block(start, new int2(3, 3)));
            }

            return map;
        }

        /// <summary>The meadows of strips, by the first cells of 3 by 3, in the order they were built.</summary>
        private void AssertBuilt(IReadOnlyList<MeadowMeshes.Strip> strips, params int2[] starts)
        {
            var built = strips.GroupBy(strip => strip.Meadow).ToList();
            Assert.That(built, Has.Count.EqualTo(starts.Length));
            for (int i = 0; i < starts.Length; i++)
            {
                Assert.That(StandsIn(built[i], starts[i]), Is.True, $"the meadow at {starts[i]} is number {i}");
            }
        }

        /// <summary>A band by the height on the map its strip is sorted by, in art pixels.</summary>
        private int BandOf(Mesh mesh)
        {
            return Mathf.RoundToInt(mesh.bounds.center.y * 64f);
        }

        private bool IsShown(IReadOnlyList<MeadowMeshes.Strip> strips, int2 start)
        {
            return strips.GroupBy(strip => strip.Meadow).Any(meadow => StandsIn(meadow, start) && meadow.All(strip => strip.Renderer.gameObject.activeInHierarchy));
        }

        private bool StandsIn(IEnumerable<MeadowMeshes.Strip> strips, int2 start)
        {
            return strips.SelectMany(strip => strip.Clumps).Any(clump => IsWithin(clump.Cell, start, new int2(3, 3)));
        }

        private List<int2> CellsOfClumps(MeadowMeshes drawn, bool isWheat)
        {
            return drawn.Clumps.Where(clump => clump.Sprite.height == WheatHeight == isWheat).Select(clump => new int2(clump.Cell.x, clump.Cell.y)).ToList();
        }

        private void AssertNoFootTwice(MeadowMeshes drawn)
        {
            foreach (var strips in new[] { drawn.Near, drawn.Wide })
            {
                Assert.That(strips, Is.Not.Empty);
                Assert.That(strips.SelectMany(strip => strip.Clumps).Select(clump => clump.Foot), Is.Unique);
            }
        }

        private MapTile CreateRoad()
        {
            var road = _maps.CreateBlendTile("road_tile", _maps.GroundTile, 30);
            road.IsBare = true;
            return road;
        }

        private LocationMap DrawMeadow(MapTile tile, IEnumerable<int2> cells)
        {
            var map = _maps.Create(_size);
            Paint(map, tile, cells);
            _meadows.Draw(map);
            return map;
        }

        private void Paint(LocationMap map, MapTile tile, IEnumerable<int2> cells)
        {
            foreach (var cell in cells)
            {
                _maps.Paint(map.Decor, cell, tile);
            }
        }

        /// <summary>The strips of a meadow of these cells for a zoom, all of them, on a map of its own.</summary>
        private List<(int Band, List<MeadowMeshes.Clump> Clumps)> BuildWhole(IEnumerable<int2> cells, float zoom)
        {
            var map = DrawMeadow(_grass, cells);
            Build(new float2(28f, 28f));
            var drawn = new MeadowMeshes(map);
            Assert.That(Sorted(drawn.Near), Is.Not.Empty.And.EqualTo(Sorted(drawn.Wide)), "precondition: whole in both");
            // The next map's drawing destroys the meshes.
            return (zoom >= _rig.Config.GrassWideZoom ? drawn.Wide : drawn.Near).Select(strip => (BandOf(strip.Mesh), strip.Clumps)).ToList();
        }

        /// <summary>
        /// That every band of a whole meadow with a clump on the screen is drawn on a map, by the bands' places; returns how many are.
        /// </summary>
        private int AssertNothingMissing(List<(int Band, List<MeadowMeshes.Clump> Clumps)> whole, LocationMap map, float zoom)
        {
            var drawn = map.GetComponentsInChildren<MeshRenderer>()
                .Where(renderer => renderer.name == "Strip")
                .Select(renderer => BandOf(renderer.GetComponent<MeshFilter>().sharedMesh)).ToList();
            Assert.That(drawn, Is.Unique, "no band twice");
            var screen = _rig.Scene.ScreenRect();
            foreach (var (band, clumps) in whole)
            {
                bool isSeen = clumps.Any(clump => screen.Overlaps(PictureOf(clump)));
                Assert.That(!isSeen || drawn.Contains(band), Is.True, $"the band at {band} from {screen.center} at {zoom}");
            }

            return drawn.Count;
        }

        /// <summary>What a clump may cover, bent as far as the wind and a body bend it.</summary>
        private Rect PictureOf(MeadowMeshes.Clump clump)
        {
            float lean = clump.Height * math.max(2f * _rig.Config.GrassLean, _rig.Config.GrassPressLean);
            float aside = clump.Sprite.width * 0.5f + lean;
            return new Rect((clump.Foot.x - aside) / 64f, clump.Foot.y / 64f, 2f * aside / 64f, clump.Height / 64f);
        }

        private void AssertShownFor(LocationMap map, float zoom)
        {
            var drawn = new MeadowMeshes(map);
            var shown = zoom >= _rig.Config.GrassWideZoom ? drawn.Wide : drawn.Near;
            Assert.That(shown.Select(strip => strip.Renderer.gameObject.activeInHierarchy), Is.Not.Empty.And.All.True, "the new zoom's strips");
        }

        /// <summary>Everything near a place, in both band heights.</summary>
        private void Build(float2 place)
        {
            LookAt(place, NearZoom);
            int frames = 0;
            do
            {
                _meadows.Sync(false);
                frames++;
            }
            while (!_meadows.IsSettled && frames < EnoughFrames);
            Assert.That(_meadows.IsSettled, Is.True, "all of it is built");
        }

        /// <summary>The camera stands over a place of the map, its target too.</summary>
        private void LookAt(float2 place, float zoom)
        {
            _rig.PlaceCamera(WorldOf(place), zoom);
            _rig.Scene.Camera.aspect = 4f / 3f;
        }

        /// <summary>What the follow camera does after a frame's syncs: the new zoom, and a share of the way to the target.</summary>
        private void FinishFrame(float share)
        {
            var camera = _rig.Scene.Camera;
            var target = _rig.Scene.CameraTarget.position + new Vector3(0f, 0f, -10f);
            camera.orthographicSize = _rig.Scene.FollowCamera.Lens.OrthographicSize;
            camera.transform.position = Vector3.Lerp(camera.transform.position, target, share);
            _rig.Scene.FollowCamera.ForceCameraPosition(camera.transform.position, Quaternion.identity);
        }

        private Vector3 WorldOf(float2 place)
        {
            return new Vector3((place.x - place.y) * 0.5f, (place.x + place.y) * 0.25f, 0f);
        }

        private void AssertShown(MeadowMeshes drawn, bool isWide)
        {
            Assert.That(drawn.Near, Is.Not.Empty);
            Assert.That(drawn.Wide, Is.Not.Empty);
            Assert.That(drawn.Near.Select(strip => strip.Renderer.gameObject.activeInHierarchy), Has.All.EqualTo(!isWide), "the near strips");
            Assert.That(drawn.Wide.Select(strip => strip.Renderer.gameObject.activeInHierarchy), Has.All.EqualTo(isWide), "the wide strips");
        }

        private List<MeadowMeshes.Clump> Sorted(IEnumerable<MeadowMeshes.Strip> strips)
        {
            return strips.SelectMany(strip => strip.Clumps).OrderBy(clump => clump.Foot.y).ThenBy(clump => clump.Foot.x).ToList();
        }

        private List<int2> Block(int2 start, int2 size)
        {
            return Enumerable.Range(0, size.x * size.y).Select(i => start + new int2(i % size.x, i / size.x)).ToList();
        }

        private bool IsWithin(Vector3Int cell, int2 start, int2 size)
        {
            return cell.x >= start.x && cell.x < start.x + size.x && cell.y >= start.y && cell.y < start.y + size.y;
        }

        private Vector3Int ToTilemap(int2 cell)
        {
            return new Vector3Int(cell.x, cell.y, 0);
        }

        private List<Vector3Int> CellsOf(Tilemap tilemap, TileBase? tile = null)
        {
            var cells = new List<Vector3Int>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(cell) && (tile == null || tilemap.GetTile(cell) == tile))
                {
                    cells.Add(cell);
                }
            }

            return cells;
        }
    }
}
