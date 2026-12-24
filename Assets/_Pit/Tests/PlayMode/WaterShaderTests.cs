using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What Water.shader draws: a pond of eight by eight cells alone in the picture of <see cref="TilePhotographs"/>. Which cells it is
    /// drawn on: WaterSurfaceTests (EditMode).
    /// </summary>
    public sealed class WaterShaderTests
    {
        private const float CleanScale = 1f;
        private const float WrapHair = 2e-5f;
        // The shader's GlintSteps.
        private const int GlintSteps = 188;
        // The middle of the picture, from its lower left texel; the row's foot is 40 texels above its lower edge.
        private const int MiddleX = 120;
        private const int MiddleY = 160;
        private const int FootY = 40;
        // The pond's first and last cell on each axis; its middle is the corner between the fourth and the fifth.
        private const int First = 3;
        private const int Last = 10;
        // Texels up and down the screen by which the two may differ at the shore: the shader's fine noise frays it by two or three,
        // and it blends between the baked texels, two of these high, where WaterSurface.IsDrawnAt takes the one it is in.
        private const int Fray = 5;

        private readonly GameScenes _game = new GameScenes();
        private TilePhotographs _tiles = null!;
        private PresentationConfig _config = null!;
        private Wind? _wind;
        private WaterSurface? _surface;
        private Transform? _root;

        [SetUp]
        public void SetUp()
        {
            _tiles = new TilePhotographs(_game);
        }

        [TearDown]
        public void TearDown()
        {
            _surface?.Clear();
            _surface = null;
            _wind?.Dispose();
            _wind = null;
            _root = null;
            _tiles.Dispose();
        }

        /// <summary>Far from the shore each pixel is one of the look's own colors, in the light that falls on it.</summary>
        [UnityTest]
        public IEnumerator DeepWater_OnlyTheLooksColors()
        {
            yield return StandAlone();
            var look = CreateLook();
            var light = Photograph(WaterDepth.Deep, CreateWhiteLook());
            var drawn = Photograph(WaterDepth.Deep, look);
            var wanted = look.Tones.Append(look.Glint).Append(look.Foam).Select(color => color.linear).ToList();

            var seen = new HashSet<int>();
            foreach (int pixel in Interior(drawn))
            {
                var color = Unlit(drawn.Pixels[pixel], light.Pixels[pixel]);
                int found = wanted.FindIndex(tone => _tiles.IsNear(color, tone, 0.01f));
                Assert.That(found, Is.Not.Negative, $"{color} at {drawn.TexelOf(pixel)}");
                seen.Add(found);
            }

            Assert.That(seen.Count, Is.GreaterThan(2), "ripples in several tones");
        }

        /// <summary>The bed shows through the shallows as far as the look is clear, and never through the deep.</summary>
        [UnityTest]
        public IEnumerator Bed_ShowsThroughTheShallowsOnly()
        {
            yield return StandAlone();
            var murky = CreateLook();
            murky.Clearness = 0f;
            var clear = CreateLook();
            clear.Clearness = 0.6f;

            Assert.That(ShareChanged(Photograph(WaterDepth.Shallow, murky), Photograph(WaterDepth.Shallow, clear)), Is.GreaterThan(0.9f), "in the shallows");
            Assert.That(ShareChanged(Photograph(WaterDepth.Deep, murky), Photograph(WaterDepth.Deep, clear)), Is.Zero, "in the deep");
        }

        /// <summary>What <see cref="WaterSurface.ColorOfShallows"/> says is what most of a ford has: whoever wades is covered with it.</summary>
        [UnityTest]
        public IEnumerator Shallows_HaveTheColorTheySay()
        {
            yield return StandAlone();
            var look = CreateLook();
            look.Clearness = 0.38f;
            var light = Photograph(WaterDepth.Deep, CreateWhiteLook());
            var drawn = Photograph(WaterDepth.Shallow, look);

            var colors = Interior(drawn).Select(pixel => Unlit(drawn.Pixels[pixel], light.Pixels[pixel]).gamma).ToList();
            var middle = new Color(Middle(colors.Select(color => color.r)), Middle(colors.Select(color => color.g)), Middle(colors.Select(color => color.b)));
            var said = _surface!.ColorOfShallows(look);

            TestContext.WriteLine($"drawn {middle}, said {said}");
            // Half of what the next tone would change (0.06).
            Assert.That(_tiles.IsNear(middle, said, 0.03f), Is.True, $"drawn {middle}, said {said}");
        }

        /// <summary>Opaque inside, nothing beyond the cells beside it, and the far shore has a bank of earth that the near one hides.</summary>
        [UnityTest]
        public IEnumerator Pond_OpaqueInside_NothingBeyondItsBank()
        {
            yield return StandAlone();
            var light = Photograph(WaterDepth.Deep, CreateWhiteLook());

            foreach (int pixel in Interior(light))
            {
                Assert.That(light.Pixels[pixel].a, Is.EqualTo(1f).Within(0.01f), $"at {light.TexelOf(pixel)}");
            }

            for (int pixel = 0; pixel < light.Pixels.Length; pixel++)
            {
                // Five cells from the middle: the pond's four and its bank's one.
                if (CellsFromMiddle(light, pixel) > 5.05f)
                {
                    Assert.That(light.Pixels[pixel].a, Is.Zero, $"at {light.TexelOf(pixel)}");
                }
            }

            // All water is white in this look, the earth of the bank is not.
            Assert.That(EarthRows(light, 1), Is.InRange(3, 12), "the bank's height under the far shore");
            Assert.That(EarthRows(light, -1), Is.Zero, "the near shore hides its own");
        }

        /// <summary>
        /// <see cref="WaterSurface.IsDrawnAt"/> and the shader have one rule for where the water ends under the far shore's bank, but for
        /// the few texels by which the shader frays it.
        /// </summary>
        [UnityTest]
        public IEnumerator UnderTheFarShore_DrawnWhereTheSurfaceSays()
        {
            yield return StandAlone();
            Assert.That(_config.WaterEdge.BankHeight, Is.GreaterThan(Fray), "precondition: a bank left out would show");
            var dark = CreateLook();
            dark.Glint = Color.black;
            // Only the water's colors come from the look, so what differs is water; the bank and the rim don't.
            var one = Photograph(WaterDepth.Deep, CreateWhiteLook());
            var other = Photograph(WaterDepth.Deep, dark);

            int water = 0;
            int none = 0;
            var wrong = new List<string>();
            for (int x = MiddleX - 40; x <= MiddleX + 40; x += 8)
            {
                for (int y = MiddleY; y < 2 * MiddleY - Fray; y++)
                {
                    bool isSaid = _surface!.IsDrawnAt(PlaceOf(x, y));
                    if (_surface.IsDrawnAt(PlaceOf(x, y - Fray)) != isSaid || _surface.IsDrawnAt(PlaceOf(x, y + Fray)) != isSaid)
                    {
                        continue;
                    }

                    water += isSaid ? 1 : 0;
                    none += isSaid ? 0 : 1;
                    if (_tiles.IsNear(one.AtTexel(x, y), other.AtTexel(x, y), 0.002f) == isSaid)
                    {
                        wrong.Add($"({x}, {y}) {(isSaid ? "no water" : "water")}");
                    }
                }
            }

            Assert.That(water, Is.GreaterThan(0), "precondition: some places in the water");
            Assert.That(none, Is.GreaterThan(0), "precondition: some places beyond it");
            Assert.That(wrong, Is.Empty);
        }

        /// <summary>
        /// Where <see cref="Wind"/> starts its clock or the ripples' way again the picture goes on, from bank to bank: this fails when
        /// its periods and the shader's don't belong together. Only the glints change where the clock starts again, as they do at
        /// each of their steps: no more than there.
        /// </summary>
        [UnityTest]
        public IEnumerator AtTheWrap_ThePictureGoesOn([Values("_WindTime", "_WaterPhase")] string wrapped)
        {
            yield return StandAlone();
            // One of the two at a time: the ripples stand, or come to their wrap before the clock comes to its own.
            bool isClock = wrapped == "_WindTime";
            float seconds = isClock ? (float)_wind!.ClockPeriod : 40f;
            _config.WaterWindSpeed = 0f;
            // Ten times the 256 cells of the shader's noise.
            _config.WaterCalmSpeed = isClock ? 0f : 2560f / seconds;
            _config.WaterRings.Chance = 1f;
            var look = CreateLook();
            // No other color of the picture is without green and has both others.
            look.Glint = Color.magenta;
            var material = Draw(WaterDepth.Deep, look);
            var steps = new List<float>();
            foreach (int step in isClock ? new[] { 40, 75, 110, 150 } : Array.Empty<int>())
            {
                var (stepBefore, stepAfter) = Across(material, seconds * step / GlintSteps);
                steps.Add(ShareChanged(stepBefore, stepAfter, IsDrawn));
            }

            _wind!.Sync(seconds * 0.9f - material.GetFloat("_WindTime"));
            var other = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            float last = material.GetFloat(wrapped);
            var (before, after) = Across(material, seconds);
            float first = material.GetFloat(wrapped);

            Assert.That(last, Is.GreaterThan(1f), "precondition: far from its start before the wrap");
            Assert.That(first, Is.LessThan(0.01f), "precondition: started again after it");
            float moved = ShareChanged(other, before, IsNoGlint);
            float changed = ShareChanged(before, after, IsNoGlint);
            float withGlints = ShareChanged(before, after, IsDrawn);
            TestContext.WriteLine($"{wrapped}: moved {moved:P2}, at the wrap {changed:P2}, with glints {withGlints:P2}, at glint steps {string.Join(", ", steps.Select(step => step.ToString("P2")))}");
            Assert.That(moved, Is.GreaterThan(0.01f), "the water moves");
            // Fixed, not a part of what moves: a jump of the rings alone is small beside the foam. The clock's wrap changes nothing,
            // the ripples' way a few pixels at a tone's edge (0.2 %).
            Assert.That(changed, Is.LessThan(isClock ? 0.001f : 0.004f), "the share of pixels without a glint that changed at the wrap");
            if (isClock)
            {
                Assert.That(steps, Has.All.GreaterThan(0f), "precondition: the glints change at their steps");
                // By chance one step changes a few more of them than another.
                Assert.That(withGlints, Is.LessThan(1.5f * steps.Average()), "the glints change as at any step");
            }
            else
            {
                Assert.That(withGlints, Is.LessThan(moved / 5f), "within one of their steps the glints stand");
            }
        }

        /// <summary>In a calm the water still has its colors, and its ripples still run.</summary>
        [UnityTest]
        public IEnumerator Calm_TheRipplesRun()
        {
            yield return StandAlone();
            _config.StrongWindStrength = 0f;
            var material = Draw(WaterDepth.Deep, CreateLook());
            _wind!.Sync(1f);
            Assert.That(material.GetFloat("_WindStrength"), Is.Zero, "precondition");
            var before = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

            _wind.Sync(1f);

            var after = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            Assert.That(Interior(after).All(pixel => after.Pixels[pixel].a > 0.99f), Is.True);
            Assert.That(ShareChanged(before, after), Is.InRange(0.01f, 0.9f));
        }

        /// <summary>Everything lies on the art's pixels and moves by whole ones: all screen pixels of a texel have one color.</summary>
        [UnityTest]
        public IEnumerator EachTexel_HasOneColor([Values(WaterDepth.Deep, WaterDepth.Shallow)] WaterDepth depth)
        {
            yield return StandAlone();
            Draw(depth, CreateLook());
            _wind!.Sync(3.37f);

            var drawn = _tiles.Photograph(_tiles.SpriteLit, 3f);

            for (int pixel = 0; pixel < drawn.Pixels.Length; pixel++)
            {
                var texel = drawn.TexelOf(pixel);
                Assert.That(_tiles.IsNear(drawn.Pixels[pixel], drawn.AtTexel(texel.x, texel.y), 0.01f), Is.True, $"at {texel}");
            }
        }

        /// <summary>Fish leave rings on the deep, by chance and the clock alone, and none in a ford.</summary>
        [UnityTest]
        public IEnumerator Rings_OnTheDeepOnly([Values(WaterDepth.Deep, WaterDepth.Shallow)] WaterDepth depth)
        {
            yield return StandAlone();
            var material = Draw(depth, CreateLook());
            var never = material.GetVector("_WaterRings");
            never.y = 0f;
            var always = never;
            always.y = 1f;
            float most = 0f;
            for (int second = 0; second < 6; second++)
            {
                _wind!.Sync(1f);
                material.SetVector("_WaterRings", never);
                var without = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
                material.SetVector("_WaterRings", always);
                most = Mathf.Max(most, ShareChanged(without, _tiles.Photograph(_tiles.SpriteLit, CleanScale)));
            }

            if (depth == WaterDepth.Deep)
            {
                Assert.That(most, Is.InRange(0.001f, 0.3f));
            }
            else
            {
                Assert.That(most, Is.Zero);
            }
        }

        /// <summary>The empty picture and a wind that goes any step at once.</summary>
        private IEnumerator StandAlone()
        {
            yield return _tiles.Stand("bush_tile");
            // Only its place is used.
            _tiles.Tilemap.GetComponent<TilemapRenderer>().enabled = false;
            _wind = _tiles.CreateStrongWind(out _config);
            _surface = new WaterSurface(_config, new WaterCells(), _wind, new ViewDestroyer());
        }

        private TilePhotographs.Picture Photograph(WaterDepth depth, WaterLook look)
        {
            Draw(depth, look);
            return _tiles.Photograph(_tiles.SpriteLit, CleanScale);
        }

        /// <summary>The pond in place of the last one; returns its material.</summary>
        private Material Draw(WaterDepth depth, WaterLook look)
        {
            if (_root != null)
            {
                _root.gameObject.SetActive(false);
            }

            var map = _tiles.Track(new GameObject("Pond")).AddComponent<LocationMap>();
            _root = map.transform;
            var grid = map.gameObject.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);
            var ground = new GameObject("Ground");
            ground.transform.SetParent(_root, false);
            map.Ground = ground.AddComponent<Tilemap>();
            var dry = CreateTile("dry_tile");
            var water = CreateTile("water_tile");
            water.Water = depth;
            water.WaterLook = look;
            water.Under = dry;
            for (int y = 0; y <= First + Last; y++)
            {
                for (int x = 0; x <= First + Last; x++)
                {
                    bool isWater = x >= First && x <= Last && y >= First && y <= Last;
                    map.Ground.SetTile(new Vector3Int(x, y, 0), isWater ? water : dry);
                }
            }

            // Its middle on the picture's: whole texels, as the game's maps lie.
            var middle = _tiles.FootOf(0) + new Vector2(0f, MiddleY - FootY);
            _root.position = (Vector3)(middle / TilePhotographs.TexelsPerUnit) - grid.CellToLocal(new Vector3Int(First + 4, First + 4, 0));
            var tiles = new GroundTiles();
            tiles.Read(map.Ground);
            _surface!.Draw(map, tiles);
            tiles.Write();
            _surface.Finish();
            var renderer = _root.GetComponentInChildren<MeshRenderer>();
            _tiles.Show(renderer.gameObject);
            return renderer.sharedMaterial;
        }

        private MapTile CreateTile(string name)
        {
            var tile = _tiles.Track(ScriptableObject.CreateInstance<MapTile>());
            tile.name = name;
            tile.Layer = MapLayer.Ground;
            return tile;
        }

        private WaterLook CreateLook()
        {
            var look = _tiles.Track(ScriptableObject.CreateInstance<WaterLook>());
            for (int i = 0; i < look.Tones.Length; i++)
            {
                look.Tones[i] = new Color(0f, 0.2f + 0.1f * i, 0.9f - 0.1f * i);
            }

            look.Glint = Color.white;
            look.Foam = Color.red;
            return look;
        }

        private WaterLook CreateWhiteLook()
        {
            var look = _tiles.Track(ScriptableObject.CreateInstance<WaterLook>());
            Array.Fill(look.Tones, Color.white);
            look.Glint = Color.white;
            look.Foam = Color.white;
            return look;
        }

        /// <summary>The pixels at most two cells from the pond's middle, so two or more from its shore.</summary>
        private List<int> Interior(TilePhotographs.Picture picture)
        {
            return Enumerable.Range(0, picture.Pixels.Length).Where(pixel => CellsFromMiddle(picture, pixel) < 2f).ToList();
        }

        /// <summary>The larger distance on the two axes of the map.</summary>
        private float CellsFromMiddle(TilePhotographs.Picture picture, int pixel)
        {
            var texel = picture.TexelOf(pixel);
            var from = math.abs(PlaceOf(texel.x, texel.y) - (First + 4));
            return math.cmax(from);
        }

        /// <summary>The place on the map, in cells, under the middle of a texel of the picture.</summary>
        private float2 PlaceOf(int x, int y)
        {
            float right = (x + 0.5f - MiddleX) / 32f;
            float up = (y + 0.5f - MiddleY) / 16f;
            return First + 4 + new float2(up + right, up - right) / 2f;
        }

        /// <summary>Straight up (1) or down (-1) the screen from the pond's middle: how many opaque pixels are darker than the white water.</summary>
        private int EarthRows(TilePhotographs.Picture light, int way)
        {
            float bright = light.AtTexel(MiddleX, MiddleY).g;
            int rows = 0;
            for (int y = MiddleY; y >= 0 && y < 2 * MiddleY; y += way)
            {
                var color = light.AtTexel(MiddleX, y);
                rows += color.a > 0.99f && color.g < 0.7f * bright ? 1 : 0;
            }

            return rows;
        }

        private float Middle(IEnumerable<float> values)
        {
            var sorted = values.OrderBy(value => value).ToList();
            return sorted[sorted.Count / 2];
        }

        private Color Unlit(Color color, Color light)
        {
            return new Color(color.r / light.r, color.g / light.g, color.b / light.b, color.a);
        }

        /// <summary>The pictures a hair before and after a moment of the wind's first round.</summary>
        private (TilePhotographs.Picture Before, TilePhotographs.Picture After) Across(Material material, float seconds)
        {
            _wind!.Sync(seconds - WrapHair - material.GetFloat("_WindTime"));
            var before = _tiles.Photograph(_tiles.SpriteLit, CleanScale);
            _wind.Sync(2f * WrapHair);
            return (before, _tiles.Photograph(_tiles.SpriteLit, CleanScale));
        }

        private bool IsDrawn(Color color)
        {
            return color.a > 0f;
        }

        private bool IsNoGlint(Color color)
        {
            return IsDrawn(color) && !(color.g < 0.001f && color.r > 0.01f && color.b > 0.01f);
        }

        /// <summary>The share of the whole picture's pixels, those counted in both, that differ.</summary>
        private float ShareChanged(TilePhotographs.Picture one, TilePhotographs.Picture other, Func<Color, bool> isCounted)
        {
            var counted = Enumerable.Range(0, one.Pixels.Length).Where(pixel => isCounted(one.Pixels[pixel]) && isCounted(other.Pixels[pixel])).ToList();
            return (float)counted.Count(pixel => !_tiles.IsNear(one.Pixels[pixel], other.Pixels[pixel], 0.002f)) / counted.Count;
        }

        /// <summary>The share of the pond's inner pixels that differ.</summary>
        private float ShareChanged(TilePhotographs.Picture one, TilePhotographs.Picture other)
        {
            var interior = Interior(one);
            return (float)interior.Count(pixel => !_tiles.IsNear(one.Pixels[pixel], other.Pixels[pixel], 0.002f)) / interior.Count;
        }
    }
}
