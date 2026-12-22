using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.Tilemaps;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A Walls prop drawn in front of a unit (nearer to the viewer, its sprite over the unit's drawn body) turns
    /// see-through and comes back when the unit leaves. The drawn field map's Walls and Decor are cleared and painted with
    /// the shipped tiles around the hero's cell before the fade first reads the map, so only the test's props are drawn;
    /// no enemies spawn. The camera is on the hero unless a test moves it. The view root is moved and scaled off the grid's space, so every test crosses the conversion.
    /// </summary>
    public sealed class PropFadeTests
    {
        private const float TickSeconds = 0.1f;
        private const float FadeAlpha = 0.5f;
        // A full fade (1 to FadeAlpha) takes this long: alpha moves 2.5 per second.
        private const float FadeSeconds = 0.2f;
        // A color no frame writes: a cell left at it was not touched.
        private const float MarkerAlpha = 0.3f;
        // The share of a unit seen through two to four trees, and through five to eight: half of it.
        private const float VisibleShare = 0.5f;
        private const float MinAlpha = 0.02f;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private PropFade _fade = null!;
        private Tile _tree = null!;
        private Tile _bush = null!;
        private Entity _hero;
        private float _now;
        // Where the camera stands from the hero, in the view root's space.
        private Vector2 _cameraOffset;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _sim.DisableSystem<EnemySpawnSystem>();
            _rig = new PresentationRig();
            _rig.Config.PropFadeAlpha = FadeAlpha;
            _rig.Config.PropFadeSeconds = FadeSeconds;
            _rig.Config.PropFadeVisibleShare = VisibleShare;
            _rig.Config.PropFadeMinAlpha = MinAlpha;
            _cameraOffset = Vector2.zero;
            _rig.Scene.ViewRoot.position = new Vector3(3f, -2f, 0f);
            _rig.Scene.ViewRoot.localScale = new Vector3(2f, 2f, 1f);
            _frame = new PresentationFrame(_sim, _rig);
            _fade = new PropFade(_frame.Map, _frame.Props, _frame.Units, _frame.Watched, _rig.Scene, _rig.Config);
            // The shipped round-crowned tree: 144 px wide, wider than its cell.
            _tree = AssetDatabase.LoadAssetAtPath<Tile>(PlaceholderTiles.Folder + "tree_tile.asset");
            _bush = AssetDatabase.LoadAssetAtPath<Tile>(PlaceholderTiles.Folder + "bush_tile.asset");
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.Tick();
        }

        [TearDown]
        public void DisposeWorld()
        {
            _fade?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _fade = null!;
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void TreeInFrontOfUnit_Fades()
        {
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);

            Frame(0.1f, map => map.Walls.SetTile(tree, _tree));

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(0.75f).Within(1e-4f), "halfway: 0.1 s of a 0.2 s fade");
            Frame(1f);
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f), "at the fade alpha");
            Assert.That(Walls.GetTileFlags(tree) & TileFlags.LockColor, Is.EqualTo(TileFlags.None), "unlocked so its color shows");
        }

        /// <summary>
        /// The strip past the map stands on the same Walls: its trees fade over a unit at the map's last row and come back
        /// darkened as the strip draws them, not white.
        /// </summary>
        [Test]
        public void UnitBehindAStripTree_ItFades_BackToItsTint()
        {
            _sim.Teleport(_hero, new float2(18.5f, 0.6f));
            _sim.Tick();
            _now += 1f;
            _frame.Observe(_now);
            var own = new System.Collections.Generic.Dictionary<Vector3Int, Color>();
            foreach (var cell in Walls.cellBounds.allPositionsWithin)
            {
                if (cell.y < 0 && Walls.HasTile(cell))
                {
                    own.Add(cell, Walls.GetColor(cell));
                }
            }

            _frame.Sync(_now + TickSeconds);
            PointCamera();
            _fade.Sync(1f);

            var faded = new System.Collections.Generic.List<Vector3Int>();
            foreach (var tree in own)
            {
                var color = Walls.GetColor(tree.Key);
                Assert.That(new Color(color.r, color.g, color.b), Is.EqualTo(new Color(tree.Value.r, tree.Value.g, tree.Value.b)), $"{tree.Key} keeps its tint");
                if (color.a < 1f)
                {
                    Assert.That(color.a, Is.LessThanOrEqualTo(FadeAlpha + 1e-4f), $"{tree.Key}");
                    faded.Add(tree.Key);
                }
            }

            Assert.That(faded, Is.Not.Empty, "a strip tree is over the hero");
            Assert.That(faded, Has.Some.Matches<Vector3Int>(cell => own[cell].r < 1f), "and a darkened one");

            MoveHeroAway();
            Frame(1f);

            foreach (var cell in faded)
            {
                Assert.That(Walls.GetColor(cell), Is.EqualTo(own[cell]), $"{cell} is back at its own color");
            }
        }

        [Test]
        public void TreeOnSameRow_DrawnOverFeet_Fades()
        {
            // The hero near its cell's far corner; the wide tree on the same row of cells (equal x + y) stands nearer to the
            // viewer than the hero's feet and is drawn over them.
            var cell = HeroCell();
            _sim.Teleport(_hero, new float2(cell.x + 0.9f, cell.y + 0.9f));
            var tree = cell + new Vector3Int(1, -1, 0);

            Frame(1f, map => map.Walls.SetTile(tree, _tree));

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f));
        }

        [Test]
        public void TreeBehindUnit_StaysOpaque()
        {
            // Farther from the viewer: drawn behind the hero even where their pictures overlap.
            var tree = HeroCell() + new Vector3Int(1, 1, 0);

            Frame(1f, map => map.Walls.SetTile(tree, _tree));
            Frame(1f);

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f));
        }

        [Test]
        public void TreeInFrontButAside_StaysOpaque()
        {
            // Nearer to the viewer (smaller x + y) but far to the side on screen: its picture misses the hero's body.
            var tree = HeroCell() + new Vector3Int(4, -6, 0);

            Frame(1f, map => map.Walls.SetTile(tree, _tree));

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f));
        }

        [Test]
        public void UnitLeaves_TreeReturns()
        {
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);
            Frame(1f, map => map.Walls.SetTile(tree, _tree));
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f), "precondition: faded");

            MoveHeroAway();
            Frame(0.05f);

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(0.625f).Within(1e-4f), "a quarter of the way back");
            Frame(1f);
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f), "opaque again");
        }

        [Test]
        public void UnitLeaves_TreeReturnsToItsOwnAlpha()
        {
            // A tile painted half see-through comes back to its own alpha, not to opaque.
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);
            Frame(1f, map =>
            {
                map.Walls.SetTile(tree, _tree);
                map.Walls.RemoveTileFlags(tree, TileFlags.LockColor);
                map.Walls.SetColor(tree, new Color(1f, 1f, 1f, 0.8f));
            });
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f), "precondition: faded");

            MoveHeroAway();
            Frame(1f);

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(0.8f).Within(1e-4f));
        }

        [Test]
        public void ReturnedTree_NeverWrittenAgain()
        {
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);
            Frame(1f, map => map.Walls.SetTile(tree, _tree));
            MoveHeroAway();
            Frame(1f);
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f), "precondition: back");

            // Out of the faded set: a frame leaves a marked color alone.
            Mark(Walls, tree);
            int writes = _fade.Writes;
            Frame(1f);

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(MarkerAlpha));
            Assert.That(_fade.Writes, Is.EqualTo(writes));
        }

        [Test]
        public void SteadyFade_WritesNothing()
        {
            var left = HeroCell() + new Vector3Int(-1, -1, 0);
            var right = HeroCell() + new Vector3Int(0, -1, 0);
            Frame(1f, map =>
            {
                map.Walls.SetTile(left, _tree);
                map.Walls.SetTile(right, _tree);
            });
            Assert.That(_fade.Writes, Is.GreaterThan(0), "precondition: the trees faded");
            Assert.That(_fade.FadedCount, Is.EqualTo(2));

            // Every covered cell already at its target alpha.
            int writes = _fade.Writes;
            Frame(1f);
            Frame(1f);

            Assert.That(_fade.Writes, Is.EqualTo(writes));
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(AlphaUnder(4)).Within(1e-4f));
        }

        [Test]
        public void TwoTreesInFront_BothFade_BothReturn()
        {
            var left = HeroCell() + new Vector3Int(-1, -1, 0);
            var right = HeroCell() + new Vector3Int(0, -1, 0);

            Frame(0.1f, map =>
            {
                map.Walls.SetTile(left, _tree);
                map.Walls.SetTile(right, _tree);
            });
            float halfway = (1f + AlphaUnder(4)) / 2f;
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(halfway).Within(1e-4f), "a deeper fade takes as long");
            Assert.That(Walls.GetColor(right).a, Is.EqualTo(halfway).Within(1e-4f));
            Frame(1f);
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(AlphaUnder(4)).Within(1e-4f));
            Assert.That(Walls.GetColor(right).a, Is.EqualTo(AlphaUnder(4)).Within(1e-4f));

            MoveHeroAway();
            // Both leave the faded set in the same frame.
            Frame(1f);
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(1f));
            Assert.That(Walls.GetColor(right).a, Is.EqualTo(1f));
            Assert.That(_fade.FadedCount, Is.EqualTo(0));

            // And fade again when the hero comes back: neither was lost from the map's cells.
            _sim.Teleport(_hero, new float2(left.x + 1.5f, left.y + 1.5f));
            _sim.Tick();
            Frame(1f);
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(AlphaUnder(4)).Within(1e-4f));
            Assert.That(Walls.GetColor(right).a, Is.EqualTo(AlphaUnder(4)).Within(1e-4f));
        }

        /// <summary>However many trees stand over the hero, together they leave the share of it visible; one alone fades as ever.</summary>
        [TestCase(1, 1)]
        [TestCase(2, 4)]
        [TestCase(4, 4)]
        [TestCase(5, 8)]
        [TestCase(9, 16)]
        public void TreesOverUnit_FadeByTheirNumber(int count, int most)
        {
            var hero = HeroCell();
            // Straight down the screen from the hero, one behind the other, two abreast.
            var trees = new List<Vector3Int>();
            for (int i = 0; i < count; i++)
            {
                trees.Add(hero + new Vector3Int(-1 - i / 2, -1 - (i + 1) / 2, 0));
            }

            Frame(1f, map => trees.ForEach(tree => map.Walls.SetTile(tree, _tree)));

            Assert.That(PropsOver(_hero), Is.EqualTo(count), "precondition: all of them over the hero");
            float visible = 1f;
            foreach (var tree in trees)
            {
                Assert.That(Walls.GetColor(tree).a, Is.EqualTo(AlphaUnder(most)).Within(1e-4f), $"{tree}");
                visible *= 1f - Walls.GetColor(tree).a;
            }

            Assert.That(visible, Is.GreaterThanOrEqualTo(VisibleShare - 1e-4f));
        }

        [Test]
        public void MoreTreesThanTheShareAllows_LeastAlpha()
        {
            _rig.Config.PropFadeMinAlpha = 0.12f;
            var trees = new List<Vector3Int>();
            for (int i = 0; i < 6; i++)
            {
                trees.Add(HeroCell() + new Vector3Int(-1 - i / 2, -1 - (i + 1) / 2, 0));
            }

            Frame(1f, map => trees.ForEach(tree => map.Walls.SetTile(tree, _tree)));

            Assert.That(AlphaUnder(8), Is.LessThan(0.12f), "precondition");
            Assert.That(Walls.GetColor(trees[0]).a, Is.EqualTo(0.12f).Within(1e-4f));
        }

        [Test]
        public void SeveralUnitsUnderOneTree_FadesAsForOne()
        {
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);
            var hero = _sim.LocalPosition(_hero);
            var rat = _sim.SpawnEnemy("rat", "field", hero + new float2(0.2f, -0.2f));
            var other = _sim.SpawnEnemy("rat", "field", hero + new float2(-0.2f, 0.2f));
            _sim.Tick();

            Frame(1f, map => map.Walls.SetTile(tree, _tree));

            Assert.That(PropsOver(_hero) + PropsOver(rat) + PropsOver(other), Is.EqualTo(3), "precondition: over all three");
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f));
        }

        /// <summary>
        /// A tree over two units fades as far as the one under more trees needs, whichever of the two is looked at first: the
        /// hero under many and the rat under one, and the other way round.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TreeOverTwoUnits_LowestTarget(bool isHeroUnderMany)
        {
            PlaceAlongTheScreen(out var overHero, out var shared, out var overRat, out var rat);
            var others = isHeroUnderMany ? overHero : overRat;
            Frame(1f, map =>
            {
                map.Walls.SetTile(shared, _tree);
                others.ForEach(tree => map.Walls.SetTile(tree, _tree));
            });

            Assert.That(PropsOver(_hero), Is.EqualTo(isHeroUnderMany ? 5 : 1), "precondition");
            Assert.That(PropsOver(rat), Is.EqualTo(isHeroUnderMany ? 1 : 5), "precondition");
            Assert.That(Walls.GetColor(shared).a, Is.EqualTo(AlphaUnder(8)).Within(1e-4f));
        }

        /// <summary>
        /// The hero steps out from under its fifth tree and back, over the border of four: its other four keep their alpha, and
        /// the fifth stays faded over a rat, so nothing is written.
        /// </summary>
        [Test]
        public void ToAndFroOverTheBorder_WritesNothing()
        {
            PlaceAlongTheScreen(out var overHero, out var shared, out var overRat, out var rat);
            Frame(1f, map =>
            {
                map.Walls.SetTile(shared, _tree);
                overHero.ForEach(tree => map.Walls.SetTile(tree, _tree));
                overRat.ForEach(tree => map.Walls.SetTile(tree, _tree));
            });
            Assert.That(PropsOver(_hero), Is.EqualTo(5), "precondition");
            Assert.That(PropsOver(rat), Is.EqualTo(5), "precondition");
            Assert.That(Walls.GetColor(overHero[0]).a, Is.EqualTo(AlphaUnder(8)).Within(1e-4f), "precondition");
            var place = _sim.LocalPosition(_hero);
            int writes = _fade.Writes;

            for (int i = 0; i < 3; i++)
            {
                _sim.Teleport(_hero, place + new float2(-0.5f, 0.5f));
                _sim.Tick();
                Frame(1f);
                Assert.That(PropsOver(_hero), Is.EqualTo(4), "precondition: out from under one");
                _sim.Teleport(_hero, place);
                _sim.Tick();
                Frame(1f);
                Assert.That(PropsOver(_hero), Is.EqualTo(5), "precondition: under it again");
            }

            Assert.That(_fade.Writes, Is.EqualTo(writes));
        }

        /// <summary>From many trees to one: the slack doesn't keep a lone tree fainter than a lone tree is.</summary>
        [Test]
        public void ManyTreesThenOne_ItsOwnAlpha()
        {
            PlaceAlongTheScreen(out var overHero, out var shared, out _, out _);
            Frame(1f, map =>
            {
                map.Walls.SetTile(shared, _tree);
                overHero.ForEach(tree => map.Walls.SetTile(tree, _tree));
            });
            Assert.That(PropsOver(_hero), Is.EqualTo(5), "precondition");

            // To the rat's side of the shared tree.
            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(2f, -2f));
            _sim.Tick();
            Frame(1f);

            Assert.That(PropsOver(_hero), Is.EqualTo(1), "precondition: only the shared one");
            Assert.That(Walls.GetColor(shared).a, Is.EqualTo(FadeAlpha).Within(1e-4f));
        }

        [Test]
        public void UnitOffTheScreen_FadesNothing_UntilScrolledIn()
        {
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);
            _cameraOffset = new Vector2(0f, 30f);

            Frame(1f, map => map.Walls.SetTile(tree, _tree));

            Assert.That(PropsOver(_hero), Is.EqualTo(1), "precondition: it covers the hero");
            Assert.That(_fade.Writes, Is.EqualTo(0), "off the screen");
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f));

            _cameraOffset = Vector2.zero;
            Frame(1f);
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f), "scrolled in");

            _cameraOffset = new Vector2(0f, 30f);
            Frame(1f);
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f), "and out again");
            Assert.That(_fade.FadedCount, Is.EqualTo(0));
        }

        /// <summary>Just past the screen's side by the margin's width a unit counts already; the screen is the camera's, in the view root's space.</summary>
        [Test]
        public void UnitWithinTheMargin_Fades()
        {
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);
            var screen = _rig.Scene.ScreenRect();
            Assert.That(screen.width, Is.EqualTo(2f * _rig.Scene.Camera.orthographicSize * _rig.Scene.Camera.aspect / 2f).Within(1e-3f), "half the world's: the view root is twice as large");
            _rig.Config.PropFadeScreenMargin = 1f;
            // The hero's body is under a unit wide.
            _cameraOffset = new Vector2(screen.width / 2f + 1f, 0f);

            Frame(1f, map => map.Walls.SetTile(tree, _tree));

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f));

            _rig.Config.PropFadeScreenMargin = 0f;
            Frame(1f);
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f), "past the screen without the margin");
        }

        /// <summary>
        /// The field's lowest free rows, under the forest past its edge: where most trees stand over a unit, they leave the
        /// config's share of it visible, or what their least alpha lets through.
        /// </summary>
        [Test]
        public void ShippedField_LowestRows_EveryUnitVisible()
        {
            var shipped = new ShippedPresentation().LoadConfig();
            _rig.Config.PropFadeAlpha = shipped.PropFadeAlpha;
            _rig.Config.PropFadeVisibleShare = shipped.PropFadeVisibleShare;
            _rig.Config.PropFadeMinAlpha = shipped.PropFadeMinAlpha;
            _now += 1f;
            _frame.Observe(_now);
            Assert.That(_rig.Assets.TryGetLocation(new ContentId("field"), out var field), Is.True);
            var outline = field!.Edges.OutlineOf(new int2(field.Map!.Ground.cellBounds.xMax, field.Map.Ground.cellBounds.yMax));
            // The test content's field is smaller than the drawn map: the units go along its lowest rows.
            var units = new List<Entity>();
            for (int x = 1; x < 20; x++)
            {
                for (int y = 0; y < 3; y++)
                {
                    if (!Walls.HasTile(new Vector3Int(x, y, 0)) && outline.Distance(new float2(x + 0.5f, y + 0.5f)) < 0f)
                    {
                        units.Add(_sim.SpawnEnemy("rat", "field", new float2(x + 0.5f, y + 0.5f)));
                    }
                }
            }

            _sim.Teleport(_hero, new float2(16.5f, 4.5f));
            _sim.Tick();
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + TickSeconds);
            PointCamera();
            _rig.Scene.Camera.orthographicSize = 20f;
            _fade.Sync(1f);

            Assert.That(units, Has.Count.GreaterThan(5), "precondition: free places in the lowest rows");
            int most = 0;
            var over = new List<int>();
            foreach (var unit in units)
            {
                FindOver(unit, over);
                float visible = 1f;
                foreach (int prop in over)
                {
                    visible *= 1f - Walls.GetColor(_frame.Props.CellOf(prop)).a;
                }

                most = math.max(most, over.Count);
                Assert.That(visible, Is.GreaterThanOrEqualTo(math.min(shipped.PropFadeVisibleShare, math.pow(1f - shipped.PropFadeMinAlpha, over.Count)) - 0.01f), $"{_sim.LocalPosition(unit)} under {over.Count} trees");
            }

            Assert.That(most, Is.GreaterThan(16), "precondition: the thickest of the forest");
        }

        /// <summary>From the first fade on: the hero comes under its first trees, five of them, then nothing changes, then it leaves.</summary>
        [Test]
        public void Frame_AllocatesNothing()
        {
            PlaceAlongTheScreen(out var overHero, out var shared, out var overRat, out _);
            var place = _sim.LocalPosition(_hero);
            _sim.Teleport(_hero, place + new float2(12f, 12f));
            _sim.Tick();
            _cameraOffset = new Vector2(0f, 30f);
            Frame(1f, map =>
            {
                map.Walls.SetTile(shared, _tree);
                overHero.ForEach(tree => map.Walls.SetTile(tree, _tree));
                overRat.ForEach(tree => map.Walls.SetTile(tree, _tree));
            });
            Assert.That(_fade.Writes, Is.EqualTo(0), "precondition: nothing has faded yet");
            _sim.Teleport(_hero, place);
            _sim.Tick();
            _cameraOffset = Vector2.zero;
            SyncUnits();

            Assert.That(() => _fade.Sync(0.05f), Is.Not.AllocatingGCMemory(), "the first fade");
            Assert.That(_fade.FadedCount, Is.EqualTo(9), "precondition: they fade");
            Assert.That(() => _fade.Sync(1f), Is.Not.AllocatingGCMemory());
            Assert.That(() => _fade.Sync(1f), Is.Not.AllocatingGCMemory(), "settled");
            MoveHeroAway();
            SyncUnits();
            Assert.That(() => _fade.Sync(1f), Is.Not.AllocatingGCMemory(), "the way back");
        }

        [Test]
        public void LocationChange_ClearsFades()
        {
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);
            Frame(0.1f, map => map.Walls.SetTile(tree, _tree));
            Assert.That(Walls.GetColor(tree).a, Is.LessThan(1f), "precondition: fading");

            // Another group in the cellar, far from the cell the field's tree was faded at.
            var other = _sim.Hire("other", "warrior");
            var group = _sim.CreateGroup(other);
            _sim.SendGroup(group, "cellar");
            _sim.Observe(group);
            _sim.Tick();
            _sim.Teleport(other, new float2(tree.x + 8.5f, tree.y - 7.5f));
            _sim.Tick();

            // A marked cellar wall at the field tree's cell: a fade kept from the field would write it back toward opaque.
            Frame(1f, map =>
            {
                map.Walls.SetTile(tree, _tree);
                Mark(map.Walls, tree);
            });
            Frame(1f);

            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(MarkerAlpha));
            Assert.That(_fade.FadedCount, Is.EqualTo(0));
        }

        [Test]
        public void FadeSecondsZero_Instant()
        {
            _rig.Config.PropFadeSeconds = 0f;
            var tree = HeroCell() + new Vector3Int(-1, -1, 0);

            Frame(0f, map => map.Walls.SetTile(tree, _tree));
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(FadeAlpha).Within(1e-4f), "faded at once");

            MoveHeroAway();
            Frame(0f);
            Assert.That(Walls.GetColor(tree).a, Is.EqualTo(1f), "back at once");
        }

        [Test]
        public void Decor_NeverFades()
        {
            var bush = HeroCell() + new Vector3Int(-1, -1, 0);

            Frame(1f, map => map.Decor.SetTile(bush, _bush));
            Frame(1f);

            Assert.That(_frame.Map.Instance!.Decor.GetColor(bush).a, Is.EqualTo(1f));
        }

        [Test]
        public void NoUnits_WritesNothing()
        {
            // Nothing drawn and nothing faded: a marked wall where a tree would cover the hero is never written.
            var cell = HeroCell() + new Vector3Int(-1, -1, 0);
            _sim.EntityManager.DestroyEntity(_hero);

            Frame(1f, map =>
            {
                map.Walls.SetTile(cell, _tree);
                Mark(map.Walls, cell);
            });
            Frame(1f);

            Assert.That(_frame.Units.Visible, Is.Empty, "precondition: no unit drawn");
            Assert.That(Walls.GetColor(cell).a, Is.EqualTo(MarkerAlpha));
            Assert.That(_fade.Writes, Is.EqualTo(0));
        }

        private Tilemap Walls => _frame.Map.Instance!.Walls;

        /// <summary>The alpha of each of so many trees that together leave the visible share, no more than a lone tree's.</summary>
        private float AlphaUnder(int trees)
        {
            return math.min(FadeAlpha, 1f - math.pow(VisibleShare, 1f / trees));
        }

        /// <summary>
        /// The hero and a rat two units to its right on the screen (the view root's scale off, so the bodies keep the trees'
        /// measure), and cells for trees in front: four over the hero only, still over it half a unit to the left; one over
        /// both that this step leaves; four over the rat only.
        /// </summary>
        private void PlaceAlongTheScreen(out List<Vector3Int> overHero, out Vector3Int shared, out List<Vector3Int> overRat, out Entity rat)
        {
            _rig.Scene.ViewRoot.localScale = Vector3.one;
            var cell = HeroCell();
            var place = new float2(cell.x + 0.5f, cell.y + 0.5f);
            _sim.Teleport(_hero, place);
            rat = _sim.SpawnEnemy("rat", "field", place + new float2(2f, -2f));
            _sim.Tick();
            overHero = new List<Vector3Int> { cell + new Vector3Int(-1, 0, 0), cell + new Vector3Int(-2, -1, 0), cell + new Vector3Int(-2, 0, 0), cell + new Vector3Int(-3, -1, 0) };
            shared = cell + new Vector3Int(0, -2, 0);
            overRat = new List<Vector3Int> { cell + new Vector3Int(2, -3, 0), cell + new Vector3Int(1, -4, 0), cell + new Vector3Int(2, -4, 0), cell + new Vector3Int(1, -5, 0) };
        }

        /// <summary>How many props stand over a drawn unit.</summary>
        private int PropsOver(Entity unit)
        {
            var over = new List<int>();
            FindOver(unit, over);
            return over.Count;
        }

        private void FindOver(Entity unit, List<int> over)
        {
            over.Clear();
            foreach (var visible in _frame.Units.Visible)
            {
                if (visible.Entity == unit)
                {
                    _frame.Props.FindCovering(visible.PickBounds, visible.Feet, over);
                    return;
                }
            }

            Assert.Fail("the unit is not drawn");
        }

        /// <summary>The camera over the hero where it is drawn, or beside it by the test's offset; left where it was without a hero.</summary>
        private void PointCamera()
        {
            foreach (var unit in _frame.Units.Visible)
            {
                if (unit.Entity == _hero)
                {
                    var middle = _rig.Scene.ViewRoot.TransformPoint(unit.Feet + _cameraOffset);
                    _rig.Scene.Camera.transform.position = new Vector3(middle.x, middle.y, -10f);
                }
            }
        }

        /// <summary>The map cell under the hero's newest position (local positions are the map's cell coordinates).</summary>
        private Vector3Int HeroCell()
        {
            var position = (int2)math.floor(_sim.LocalPosition(_hero));
            return new Vector3Int(position.x, position.y, 0);
        }

        /// <summary>Far beyond the snap distance and any tree's reach; a tick so the view jumps there.</summary>
        private void MoveHeroAway()
        {
            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(12f, 12f));
            _sim.Tick();
        }

        /// <summary>
        /// One presentation frame in the loop's order: the map is drawn, then <paramref name="paint"/> (on a newly drawn map,
        /// its Walls and Decor cleared first), the unit views at the newest tick, then the fade over <paramref name="deltaTime"/>.
        /// </summary>
        private void Frame(float deltaTime, System.Action<LocationMap>? paint = null)
        {
            _now += 1f;
            var drawn = _frame.Map.Instance;
            _frame.Observe(_now);
            var map = _frame.Map.Instance;
            if (map != null && !ReferenceEquals(map, drawn))
            {
                map.Walls.ClearAllTiles();
                map.Decor.ClearAllTiles();
            }

            if (map != null && paint != null)
            {
                paint(map);
                // MapView reads the props right after drawing, before the test's paint.
                _frame.IndexProps(_rig);
            }

            _frame.Sync(_now + TickSeconds);
            PointCamera();
            _fade.Sync(deltaTime);
        }

        /// <summary>The unit views at the newest tick and the camera, without the fade.</summary>
        private void SyncUnits()
        {
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + TickSeconds);
            PointCamera();
        }

        /// <summary>A cell unlocked and set to the marker color, as no frame writes it.</summary>
        private void Mark(Tilemap tilemap, Vector3Int cell)
        {
            tilemap.RemoveTileFlags(cell, TileFlags.LockColor);
            tilemap.SetColor(cell, new Color(1f, 1f, 1f, MarkerAlpha));
        }
    }
}
