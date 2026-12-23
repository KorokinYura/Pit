using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the plants' shader draws, read back from the screen's pixels (an EditMode run has no graphics): the field's own
    /// tiles side by side on a tilemap like the maps' <c>Walls</c>, alone before an empty background, with the wind's values
    /// set by the test, or by the game's own <see cref="Wind"/>. Pictures are linear floats, so a pixel is compared as the shader wrote it.
    /// </summary>
    public sealed class PlantShaderTests
    {
        // No object of the game is on it.
        private const int EmptyLayer = 31;
        private const int TexelsPerUnit = 64;
        // Cells between two tiles: their pictures never overlap.
        private const int Apart = 3;
        // Cells on both axes to a tuft far across the map.
        private const int FarApart = 33;
        // Whole screen pixels per texel, with one in the texel's middle that shares no edge with another texel.
        private const float CleanScale = 5f;
        // Texels of the picture around the tiles' feet.
        private const int Aside = 120;
        private const int Below = 40;
        private const int Above = 280;
        // The camera's last copy mixes 1/256 of the next texel into a pixel at a texel's edge.
        private const float EdgeMix = 0.005f;
        private const float Same = 0.0005f;
        // How long before and after the wrap its two pictures are taken: a few steps of the clock's float there.
        private const float WrapHair = 2e-5f;
        private const float PausedSeconds = 1f;

        // Clock (seconds) and the way the gusts have come (tiles).
        private readonly (float Time, float Flow)[] _winds = { (0f, 0f), (7.3f, 1.1f), (21.4f, 4.2f), (48.6f, 9.7f), (60.1f, 23.3f) };
        private readonly GameScenes _game = new GameScenes();
        private readonly List<Object> _created = new List<Object>();
        private readonly List<Vector3Int> _cells = new List<Vector3Int>();
        private LocationMap _field = null!;
        private Material _plant = null!;
        private Material _spriteLit = null!;
        private Tilemap _tilemap = null!;
        private Camera _camera = null!;
        private float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            foreach (var created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
            _cells.Clear();
        }

        [UnityTest]
        public IEnumerator NoWind_DrawsTheSpriteAsIs()
        {
            yield return Stand("tree_tile", "boulder_tile", "birch_tile", "pine_tile", "bush_tile");
            Paint(2, new Color(0.35f, 0.5f, 0.6f));
            Paint(3, new Color(1f, 1f, 1f, 0.45f));
            // A clock that runs and gusts that have come far: nothing moves while the wind has no strength.
            SetWind(0f, 21.4f, 4.2f);
            foreach (float scale in new[] { 0.7f, 1f, 1.4f, CleanScale })
            {
                var asIs = Photograph(_spriteLit, scale);
                var drawn = Photograph(_plant, scale);

                Assert.That(asIs.Pixels.Count(pixel => pixel.a > 0.9f), Is.GreaterThan(1000), $"at {scale}: the tiles are in the picture");
                AssertSame(drawn, asIs, $"at {scale}");
            }
        }

        /// <summary>A tinted, mirrored unit between a swaying tree and a boulder, with the units' shared material and with the default one.</summary>
        [UnityTest]
        public IEnumerator NoWind_DrawsAUnitAsIs()
        {
            yield return Stand("tree_tile", "boulder_tile");
            var body = Track(new GameObject("Unit") { layer = EmptyLayer }).AddComponent<SpriteRenderer>();
            body.sprite = _game.Container.Resolve<ContentAssetIndex>().Appearance!.MaleBody.Idle.Frames[0];
            Assert.That(body.sprite.packed, Is.True, "from the units' atlas, as in the game");
            body.sortingLayerID = _tilemap.GetComponent<TilemapRenderer>().sortingLayerID;
            body.spriteSortPoint = SpriteSortPoint.Pivot;
            body.color = new Color(0.9f, 0.6f, 0.4f);
            // Before the tree's trunk, a little lower on the screen.
            body.transform.position = new Vector3((FootOf(0).x + 20f) / TexelsPerUnit, (FootOf(0).y - 10f) / TexelsPerUnit, 0f);
            body.transform.localScale = new Vector3(-1f, 1f, 1f);
            var asDefault = body.sharedMaterial;
            Assert.That(asDefault.shader, Is.SameAs(_spriteLit.shader), "a sprite renderer's own material");
            var shared = _game.Container.Resolve<SortedSpriteMaterial>().Material;
            // Only the plants' material has the wind.
            SetWind(1f, 21.4f, 4.2f);
            foreach (float scale in new[] { 0.7f, 1f, 1.4f, CleanScale })
            {
                body.enabled = false;
                var without = Photograph(_plant, scale);
                body.enabled = true;
                body.sharedMaterial = asDefault;
                var asIs = Photograph(_plant, scale);
                body.sharedMaterial = shared;
                var drawn = Photograph(_plant, scale);

                Assert.That(asIs.Pixels.Where((pixel, i) => pixel != without.Pixels[i]).Count(), Is.GreaterThan(100), $"at {scale}: the unit is in the picture");
                AssertSame(drawn, asIs, $"at {scale}");
            }
        }

        [UnityTest]
        public IEnumerator Wind_MovesTheCrown_NotTheFoot()
        {
            yield return Stand("tree_tile", "pine_tile", "birch_tile");
            var still = Photograph(_spriteLit, CleanScale);
            for (int tile = 0; tile < _cells.Count; tile++)
            {
                var size = SizeOf(tile);
                int foot = Mathf.RoundToInt(_tilemap.GetSprite(_cells[tile]).pivot.y);
                float lean = 0f;
                foreach (var (time, flow) in _winds)
                {
                    SetWind(1f, time, flow);
                    var blown = Photograph(_plant, CleanScale);

                    Assert.That(CountMoved(still, blown, tile, 0, foot), Is.Zero, $"{NameOf(tile)} at {time} s: its foot stands");
                    Assert.That(CountMoved(still, blown, tile, size.y / 2, size.y), Is.GreaterThan(50), $"{NameOf(tile)} at {time} s: its crown moves");
                    lean += MiddleOf(blown, tile, size.y / 2) - MiddleOf(still, tile, size.y / 2);
                }

                Assert.That(lean, Is.GreaterThan(0f), $"{NameOf(tile)}: the gusts bend it to the right");
            }
        }

        [UnityTest]
        public IEnumerator Wind_DrawsOnlyTheSpritesOwnColors()
        {
            yield return Stand("tree_tile", "birch_tile", "bush_tile", "fern_tile", "flowers_red_tile");
            var still = Photograph(_spriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var blown = Photograph(_plant, CleanScale);
                int moved = 0;
                for (int tile = 0; tile < _cells.Count; tile++)
                {
                    var size = SizeOf(tile);
                    moved += CountMoved(still, blown, tile, 0, size.y);
                    for (int y = 0; y < size.y; y++)
                    {
                        // Everything moves along its own row, so a row holds only colors it had.
                        var own = Enumerable.Range(0, size.x).Select(x => still.At(tile, x, y)).Distinct().ToArray();
                        for (int x = 0; x < size.x; x++)
                        {
                            var color = blown.At(tile, x, y);
                            if (!own.Any(known => IsNear(color, known, Same)))
                            {
                                Assert.Fail($"{NameOf(tile)} at {time} s: texel {x}, {y} is {color}, no color of its row");
                            }
                        }
                    }
                }

                Assert.That(moved, Is.GreaterThan(100), $"at {time} s: the plants are bent");
            }
        }

        [UnityTest]
        public IEnumerator Wind_EveryTexelStaysWhole([Values(1.4f, CleanScale)] float scale)
        {
            yield return Stand("tree_tile", "birch_tile", "bush_tile");
            var still = Photograph(_spriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var clean = Photograph(_plant, CleanScale);
                var blown = Photograph(_plant, scale);
                int moved = 0;
                for (int tile = 0; tile < _cells.Count; tile++)
                {
                    moved += CountMoved(still, clean, tile, 0, SizeOf(tile).y);
                }

                Assert.That(moved, Is.GreaterThan(100), $"at {time} s: the plants are bent");
                for (int i = 0; i < blown.Pixels.Length; i++)
                {
                    var texel = blown.TexelOf(i);
                    // The same at every zoom, so all of a texel's pixels are equal too.
                    var wanted = clean.AtTexel(texel.x, texel.y);
                    if (!IsNear(blown.Pixels[i], wanted, EdgeMix))
                    {
                        Assert.Fail($"at {time} s, {scale} pixels per texel: pixel {i % blown.Width}, {i / blown.Width} of texel {texel} is {blown.Pixels[i]}, its texel {wanted}");
                    }
                }
            }
        }

        /// <summary>A prop has no mask, and must not get that of the plant drawn before or after it.</summary>
        [UnityTest]
        public IEnumerator PropBesideATree_DoesNotMove()
        {
            yield return Stand("tree_tile", "boulder_tile", "birch_tile", "stump_tile", "tree_tile", "fence_tile", "log_tile");
            var still = Photograph(_spriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var blown = Photograph(_plant, CleanScale);
                for (int tile = 0; tile < _cells.Count; tile++)
                {
                    int moved = CountMoved(still, blown, tile, 0, SizeOf(tile).y);
                    bool isTree = _tilemap.GetSprite(_cells[tile]).GetSecondaryTextureCount() > 0;
                    Assert.That(moved, isTree ? Is.GreaterThan(50) : Is.Zero, $"{NameOf(tile)} at {time} s");
                }
            }
        }

        /// <summary>A tree faded over a unit (its tile's color, as <c>PropFade</c> sets it) sways the same and stays as see-through.</summary>
        [UnityTest]
        public IEnumerator FadedTree_KeepsItsAlpha()
        {
            const float alpha = 0.45f;
            yield return Stand("tree_tile");
            var still = Photograph(_spriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var whole = Photograph(_plant, CleanScale);
                Paint(0, new Color(1f, 1f, 1f, alpha));
                var faded = Photograph(_plant, CleanScale);
                Paint(0, Color.white);

                var size = SizeOf(0);
                Assert.That(CountMoved(still, whole, 0, 0, size.y), Is.GreaterThan(50), $"at {time} s: the tree is bent");
                for (int y = 0; y < size.y; y++)
                {
                    for (int x = 0; x < size.x; x++)
                    {
                        var wanted = whole.At(0, x, y) * alpha;
                        if (!IsNear(faded.At(0, x, y), wanted, EdgeMix))
                        {
                            Assert.Fail($"at {time} s: texel {x}, {y} is {faded.At(0, x, y)}, wanted {wanted}");
                        }
                    }
                }
            }
        }

        /// <summary>Where a bent sprite has moved away there is nothing: neither its last column drawn out nor its other side.</summary>
        [UnityTest]
        public IEnumerator Wind_DrawsNothingPastTheSpritesEdge()
        {
            const int size = 32;
            yield return Stand();
            var picture = CreateTexture(size, (x, y) => new Color32((byte)(40 + 6 * x), (byte)(40 + 6 * y), 90, 255));
            picture.wrapMode = TextureWrapMode.Repeat;
            // Everything moves by the most a mask can hold, the leaves' flutter left out.
            var mask = CreateTexture(size, (_, _) => new Color32(255, 0, 0, 255));
            var tile = Track(ScriptableObject.CreateInstance<Tile>());
            tile.name = "full square";
            tile.sprite = Track(Sprite.Create(picture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), TexelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false, new[] { new SecondarySpriteTexture { name = "_SwayMask", texture = mask } }));
            Place(tile);
            yield return null;
            var still = Photograph(_spriteLit, CleanScale);
            int farthest = 0;
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var blown = Photograph(_plant, CleanScale);
                int shift = Enumerable.Range(-size / 2, size + 1).OrderBy(by => CountWrong(by, blown)).First();
                farthest = Mathf.Max(farthest, Mathf.Abs(shift));
                Assert.That(CountWrong(shift, blown), Is.Zero, $"at {time} s: moved by {shift}, empty behind it");
            }

            Assert.That(farthest, Is.GreaterThan(3), "the square moved");

            int CountWrong(int shift, Picture blown)
            {
                int wrong = 0;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int from = x - shift;
                        var wanted = from >= 0 && from < size ? still.At(0, from, y) : Color.clear;
                        wrong += IsNear(blown.At(0, x, y), wanted, Same) ? 0 : 1;
                    }
                }

                return wrong;
            }
        }

        /// <summary>
        /// Where <see cref="Wind"/> starts its clock or the gusts' way again, the picture goes on: its periods and the shader's
        /// (WIND_TURN, WIND_CELLS) belong together, and this fails when the wrap would show. A few rows may move a texel in between, as in any moment.
        /// </summary>
        [UnityTest]
        public IEnumerator AtTheWrap_ThePictureIsTheSame([Values("_WindTime", "_WindFlow")] string wrapped)
        {
            yield return Stand("tree_tile", "birch_tile", "bush_tile");
            var config = CreateStrongWind();
            using var wind = new Wind(config, new ViewDestroyer());
            // One of the two at a time: the gusts stand, or come to their wrap before the clock comes to its own.
            bool isClock = wrapped == "_WindTime";
            float seconds = isClock ? (float)wind.ClockPeriod : 40f;
            config.GustSpeed = isClock ? 0f : (float)(wind.FlowPeriod / seconds);
            var still = Photograph(_spriteLit, CleanScale);

            wind.Sync(seconds - WrapHair);
            float last = wind.PlantMaterial.GetFloat(wrapped);
            var before = Photograph(wind.PlantMaterial, CleanScale);
            wind.Sync(2f * WrapHair);
            float first = wind.PlantMaterial.GetFloat(wrapped);
            var after = Photograph(wind.PlantMaterial, CleanScale);

            Assert.That(last, Is.GreaterThan(1f), "precondition: far from its start before the wrap");
            Assert.That(first, Is.LessThan(0.01f), "precondition: started again after it");
            int bent = 0;
            int jumped = 0;
            for (int tile = 0; tile < _cells.Count; tile++)
            {
                int rows = SizeOf(tile).y;
                bent += CountMoved(still, before, tile, 0, rows);
                jumped += CountMoved(before, after, tile, 0, rows);
            }

            Assert.That(bent, Is.GreaterThan(1000), "the plants are bent");
            Assert.That(jumped, Is.LessThan(bent / 20), $"texels that changed at the wrap, of {bent} the wind moves");
        }

        /// <summary>The game's own wind, driven by its presentation loop on unscaled time.</summary>
        [UnityTest]
        public IEnumerator Paused_TheWindGoesOn()
        {
            yield return Stand("tree_tile", "birch_tile");
            var plant = _game.Container.Resolve<Wind>().PlantMaterial;
            Time.timeScale = 0f;
            yield return null;
            yield return null;
            float now = Time.time;
            var before = Photograph(plant, CleanScale);
            float end = Time.realtimeSinceStartup + PausedSeconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }

            var after = Photograph(plant, CleanScale);

            Assert.That(Time.time, Is.EqualTo(now), "precondition: the game is paused");
            for (int tile = 0; tile < _cells.Count; tile++)
            {
                Assert.That(CountMoved(before, after, tile, 0, SizeOf(tile).y), Is.GreaterThan(0), $"{NameOf(tile)} moved");
            }
        }

        /// <summary>
        /// The short tufts are one mesh (<see cref="TuftLayers"/>), so the shader finds each one's foot without a matrix of its
        /// own: tufts side by side, one over another and far apart, one of them tinted, on a map far from the origin, look as
        /// they do one sprite each, to the pixel. Of those that overlap the nearer one's kind comes later by name: the kinds are
        /// drawn in that order.
        /// </summary>
        [UnityTest]
        public IEnumerator TuftsDrawnTogether_LookAsOneByOne()
        {
            yield return StandTufts();
            var oneByOne = _tilemap.GetComponent<TilemapRenderer>();
            var config = CreateStrongWind();
            var destroyer = new ViewDestroyer();
            using var wind = new Wind(config, destroyer);
            var tufts = new TuftLayers(config, wind, destroyer);
            var moved = new int[_cells.Count];
            try
            {
                var together = DrawTogether(tufts);
                foreach (float scale in new[] { 1f, 1.4f })
                {
                    together.enabled = false;
                    oneByOne.enabled = true;
                    yield return null;
                    var still = Photograph(_spriteLit, scale);
                    for (int step = 0; step < 4; step++)
                    {
                        wind.Sync(7.3f);
                        together.enabled = false;
                        oneByOne.enabled = true;
                        yield return null;
                        var wanted = Photograph(wind.PlantMaterial, scale);
                        oneByOne.enabled = false;
                        together.enabled = true;
                        yield return null;
                        var drawn = Photograph(wind.PlantMaterial, scale);

                        Assert.That(CountDifferent(wanted, drawn), Is.Zero, $"pixels that differ at {scale}, step {step}");
                        for (int tile = 0; tile < _cells.Count; tile++)
                        {
                            moved[tile] += CountMoved(still, wanted, tile, 0, SizeOf(tile).y);
                        }
                    }
                }

                yield return PrintDraws(wind.PlantMaterial, "one mesh");
                together.enabled = false;
                yield return PrintDraws(wind.PlantMaterial, "nothing");
                oneByOne.enabled = true;
                yield return PrintDraws(wind.PlantMaterial, "one by one");
            }
            finally
            {
                tufts.Clear();
            }

            Assert.That(moved, Has.All.GreaterThan(50), "the wind bends the tufts");
        }

        /// <summary>
        /// Tufts on a map far from the origin: one with a nearer one of its kind partly over it, and, far off, one of each kind,
        /// each nearer than the one before and partly over it. The first is tinted. The cells are half a map's: on a map the
        /// shipped tufts of two cells side by side share no pixel, and which covers which would not show.
        /// </summary>
        private IEnumerator StandTufts()
        {
            yield return Stand();
            _tilemap.transform.parent.GetComponent<Grid>().cellSize = new Vector3(0.5f, 0.25f, 1f);
            var first = FindTile("grass_tuft_a_tile");
            Place(first);
            Place(first, FarApart);
            _tilemap.SetTile(_cells[0] + Vector3Int.down, first);
            _tilemap.SetTile(_cells[1] + Vector3Int.down, FindTile("grass_tuft_b_tile"));
            _tilemap.SetTile(_cells[1] + new Vector3Int(-1, -1, 0), FindTile("grass_tuft_c_tile"));
            Paint(0, new Color(0.6f, 0.4f, 0.8f, 1f));
            _tilemap.transform.parent.position = new Vector3(-90.25f, 80.5f, 0f);
            Assert.That(_tilemap.GetComponent<TilemapRenderer>().mode, Is.EqualTo(TilemapRenderer.Mode.Individual), "precondition: as the maps' Decor");
        }

        /// <summary>The game's config with a full wind that may go any step at once.</summary>
        private PresentationConfig CreateStrongWind()
        {
            var config = Track(Object.Instantiate(_game.Container.Resolve<PresentationConfig>()));
            config.WindStrength = 1f;
            config.MaxWindStep = 1000f;
            return config;
        }

        /// <summary>A copy of the row's grid whose tufts are drawn together, for the row's camera.</summary>
        private MeshRenderer DrawTogether(TuftLayers tufts)
        {
            var copy = Track(Object.Instantiate(_tilemap.transform.parent.gameObject));
            var map = copy.AddComponent<LocationMap>();
            map.Decor = copy.GetComponentInChildren<Tilemap>();
            // The copy's tiles start with their own colors.
            Paint(map.Decor, 0, _tilemap.GetColor(_cells[0]));
            tufts.Draw(map);
            Assert.That(map.Decor.GetUsedTilesCount(), Is.Zero, "every tuft left Decor");
            var together = copy.GetComponentInChildren<MeshRenderer>();
            together.gameObject.layer = EmptyLayer;
            return together;
        }

        /// <summary>Prints the draw calls of a frame with one picture of the row; "nothing" is what the frame draws besides.</summary>
        private IEnumerator PrintDraws(Material material, string what)
        {
            yield return null;
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            Photograph(material, 1f);
            yield return null;
            TestContext.WriteLine($"[Tufts] {what}: {draws.LastValue} draw calls");
        }

        private int CountDifferent(Picture wanted, Picture drawn)
        {
            // Equals: Color's == lets small differences pass.
            return wanted.Pixels.Where((pixel, i) => !pixel.Equals(drawn.Pixels[i])).Count();
        }

        private TileBase[] UsedTiles(Tilemap tilemap)
        {
            var used = new TileBase[tilemap.GetUsedTilesCount()];
            tilemap.GetUsedTilesNonAlloc(used);
            return used;
        }

        /// <summary>The field's tiles of these names in a row, on a tilemap set up as the maps' <c>Walls</c>, and a camera for them.</summary>
        private IEnumerator Stand(params string[] tiles)
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetLocation(new ContentId("field"), out var field), Is.True);
            _field = field!.Map!;
            var painted = _field.Walls.GetComponent<TilemapRenderer>();
            _spriteLit = painted.sharedMaterial;
            Assert.That(_spriteLit.shader.name, Is.EqualTo("Universal Render Pipeline/2D/Sprite-Lit-Default"));
            _plant = Track(new Material(_game.Container.Resolve<PresentationConfig>().PlantMaterial));

            var grid = Track(new GameObject("PlantGrid")).AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);
            var walls = new GameObject("Walls") { layer = EmptyLayer };
            walls.transform.SetParent(grid.transform, false);
            _tilemap = walls.AddComponent<Tilemap>();
            _tilemap.tileAnchor = _field.Walls.tileAnchor;
            var renderer = walls.AddComponent<TilemapRenderer>();
            renderer.mode = painted.mode;
            renderer.sortOrder = painted.sortOrder;
            renderer.sortingLayerID = painted.sortingLayerID;

            _camera = Track(new GameObject("PlantCamera")).AddComponent<Camera>();
            _camera.enabled = false;
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.cullingMask = 1 << EmptyLayer;
            foreach (string name in tiles)
            {
                Place(FindTile(name));
            }

            yield return null;
        }

        /// <summary>The tile on the next place of the row, so many cells on each axis from the one before.</summary>
        private void Place(TileBase tile, int apart = Apart)
        {
            // Along the screen's x: one cell forward on one axis and back on the other.
            var cell = _cells.Count == 0 ? Vector3Int.zero : _cells[^1] + new Vector3Int(apart, -apart, 0);
            _cells.Add(cell);
            _tilemap.SetTile(cell, tile);
        }

        private TileBase FindTile(string name)
        {
            foreach (var tilemap in new[] { _field.Walls, _field.Decor })
            {
                var found = UsedTiles(tilemap).FirstOrDefault(tile => tile.name == name);
                if (found != null)
                {
                    return found;
                }
            }

            Assert.Fail($"no {name} on the field");
            return null!;
        }

        /// <summary>A tile's color, as the fade over a unit and the dark past the map set it.</summary>
        private void Paint(int tile, Color color)
        {
            Paint(_tilemap, tile, color);
        }

        private void Paint(Tilemap tilemap, int tile, Color color)
        {
            tilemap.RemoveTileFlags(_cells[tile], TileFlags.LockColor);
            tilemap.SetColor(_cells[tile], color);
        }

        private void SetWind(float strength, float time, float flow)
        {
            _plant.SetFloat("_WindStrength", strength);
            _plant.SetFloat("_WindTime", time);
            _plant.SetFloat("_WindFlow", flow);
        }

        /// <summary>The row of tiles drawn with a material, at so many screen pixels per texel; the picture starts at a texel's corner.</summary>
        private Picture Photograph(Material material, float scale)
        {
            _tilemap.GetComponent<TilemapRenderer>().sharedMaterial = material;
            var corners = new Vector2Int[_cells.Count];
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = FootOf(i) - Vector2Int.RoundToInt(_tilemap.GetSprite(_cells[i]).pivot);
            }

            var origin = FootOf(0) - new Vector2Int(Aside, Below);
            // Whole pixels at every scale used: tens of texels.
            int columns = Mathf.CeilToInt((FootOf(_cells.Count - 1).x + Aside - origin.x) / 10f) * 10;
            int rows = Below + Above;
            int width = Mathf.RoundToInt(columns * scale);
            int height = Mathf.RoundToInt(rows * scale);
            _camera.orthographicSize = rows * 0.5f / TexelsPerUnit;
            _camera.aspect = (float)width / height;
            _camera.transform.position = new Vector3((origin.x + columns * 0.5f) / TexelsPerUnit, (origin.y + rows * 0.5f) / TexelsPerUnit, -10f);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var image = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
            var previous = RenderTexture.active;
            try
            {
                _game.Render(_camera, target);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                for (int i = 0; i < corners.Length; i++)
                {
                    corners[i] -= origin;
                }

                return new Picture(image.GetPixels(), width, scale, corners);
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(image);
            }
        }

        /// <summary>Where a tile's pivot is in the world, in texels.</summary>
        private Vector2Int FootOf(int tile)
        {
            var foot = _tilemap.LocalToWorld(_tilemap.CellToLocalInterpolated(_cells[tile] + _tilemap.tileAnchor)) * TexelsPerUnit;
            return new Vector2Int(Mathf.RoundToInt(foot.x), Mathf.RoundToInt(foot.y));
        }

        private Vector2Int SizeOf(int tile)
        {
            return Vector2Int.RoundToInt(_tilemap.GetSprite(_cells[tile]).rect.size);
        }

        private string NameOf(int tile)
        {
            return $"{_tilemap.GetTile(_cells[tile]).name} ({tile})";
        }

        /// <summary>Pixel for pixel, without a tolerance.</summary>
        private void AssertSame(Picture drawn, Picture wanted, string what)
        {
            for (int i = 0; i < wanted.Pixels.Length; i++)
            {
                // Equals: Color's == lets small differences pass.
                if (!drawn.Pixels[i].Equals(wanted.Pixels[i]))
                {
                    Assert.Fail($"{what}: pixel {i % wanted.Width}, {i / wanted.Width} is {drawn.Pixels[i]}, wanted {wanted.Pixels[i]}");
                }
            }
        }

        /// <summary>How many texels of a tile's rows differ between two pictures.</summary>
        private int CountMoved(Picture still, Picture blown, int tile, int fromRow, int toRow)
        {
            int moved = 0;
            int width = SizeOf(tile).x;
            for (int y = fromRow; y < toRow; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    moved += IsNear(still.At(tile, x, y), blown.At(tile, x, y), Same) ? 0 : 1;
                }
            }

            return moved;
        }

        /// <summary>The middle column of what is drawn of a tile above a row.</summary>
        private float MiddleOf(Picture picture, int tile, int fromRow)
        {
            var size = SizeOf(tile);
            float sum = 0f;
            int count = 0;
            for (int y = fromRow; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    if (picture.At(tile, x, y).a > 0.5f)
                    {
                        sum += x;
                        count++;
                    }
                }
            }

            return sum / count;
        }

        private Texture2D CreateTexture(int size, Func<int, int, Color32> colorOf)
        {
            var texture = Track(new Texture2D(size, size, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, colorOf(x, y));
                }
            }

            texture.Apply();
            return texture;
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        private bool IsNear(Color color, Color wanted, float step)
        {
            return Mathf.Abs(color.r - wanted.r) <= step && Mathf.Abs(color.g - wanted.g) <= step && Mathf.Abs(color.b - wanted.b) <= step && Mathf.Abs(color.a - wanted.a) <= step;
        }

        /// <summary>A photograph of the row, read by the texels of its tiles.</summary>
        private sealed class Picture
        {
            private readonly float _scale;
            // The lower left texel of each tile's sprite.
            private readonly Vector2Int[] _corners;

            public Picture(Color[] pixels, int width, float scale, Vector2Int[] corners)
            {
                Pixels = pixels;
                Width = width;
                _scale = scale;
                _corners = corners;
            }

            public Color[] Pixels { get; }

            public int Width { get; }

            /// <summary>The texel of the picture a pixel's middle lies in.</summary>
            public Vector2Int TexelOf(int pixel)
            {
                return new Vector2Int(Mathf.FloorToInt((pixel % Width + 0.5f) / _scale), Mathf.FloorToInt((pixel / Width + 0.5f) / _scale));
            }

            /// <summary>A texel of a tile's sprite.</summary>
            public Color At(int tile, int x, int y)
            {
                return AtTexel(_corners[tile].x + x, _corners[tile].y + y);
            }

            /// <summary>The pixel in the middle of a texel of the picture.</summary>
            public Color AtTexel(int x, int y)
            {
                return Pixels[Mathf.FloorToInt((y + 0.5f) * _scale) * Width + Mathf.FloorToInt((x + 0.5f) * _scale)];
            }
        }
    }
}
