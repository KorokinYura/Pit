using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A Walls prop drawn in front of a unit (nearer to the viewer, its sprite over the unit's drawn body) turns
    /// see-through and comes back when the unit leaves. The drawn field map's Walls and Decor are cleared and painted with
    /// the shipped tiles around the hero's cell before the fade first reads the map, so only the test's props are drawn;
    /// no enemies spawn. The view root is moved and scaled off the grid's space, so every test crosses the conversion.
    /// </summary>
    public sealed class PropFadeTests
    {
        private const float TickSeconds = 0.1f;
        private const float FadeAlpha = 0.5f;
        // A full fade (1 to FadeAlpha) takes this long: alpha moves 2.5 per second.
        private const float FadeSeconds = 0.2f;
        // A color no frame writes: a cell left at it was not touched.
        private const float MarkerAlpha = 0.3f;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private PropFade _fade = null!;
        private Tile _tree = null!;
        private Tile _bush = null!;
        private Entity _hero;
        private float _now;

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
            _rig.Scene.ViewRoot.position = new Vector3(3f, -2f, 0f);
            _rig.Scene.ViewRoot.localScale = new Vector3(2f, 2f, 1f);
            _frame = new PresentationFrame(_sim, _rig);
            _fade = new PropFade(_frame.Map, _frame.Props, _frame.Units, _frame.Watched, _rig.Config);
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
            _fade.Sync(1f);

            var faded = new System.Collections.Generic.List<Vector3Int>();
            foreach (var tree in own)
            {
                var color = Walls.GetColor(tree.Key);
                Assert.That(new Color(color.r, color.g, color.b), Is.EqualTo(new Color(tree.Value.r, tree.Value.g, tree.Value.b)), $"{tree.Key} keeps its tint");
                if (color.a < 1f)
                {
                    Assert.That(color.a, Is.EqualTo(FadeAlpha).Within(1e-4f), $"{tree.Key}");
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
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(FadeAlpha).Within(1e-4f));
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
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(Walls.GetColor(right).a, Is.EqualTo(0.75f).Within(1e-4f));
            Frame(1f);
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(FadeAlpha).Within(1e-4f));
            Assert.That(Walls.GetColor(right).a, Is.EqualTo(FadeAlpha).Within(1e-4f));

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
            Assert.That(Walls.GetColor(left).a, Is.EqualTo(FadeAlpha).Within(1e-4f));
            Assert.That(Walls.GetColor(right).a, Is.EqualTo(FadeAlpha).Within(1e-4f));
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
            _fade.Sync(deltaTime);
        }

        /// <summary>A cell unlocked and set to the marker color, as no frame writes it.</summary>
        private void Mark(Tilemap tilemap, Vector3Int cell)
        {
            tilemap.RemoveTileFlags(cell, TileFlags.LockColor);
            tilemap.SetColor(cell, new Color(1f, 1f, 1f, MarkerAlpha));
        }
    }
}
