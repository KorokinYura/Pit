using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the plants' shader draws of single sprites, on <see cref="TilePhotographs"/>, with the wind's values set by the test,
    /// or by the game's own <see cref="Wind"/>. The short tufts, many in one mesh: <see cref="TuftPictureTests"/>.
    /// </summary>
    public sealed class PlantShaderTests
    {
        // Whole screen pixels per texel, with one in the texel's middle that shares no edge with another texel.
        private const float CleanScale = 5f;
        // The camera's last copy mixes 1/256 of the next texel into a pixel at a texel's edge.
        private const float EdgeMix = 0.005f;
        // How long before and after the wrap its two pictures are taken: a few steps of the clock's float there.
        private const float WrapHair = 2e-5f;
        private const float PausedSeconds = 1f;
        // How far the wind may move a clump's tip, in texels, with room to spare.
        private const int ClumpReach = 40;

        // Clock (seconds) and the way the gusts have come (tiles).
        private readonly (float Time, float Flow)[] _winds = { (0f, 0f), (7.3f, 1.1f), (21.4f, 4.2f), (48.6f, 9.7f), (60.1f, 23.3f) };
        private readonly GameScenes _game = new GameScenes();
        private TilePhotographs _tiles = null!;
        private Material _plant = null!;
        private float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _tiles = new TilePhotographs(_game);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            _tiles.Dispose();
        }

        [UnityTest]
        public IEnumerator NoWind_DrawsTheSpriteAsIs()
        {
            yield return Stand("tree_tile", "boulder_tile", "birch_tile", "pine_tile", "bush_tile");
            _tiles.Paint(2, new Color(0.35f, 0.5f, 0.6f));
            _tiles.Paint(3, new Color(1f, 1f, 1f, 0.45f));
            // A clock that runs and gusts that have come far: nothing moves while the wind has no strength.
            SetWind(0f, 21.4f, 4.2f);
            foreach (float scale in new[] { 0.7f, 1f, 1.4f, CleanScale })
            {
                var asIs = _tiles.Photograph(_tiles.SpriteLit, scale);
                var drawn = _tiles.Photograph(_plant, scale);

                Assert.That(asIs.Pixels.Count(pixel => pixel.a > 0.9f), Is.GreaterThan(1000), $"at {scale}: the tiles are in the picture");
                AssertSame(drawn, asIs, $"at {scale}");
            }
        }

        /// <summary>A tinted, mirrored unit between a swaying tree and a boulder, with the units' shared material and with the default one.</summary>
        [UnityTest]
        public IEnumerator NoWind_DrawsAUnitAsIs()
        {
            yield return Stand("tree_tile", "boulder_tile");
            var body = _tiles.Track(new GameObject("Unit")).AddComponent<SpriteRenderer>();
            _tiles.Show(body.gameObject);
            body.sprite = _game.Container.Resolve<ContentAssetIndex>().Appearance!.MaleBody.Of(WeaponSet.OneHanded)!.Idle.Frames[0];
            Assert.That(body.sprite.packed, Is.True, "from the units' atlas, as in the game");
            body.sortingLayerID = _tiles.Tilemap.GetComponent<TilemapRenderer>().sortingLayerID;
            body.spriteSortPoint = SpriteSortPoint.Pivot;
            body.color = new Color(0.9f, 0.6f, 0.4f);
            // Before the tree's trunk, a little lower on the screen.
            body.transform.position = new Vector3((_tiles.FootOf(0).x + 20f) / TilePhotographs.TexelsPerUnit, (_tiles.FootOf(0).y - 10f) / TilePhotographs.TexelsPerUnit, 0f);
            body.transform.localScale = new Vector3(-1f, 1f, 1f);
            var asDefault = body.sharedMaterial;
            Assert.That(asDefault.shader, Is.SameAs(_tiles.SpriteLit.shader), "a sprite renderer's own material");
            var shared = _game.Container.Resolve<SortedSpriteMaterial>().Material;
            // Only the plants' material has the wind.
            SetWind(1f, 21.4f, 4.2f);
            foreach (float scale in new[] { 0.7f, 1f, 1.4f, CleanScale })
            {
                body.enabled = false;
                var without = _tiles.Photograph(_plant, scale);
                body.enabled = true;
                body.sharedMaterial = asDefault;
                var asIs = _tiles.Photograph(_plant, scale);
                body.sharedMaterial = shared;
                var drawn = _tiles.Photograph(_plant, scale);

                Assert.That(asIs.Pixels.Where((pixel, i) => pixel != without.Pixels[i]).Count(), Is.GreaterThan(100), $"at {scale}: the unit is in the picture");
                AssertSame(drawn, asIs, $"at {scale}");
            }
        }

        /// <summary>Only the tall grass leaves out what lies on the ground: a bush covers an item as ever.</summary>
        [UnityTest]
        public IEnumerator Prop_CoversAMarkOnTheGround()
        {
            yield return Stand("bush_tile");
            var config = _game.Container.Resolve<PresentationConfig>();
            var item = _tiles.Track(new GameObject("Item")).AddComponent<SpriteRenderer>();
            _tiles.Show(item.gameObject);
            item.sprite = config.LootSprite;
            item.sharedMaterial = config.MarkMaterial;
            item.sortingLayerName = config.GroundLayer;
            item.transform.position = (_tiles.FootOf(0) + new Vector2(0f, 8f)) / TilePhotographs.TexelsPerUnit;

            SetWind(0f, 0f, 0f);
            var tiles = _tiles.Tilemap.GetComponent<TilemapRenderer>();
            tiles.enabled = false;
            var alone = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            tiles.enabled = true;
            item.enabled = false;
            var bush = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            item.enabled = true;
            int under = alone.Pixels.Where((pixel, i) => pixel.a > 0.99f && bush.Pixels[i].a > 0.99f).Count();
            Assert.That(under, Is.GreaterThan(1000), "precondition: the item lies under the bush");

            var asIs = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            var drawn = _tiles.Photograph(_plant, CleanScale);

            AssertSame(drawn, asIs, "over the item too");
        }

        [UnityTest]
        public IEnumerator Wind_MovesTheCrown_NotTheFoot()
        {
            yield return Stand("tree_tile", "pine_tile", "birch_tile");
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            for (int tile = 0; tile < _tiles.Cells.Count; tile++)
            {
                var size = _tiles.SizeOf(tile);
                int foot = Mathf.RoundToInt(_tiles.Tilemap.GetSprite(_tiles.Cells[tile]).pivot.y);
                float lean = 0f;
                foreach (var (time, flow) in _winds)
                {
                    SetWind(1f, time, flow);
                    var blown = _tiles.Photograph(_plant, CleanScale);

                    Assert.That(_tiles.CountMoved(still, blown, tile, 0, foot), Is.Zero, $"{_tiles.NameOf(tile)} at {time} s: its foot stands");
                    Assert.That(_tiles.CountMoved(still, blown, tile, size.y / 2, size.y), Is.GreaterThan(50), $"{_tiles.NameOf(tile)} at {time} s: its crown moves");
                    lean += MiddleOf(blown, tile, size.y / 2) - MiddleOf(still, tile, size.y / 2);
                }

                Assert.That(lean, Is.GreaterThan(0f), $"{_tiles.NameOf(tile)}: the gusts bend it to the right");
            }
        }

        [UnityTest]
        public IEnumerator Wind_DrawsOnlyTheSpritesOwnColors()
        {
            yield return Stand("tree_tile", "birch_tile", "bush_tile", "fern_tile", "flowers_red_tile");
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var blown = _tiles.Photograph(_plant, CleanScale);
                int moved = 0;
                for (int tile = 0; tile < _tiles.Cells.Count; tile++)
                {
                    var size = _tiles.SizeOf(tile);
                    moved += _tiles.CountMoved(still, blown, tile, 0, size.y);
                    for (int y = 0; y < size.y; y++)
                    {
                        // Everything moves along its own row, so a row holds only colors it had.
                        var own = Enumerable.Range(0, size.x).Select(x => still.At(tile, x, y)).Distinct().ToArray();
                        for (int x = 0; x < size.x; x++)
                        {
                            var color = blown.At(tile, x, y);
                            if (!own.Any(known => _tiles.IsNear(color, known, TilePhotographs.Same)))
                            {
                                Assert.Fail($"{_tiles.NameOf(tile)} at {time} s: texel {x}, {y} is {color}, no color of its row");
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
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var clean = _tiles.Photograph(_plant, CleanScale);
                var blown = _tiles.Photograph(_plant, scale);
                int moved = 0;
                for (int tile = 0; tile < _tiles.Cells.Count; tile++)
                {
                    moved += _tiles.CountMoved(still, clean, tile, 0, _tiles.SizeOf(tile).y);
                }

                Assert.That(moved, Is.GreaterThan(100), $"at {time} s: the plants are bent");
                for (int i = 0; i < blown.Pixels.Length; i++)
                {
                    var texel = blown.TexelOf(i);
                    // The same at every zoom, so all of a texel's pixels are equal too.
                    var wanted = clean.AtTexel(texel.x, texel.y);
                    if (!_tiles.IsNear(blown.Pixels[i], wanted, EdgeMix))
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
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var blown = _tiles.Photograph(_plant, CleanScale);
                for (int tile = 0; tile < _tiles.Cells.Count; tile++)
                {
                    int moved = _tiles.CountMoved(still, blown, tile, 0, _tiles.SizeOf(tile).y);
                    bool isTree = _tiles.Tilemap.GetSprite(_tiles.Cells[tile]).GetSecondaryTextureCount() > 0;
                    Assert.That(moved, isTree ? Is.GreaterThan(50) : Is.Zero, $"{_tiles.NameOf(tile)} at {time} s");
                }
            }
        }

        /// <summary>A tree faded over a unit (its tile's color, as <c>PropFade</c> sets it) sways the same and stays as see-through.</summary>
        [UnityTest]
        public IEnumerator FadedTree_KeepsItsAlpha()
        {
            const float alpha = 0.45f;
            yield return Stand("tree_tile");
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var whole = _tiles.Photograph(_plant, CleanScale);
                _tiles.Paint(0, new Color(1f, 1f, 1f, alpha));
                var faded = _tiles.Photograph(_plant, CleanScale);
                _tiles.Paint(0, Color.white);

                var size = _tiles.SizeOf(0);
                Assert.That(_tiles.CountMoved(still, whole, 0, 0, size.y), Is.GreaterThan(50), $"at {time} s: the tree is bent");
                for (int y = 0; y < size.y; y++)
                {
                    for (int x = 0; x < size.x; x++)
                    {
                        var wanted = whole.At(0, x, y) * alpha;
                        if (!_tiles.IsNear(faded.At(0, x, y), wanted, EdgeMix))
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
            var tile = _tiles.Track(ScriptableObject.CreateInstance<Tile>());
            tile.name = "full square";
            tile.sprite = _tiles.Track(Sprite.Create(picture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), TilePhotographs.TexelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false, new[] { new SecondarySpriteTexture { name = "_SwayMask", texture = mask } }));
            _tiles.Place(tile);
            yield return null;
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            int farthest = 0;
            foreach (var (time, flow) in _winds)
            {
                SetWind(1f, time, flow);
                var blown = _tiles.Photograph(_plant, CleanScale);
                int shift = Enumerable.Range(-size / 2, size + 1).OrderBy(by => CountWrong(by, blown)).First();
                farthest = Mathf.Max(farthest, Mathf.Abs(shift));
                Assert.That(CountWrong(shift, blown), Is.Zero, $"at {time} s: moved by {shift}, empty behind it");
            }

            Assert.That(farthest, Is.GreaterThan(3), "the square moved");

            int CountWrong(int shift, TilePhotographs.Picture blown)
            {
                int wrong = 0;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int from = x - shift;
                        var wanted = from >= 0 && from < size ? still.At(0, from, y) : Color.clear;
                        wrong += _tiles.IsNear(blown.At(0, x, y), wanted, TilePhotographs.Same) ? 0 : 1;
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
            using var wind = _tiles.CreateStrongWind(out var config);
            // One of the two at a time: the gusts stand, or come to their wrap before the clock comes to its own.
            bool isClock = wrapped == "_WindTime";
            float seconds = isClock ? (float)wind.ClockPeriod : 40f;
            config.StrongGustSpeed = isClock ? 0f : (float)(wind.FlowPeriod / seconds);
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            wind.Sync(seconds - WrapHair);
            float last = wind.PlantMaterial.GetFloat(wrapped);
            var before = _tiles.Photograph(wind.PlantMaterial, CleanScale);
            wind.Sync(2f * WrapHair);
            float first = wind.PlantMaterial.GetFloat(wrapped);
            var after = _tiles.Photograph(wind.PlantMaterial, CleanScale);

            Assert.That(last, Is.GreaterThan(1f), "precondition: far from its start before the wrap");
            Assert.That(first, Is.LessThan(0.01f), "precondition: started again after it");
            int bent = 0;
            int jumped = 0;
            for (int tile = 0; tile < _tiles.Cells.Count; tile++)
            {
                int rows = _tiles.SizeOf(tile).y;
                bent += _tiles.CountMoved(still, before, tile, 0, rows);
                jumped += _tiles.CountMoved(before, after, tile, 0, rows);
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
            var before = _tiles.Photograph(plant, CleanScale);
            float end = Time.realtimeSinceStartup + PausedSeconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }

            var after = _tiles.Photograph(plant, CleanScale);

            Assert.That(Time.time, Is.EqualTo(now), "precondition: the game is paused");
            for (int tile = 0; tile < _tiles.Cells.Count; tile++)
            {
                Assert.That(_tiles.CountMoved(before, after, tile, 0, _tiles.SizeOf(tile).y), Is.GreaterThan(0), $"{_tiles.NameOf(tile)} moved");
            }
        }

        /// <summary>
        /// A clump of the tall grass is its sprite, texel for texel; one drawn lower or higher leaves out some of its rows or repeats
        /// some. Nothing shows beside it, though the next clump on the sheet is two texels away.
        /// </summary>
        [UnityTest]
        public IEnumerator Clump_NoWind_IsItsSprite([Values(38, 24, 42)] int height)
        {
            yield return _tiles.Stand("bush_tile");
            using var wind = _tiles.CreateStrongWind(out _);
            var clump = StandClump(wind, height, out var sprite);
            // As the plants: a clock that runs and gusts that have come far.
            SetWind(clump, 0f, 21.4f, 4.2f);

            var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            for (int y = -3; y < height + 3; y++)
            {
                int row = y < 0 || y >= height ? -1 : Mathf.FloorToInt((y + 0.5f) * sprite.GetLength(0) / height);
                Assert.That(IsRow(drawn, y, sprite, row, 0), Is.True, $"row {y} is the sprite's row {row}");
            }
        }

        /// <summary>The wind moves a clump's rows by whole texels, the higher the farther: the lowest stands, and each shows all of its own texels and no others.</summary>
        [UnityTest]
        public IEnumerator Clump_Wind_MovesTheTip_NotTheFoot()
        {
            yield return _tiles.Stand("bush_tile");
            using var wind = _tiles.CreateStrongWind(out _);
            var clump = StandClump(wind, 38, out var sprite);
            int farthest = 0;
            foreach (var (time, flow) in _winds)
            {
                SetWind(clump, 1f, time, flow);
                var blown = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
                int last = 0;
                for (int y = 0; y < sprite.GetLength(0); y++)
                {
                    int shift = Enumerable.Range(-ClumpReach, 2 * ClumpReach + 1).OrderBy(Mathf.Abs).FirstOrDefault(by => IsRow(blown, y, sprite, y, by));
                    Assert.That(IsRow(blown, y, sprite, y, shift), Is.True, $"at {time} s: row {y} is its own, moved");
                    if (Enumerable.Range(0, sprite.GetLength(1)).All(x => sprite[y, x].a == 0f))
                    {
                        // An empty row looks the same wherever it is.
                        continue;
                    }

                    Assert.That(shift, y == 0 ? Is.Zero : Is.InRange(last - 1, last + 1), $"at {time} s: row {y}, the one below moved by {last}");
                    last = shift;
                }

                farthest = Mathf.Max(farthest, last);
            }

            Assert.That(farthest, Is.GreaterThan(3), "a gust bends the tip to the right");
        }

        /// <summary>Under feet a clump is as much lower as they press it, all of it, still in whole texels of its own colors, and the wind hardly moves it.</summary>
        [UnityTest]
        public IEnumerator Clump_Pressed_IsLower_InItsOwnColors()
        {
            const int height = 38;
            yield return _tiles.Stand("bush_tile");
            using var wind = _tiles.CreateStrongWind(out var config);
            var clump = StandClump(wind, height, out var sprite);
            SetWind(clump, 1f, 21.4f, 4.2f);
            using var pressed = new PressedByHand(config);
            // So wide that both ends of the clump are under it, and its lean stays small.
            pressed.Press((Vector2)_tiles.FootOf(0) / TilePhotographs.TexelsPerUnit, 0.9f, 0.5f);

            var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            const int low = height / 2;
            var own = sprite.Cast<Color>().ToArray();
            int seen = 0;
            for (int y = 0; y < height + 3; y++)
            {
                for (int x = -ClumpReach; x < ClumpReach; x++)
                {
                    var color = AtFoot(drawn, x, y);
                    if (color.a < 0.5f)
                    {
                        continue;
                    }

                    seen++;
                    Assert.That(y, Is.LessThan(low), $"nothing over half its height, but at {x}");
                    Assert.That(own.Any(known => _tiles.IsNear(color, known, EdgeMix)), Is.True, $"{color} at {x}, {y}");
                }
            }

            Assert.That(seen, Is.GreaterThan(own.Count(color => color.a > 0.5f) / 4), "it is there");
        }

        /// <summary>
        /// A blade looks at so many stamps of its bin and no more: a wrong number in the buffer must never make the graphics card
        /// run on and on. The last stamp alone presses; the ones before it have no effect. Never tested with a number that is
        /// really wrong: without the limit it would hang the card.
        /// </summary>
        [UnityTest]
        public IEnumerator Clump_StampPastTheLimit_IsLeftOut([Values(2047, 3000)] int before)
        {
            const int height = 38;
            yield return _tiles.Stand("bush_tile");
            using var wind = _tiles.CreateStrongWind(out var config);
            var clump = StandClump(wind, height, out _);
            SetWind(clump, 0f, 0f, 0f);
            var foot = (Vector2)_tiles.FootOf(0) / TilePhotographs.TexelsPerUnit;
            int still = TopOf(_tiles.Photograph(_tiles.SpriteLit, CleanScale), height);
            using var pressed = new PressedByHand(config);
            // As wide as the clump, so they are in the bins of both its ends; low, so all of them fit in the buffer.
            var idle = new PressStamp { Foot = foot, HalfWidth = 0.45f, Behind = 0.01f, Before = 0.01f, Loss = 0f };
            var last = new PressStamp { Foot = foot, HalfWidth = 0.9f, Behind = 0.9f, Before = 0.9f, Loss = 0.5f };
            pressed.Press(Enumerable.Repeat(idle, before).Append(last).ToArray());

            int top = TopOf(_tiles.Photograph(_tiles.SpriteLit, CleanScale), height);

            Assert.That(still, Is.GreaterThan(height / 2), "precondition: it stands");
            Assert.That(top, before < BinStamps.MostInBin ? Is.LessThan(height / 2) : Is.EqualTo(still));
        }

        /// <summary>Two may have buffers for a moment, as when a scene is loaded again: the new one's grass stands, with nothing of the old one's.</summary>
        [UnityTest]
        public IEnumerator Clump_NewBuffersOverPressedGrass_Stands()
        {
            const int height = 38;
            yield return _tiles.Stand("bush_tile");
            using var wind = _tiles.CreateStrongWind(out var config);
            var clump = StandClump(wind, height, out _);
            SetWind(clump, 0f, 0f, 0f);
            int still = TopOf(_tiles.Photograph(_tiles.SpriteLit, CleanScale), height);
            using var old = new PressedByHand(config);
            old.Press((Vector2)_tiles.FootOf(0) / TilePhotographs.TexelsPerUnit, 0.9f, 0.5f);
            Assert.That(TopOf(_tiles.Photograph(_tiles.SpriteLit, CleanScale), height), Is.LessThan(still), "precondition: pressed");

            using var fresh = new PressedByHand(config);

            Assert.That(TopOf(_tiles.Photograph(_tiles.SpriteLit, CleanScale), height), Is.EqualTo(still));
        }

        /// <summary>Flat blades show their tips, not the dark of their roots: a dent is no hole.</summary>
        [UnityTest]
        public IEnumerator Clump_PressedFlat_ShowsItsTips()
        {
            const int height = 38;
            yield return _tiles.Stand("bush_tile");
            using var wind = _tiles.CreateStrongWind(out var config);
            var clump = StandClump(wind, height, out var sprite);
            SetWind(clump, 0f, 0f, 0f);
            var own = sprite.Cast<Color>().ToArray();
            int width = own.Length / height;
            using var pressed = new PressedByHand(config);
            pressed.Press((Vector2)_tiles.FootOf(0) / TilePhotographs.TexelsPerUnit, 0.9f, 0.86f);

            var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            var lower = own.Take(width * height * 2 / 5).Where(color => color.a > 0.5f).ToList();
            var upper = own.Skip(width * height * 2 / 5).Where(color => color.a > 0.5f).ToList();
            var row = Enumerable.Range(-ClumpReach, 2 * ClumpReach).Select(x => AtFoot(drawn, x, 0)).Where(color => color.a > 0.5f).ToList();
            Assert.That(upper.Average(color => color.g), Is.GreaterThan(lower.Average(color => color.g)), "precondition: dark roots");
            Assert.That(row, Is.Not.Empty);
            foreach (var color in row)
            {
                Assert.That(upper.Any(known => _tiles.IsNear(color, known, EdgeMix)), Is.True, $"{color} is of its upper part");
            }
        }

        /// <summary>At a dent's edge a clump goes from low to high from one of its ends to the other, so no clump stands there like a wall.</summary>
        [UnityTest]
        public IEnumerator Clump_AtTheEdgeOfAPatch_SlopesUpFromIt()
        {
            const int height = 38;
            yield return _tiles.Stand("bush_tile");
            using var wind = _tiles.CreateStrongWind(out var config);
            var clump = StandClump(wind, height, out _);
            SetWind(clump, 0f, 0f, 0f);
            config.GrassPressLean = 0f;
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            using var pressed = new PressedByHand(config);
            // Its left end is under the patch, its right end past it.
            pressed.Press((_tiles.FootOf(0) + new Vector2(-20f, 0f)) / TilePhotographs.TexelsPerUnit, 0.36f, 0.8f);

            var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            var losses = Enumerable.Range(-10, 20).Where(x => TopAt(still, x) > height / 2).Select(x => (X: x, Loss: 1f - (float)TopAt(drawn, x) / TopAt(still, x))).ToList();
            var left = losses.Where(column => column.X < -5).ToList();
            var right = losses.Where(column => column.X > 5).ToList();
            Assert.That(left, Is.Not.Empty);
            Assert.That(right, Is.Not.Empty);
            Assert.That(left.Average(column => column.Loss), Is.GreaterThan(right.Average(column => column.Loss) + 0.25f));
            Assert.That(right.Average(column => column.Loss), Is.LessThan(0.35f));

            int TopAt(TilePhotographs.Picture picture, int x)
            {
                return Enumerable.Range(0, height + 1).LastOrDefault(y => AtFoot(picture, x, y).a > 0.5f);
            }
        }

        /// <summary>The highest row of the clump at the first foot that shows anything.</summary>
        private int TopOf(TilePhotographs.Picture picture, int height)
        {
            return Enumerable.Range(0, height + 1).LastOrDefault(y => Enumerable.Range(-ClumpReach, 2 * ClumpReach).Any(x => AtFoot(picture, x, y).a > 0.5f));
        }

        /// <summary>The field's tiles of these names in a row, and the plants' material for the test to set the wind in.</summary>
        private IEnumerator Stand(params string[] tiles)
        {
            yield return _tiles.Stand(tiles);
            _plant = _tiles.Track(new Material(_game.Container.Resolve<PresentationConfig>().PlantMaterial));
        }

        private void SetWind(float strength, float time, float flow)
        {
            SetWind(_plant, strength, time, flow);
        }

        private void SetWind(Material material, float strength, float time, float flow)
        {
            material.SetFloat("_WindStrength", strength);
            material.SetFloat("_WindTime", time);
            material.SetFloat("_WindFlow", flow);
        }

        /// <summary>
        /// One clump of the waist-high grass at the row's first foot, in place of its tile, in a mesh as MeadowStrips writes it, and the
        /// colors of its sprite, row by row, as the default material draws them there. Returns its material.
        /// </summary>
        private Material StandClump(Wind wind, int height, out Color[,] sprite)
        {
            _tiles.Tilemap.GetComponent<TilemapRenderer>().enabled = false;
            // One with another on each side of it on the sheet.
            var clump = ((MapTile)_tiles.FindTile("meadow_grass_high_tile")).Clumps[3];
            var foot = (Vector3)(Vector2)_tiles.FootOf(0) / TilePhotographs.TexelsPerUnit;
            var asSprite = _tiles.Track(new GameObject("Sprite")).AddComponent<SpriteRenderer>();
            _tiles.Show(asSprite.gameObject);
            asSprite.transform.position = foot;
            asSprite.sprite = clump;
            asSprite.sharedMaterial = _tiles.SpriteLit;
            var still = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            asSprite.enabled = false;
            sprite = new Color[(int)clump.rect.height, (int)clump.rect.width];
            for (int y = 0; y < sprite.GetLength(0); y++)
            {
                for (int x = 0; x < sprite.GetLength(1); x++)
                {
                    sprite[y, x] = AtFoot(still, x - (int)clump.pivot.x, y);
                }
            }

            var rect = clump.rect;
            var places = new[] { new Vector2(-1f, 0f), new Vector2(rect.width + 1f, 0f), new Vector2(-1f, height), new Vector2(rect.width + 1f, height) };
            var mesh = _tiles.Track(new Mesh());
            mesh.SetVertices(places.Select(place => foot + (Vector3)(place - clump.pivot) / TilePhotographs.TexelsPerUnit).ToArray());
            mesh.SetColors(Enumerable.Repeat(Color.white, places.Length).ToArray());
            mesh.SetUVs(0, places);
            mesh.SetUVs(1, Enumerable.Repeat(new Vector4(rect.x, rect.y, rect.width, rect.height), places.Length).ToArray());
            mesh.SetUVs(2, Enumerable.Repeat(new Vector2(height, clump.pivot.x), places.Length).ToArray());
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            var strip = _tiles.Track(new GameObject("Strip"));
            _tiles.Show(strip);
            strip.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = wind.CreateGrassMaterial(clump.texture);
            strip.AddComponent<MeshRenderer>().sharedMaterial = material;
            return material;
        }

        /// <summary>Whether a row of the clump shows a row of its sprite, moved by so many texels, and nothing else; none past the sprite's rows.</summary>
        private bool IsRow(TilePhotographs.Picture drawn, int y, Color[,] sprite, int row, int shift)
        {
            int width = sprite.GetLength(1);
            bool isIn = row >= 0 && row < sprite.GetLength(0);
            for (int x = -ClumpReach - width; x < ClumpReach + width; x++)
            {
                int from = x - shift + width / 2;
                var wanted = isIn && from >= 0 && from < width ? sprite[row, from] : Color.clear;
                if (!_tiles.IsNear(AtFoot(drawn, x, y), wanted, EdgeMix))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The color so many texels from the row's first foot.</summary>
        private Color AtFoot(TilePhotographs.Picture picture, int x, int y)
        {
            var pivot = Vector2Int.RoundToInt(_tiles.Tilemap.GetSprite(_tiles.Cells[0]).pivot);
            return picture.At(0, pivot.x + x, pivot.y + y);
        }

        /// <summary>Pixel for pixel, without a tolerance.</summary>
        private void AssertSame(TilePhotographs.Picture drawn, TilePhotographs.Picture wanted, string what)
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

        /// <summary>The middle column of what is drawn of a tile above a row.</summary>
        private float MiddleOf(TilePhotographs.Picture picture, int tile, int fromRow)
        {
            var size = _tiles.SizeOf(tile);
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
            var texture = _tiles.Track(new Texture2D(size, size, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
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
    }
}
