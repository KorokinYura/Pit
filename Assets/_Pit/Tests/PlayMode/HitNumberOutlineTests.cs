using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.UI.Common;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the numbers' shader draws, read back from the screen's pixels (an EditMode run has no graphics): a damage, a
    /// crit and a heal number of the real game, each alone on a plain background.
    /// </summary>
    public sealed class HitNumberOutlineTests
    {
        private const int Width = 1920;
        private const int Height = 1080;
        // No object of the game is on it.
        private const int EmptyLayer = 31;
        // Long enough that a number doesn't fade while the test looks at it.
        private const float StillSeconds = 1e6f;
        // The vertex colors are linear bytes: a dark channel comes back a few steps off.
        private const int ColorStep = 5;
        private const int Tries = 20;
        private const int HurtHealth = 50;

        private readonly Color32 _background = new Color32(0, 0, 255, 255);
        private readonly GameScenes _game = new GameScenes();
        private float _timeScale;
        private bool _decisionsOff;
        private CameraScreen? _screen;
        private Camera? _camera;
        private PresentationConfig? _config;
        private float _numberSeconds;
        private Color _outlineColor;
        private float _outlineWidth;
        private Entity _hero;
        private Health _health;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            if (_decisionsOff)
            {
                _game.SetDecisions(true);
                _decisionsOff = false;
            }

            if (_hero != Entity.Null)
            {
                var entityManager = _game.World.EntityManager;
                if (entityManager.Exists(_hero))
                {
                    entityManager.SetComponentData(_hero, _health);
                }

                _hero = Entity.Null;
            }

            if (_config != null)
            {
                _config.NumberSeconds = _numberSeconds;
                _config.NumberOutlineColor = _outlineColor;
                _config.NumberOutlineWidth = _outlineWidth;
                _config = null;
            }

            if (_camera != null)
            {
                Object.Destroy(_camera.gameObject);
                _camera = null;
            }

            _screen?.Dispose();
            _screen = null;
        }

        [UnityTest]
        public IEnumerator EveryNumber_HasAClosedOutlineOfWholePixels()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var container = _game.Container;
            _game.SetDecisions(false);
            _decisionsOff = true;
            var config = TakeConfig();
            var scene = container.Resolve<PresentationScene>();
            _screen = new CameraScreen(scene.Camera, container.Resolve<Canvas>(), container.Resolve<CanvasScaler>(), Width, Height);
            _screen.Show(container.Resolve<UiScale>().ScaleFor(Height));

            var entityManager = _game.World.EntityManager;
            _hero = entityManager.GetBuffer<GroupMemberEntry>(container.Resolve<WatchedLocation>().Group, true)[0].Character;
            _health = entityManager.GetComponentData<Health>(_hero);
            // One digit: centered, its edges fall on half a font pixel.
            yield return Show(scene, new DamageRequest { Target = _hero, Amount = 4 * StatRules.Point }, "4");
            yield return Show(scene, new DamageRequest { Target = _hero, Amount = 14 * StatRules.Point, IsCritical = true }, "14");
            yield return Show(scene, new HealRequest { Target = _hero, Amount = 24 * StatRules.Point }, "+24");
            // Paused: no tick shows another number, and the time the numbers are drawn at stands still.
            Time.timeScale = 0f;
            yield return null;
            yield return null;

            var hits = container.Resolve<HitNumbers>();
            var hit = FindNumber(scene, "4")!;
            var crit = FindNumber(scene, "14")!;
            var heal = FindNumber(scene, "+24")!;
            var shown = new[] { hit, crit, heal };
            foreach (float zoom in new[] { config.MinZoom, config.MaxZoom, 16f })
            {
                scene.Camera.orthographicSize = zoom;
                hits.Sync(Time.time);
                foreach (var number in shown)
                {
                    AssertDrawn(scene.Camera, number, config, OutlineWidth(scene.Camera, number, config), 1f, $"{number.text} at zoom {zoom}");
                }
            }

            // The shipped look at 1080p, in plain numbers.
            scene.Camera.orthographicSize = config.DefaultZoom;
            hits.Sync(Time.time);
            AssertDrawn(scene.Camera, hit, config, 1, 1f, "a hit at the default zoom");
            AssertDrawn(scene.Camera, heal, config, 1, 1f, "a heal at the default zoom");
            AssertDrawn(scene.Camera, crit, config, 2, 1f, "a crit at the default zoom");

            config.NumberOutlineWidth = 1f;
            config.NumberOutlineColor = new Color(0.6f, 0f, 0.4f);
            hits.Sync(Time.time);
            foreach (var number in shown)
            {
                AssertDrawn(scene.Camera, number, config, OutlineWidth(scene.Camera, number, config), 1f, $"{number.text}, another outline");
            }

            config.NumberOutlineWidth = _outlineWidth;
            config.NumberOutlineColor = _outlineColor;
            Assert.That(config.NumberHoldShare, Is.GreaterThanOrEqualTo(0.5f), "NumberHoldShare in PresentationConfig.asset: a number undimmed in the middle of its life is the shipped look");
            hits.Sync(Time.time + StillSeconds * 0.5f);
            foreach (var number in shown)
            {
                AssertDrawn(scene.Camera, number, config, OutlineWidth(scene.Camera, number, config), 1f, $"{number.text}, in the middle of its life");
            }

            float halfFaded = (1f + config.NumberHoldShare) * 0.5f;
            hits.Sync(Time.time + StillSeconds * halfFaded);
            foreach (var number in shown)
            {
                AssertDrawn(scene.Camera, number, config, OutlineWidth(scene.Camera, number, config), 0.5f, $"{number.text}, half faded");
            }
        }

        /// <summary>The screen pixels of a font pixel.</summary>
        private int FontPixel(Camera view, TextMeshPro number)
        {
            return Mathf.RoundToInt(number.transform.lossyScale.x * Height / (2f * view.orthographicSize) / number.font.faceInfo.pointSize);
        }

        /// <summary>The config's width in whole screen pixels, at least one and at most a font pixel.</summary>
        private int OutlineWidth(Camera view, TextMeshPro number, PresentationConfig config)
        {
            int fontPixel = FontPixel(view, number);
            return Mathf.Clamp(Mathf.FloorToInt(config.NumberOutlineWidth * fontPixel + 0.5f), 1, fontPixel);
        }

        /// <summary>
        /// The number drawn alone: its glyphs' pixels in its color, every pixel within <paramref name="width"/> of one
        /// (corners too) in the outline's color, every other one the background; both colors blended over the background
        /// by the same <paramref name="alpha"/>.
        /// </summary>
        private void AssertDrawn(Camera view, TextMeshPro number, PresentationConfig config, int width, float alpha, string what)
        {
            int fontPixel = FontPixel(view, number);
            var pixels = Photograph(view, number);
            var colors = pixels.Distinct().ToList();
            Assert.That(colors, Has.Count.EqualTo(3), $"{what}: the background, the number and its outline, nothing in between");
            Assert.That(IsNear(colors[0], _background), Is.True, $"{what}: the number is inside the picture");

            // The outline is met first: it is what the background touches.
            var outline = colors[1];
            var glyphs = colors[2];
            var wantedGlyphs = Blend(number.color, alpha);
            var wantedOutline = Blend(config.NumberOutlineColor, alpha);
            Assert.That(IsNear(glyphs, wantedGlyphs), Is.True, $"{what}: drawn {glyphs}, wanted {wantedGlyphs}");
            Assert.That(IsNear(outline, wantedOutline), Is.True, $"{what}: outline {outline}, wanted {wantedOutline}");

            Assert.That(pixels.Count(pixel => pixel.Equals(glyphs)), Is.EqualTo(CountInk(number) * fontPixel * fontPixel), $"{what}: the glyphs are whole");
            var expected = new Color32[pixels.Length];
            Array.Fill(expected, colors[0]);
            Paint(pixels, expected, glyphs, outline, width);
            Paint(pixels, expected, glyphs, glyphs, 0);
            Assert.That(pixels.Where((pixel, i) => !pixel.Equals(expected[i])).Count(), Is.Zero, $"{what}: pixels unlike a closed outline of {width}");
        }

        /// <summary>A color over the background as the screen blends it, in linear space.</summary>
        private Color32 Blend(Color color, float alpha)
        {
            return Color.Lerp(((Color)_background).linear, color.linear, color.a * alpha).gamma;
        }

        /// <summary>Paints <paramref name="color"/> over every pixel within <paramref name="reach"/> of one of the glyphs.</summary>
        private void Paint(Color32[] pixels, Color32[] target, Color32 glyphs, Color32 color, int reach)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                if (!pixels[i].Equals(glyphs))
                {
                    continue;
                }

                for (int y = -reach; y <= reach; y++)
                {
                    for (int x = -reach; x <= reach; x++)
                    {
                        target[i + y * Width + x] = color;
                    }
                }
            }
        }

        /// <summary>The font pixels of the number's glyphs, counted in the font's atlas.</summary>
        private int CountInk(TextMeshPro number)
        {
            var atlas = number.font.atlasTexture;
            int ink = 0;
            for (int i = 0; i < number.textInfo.characterCount; i++)
            {
                var rect = number.textInfo.characterInfo[i].textElement.glyph.glyphRect;
                for (int y = rect.y; y < rect.y + rect.height; y++)
                {
                    for (int x = rect.x; x < rect.x + rect.width; x++)
                    {
                        ink += atlas.GetPixel(x, y).a > 0.5f ? 1 : 0;
                    }
                }
            }

            return ink;
        }

        /// <summary>The screen's pixels, from the bottom left, as a camera at the game's camera's place sees the number alone.</summary>
        private Color32[] Photograph(Camera view, TextMeshPro number)
        {
            if (_camera == null)
            {
                _camera = new GameObject("NumberCamera").AddComponent<Camera>();
                _camera.enabled = false;
                _camera.orthographic = true;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = _background;
                _camera.cullingMask = 1 << EmptyLayer;
                _camera.targetTexture = _screen!.Texture;
            }

            _camera.transform.position = view.transform.position;
            _camera.orthographicSize = view.orthographicSize;
            int layer = number.gameObject.layer;
            number.gameObject.layer = EmptyLayer;
            var picture = _game.Capture(_camera);
            try
            {
                Assert.That((picture.width, picture.height), Is.EqualTo((Width, Height)));
                return picture.GetPixels32();
            }
            finally
            {
                number.gameObject.layer = layer;
                Object.Destroy(picture);
            }
        }

        private PresentationConfig TakeConfig()
        {
            var config = _game.Container.Resolve<PresentationConfig>();
            _numberSeconds = config.NumberSeconds;
            _outlineColor = config.NumberOutlineColor;
            _outlineWidth = config.NumberOutlineWidth;
            _config = config;
            config.NumberSeconds = StillSeconds;
            return config;
        }

        /// <summary>
        /// Sends a request until its number is on screen: after a slow frame several ticks run in one, and only the last
        /// one's numbers show.
        /// </summary>
        private IEnumerator Show<TRequest>(PresentationScene scene, TRequest request, string text)
            where TRequest : unmanaged, IComponentData
        {
            var entityManager = _game.World.EntityManager;
            for (int i = 0; i < Tries && FindNumber(scene, text) == null; i++)
            {
                // Hurt, so a heal restores something, and far from dying.
                entityManager.SetComponentData(_hero, new Health { Current = HurtHealth * StatRules.Point });
                entityManager.AddComponentData(entityManager.CreateEntity(), request);
                yield return _game.NextTick();
                yield return null;
            }

            Assert.That(FindNumber(scene, text), Is.Not.Null, $"\"{text}\" is shown within {Tries} tries");
        }

        private TextMeshPro? FindNumber(PresentationScene scene, string text)
        {
            return scene.ViewRoot.GetComponentsInChildren<TextMeshPro>().FirstOrDefault(number => number.text == text);
        }

        private bool IsNear(Color32 color, Color32 wanted)
        {
            return Mathf.Abs(color.r - wanted.r) <= ColorStep && Mathf.Abs(color.g - wanted.g) <= ColorStep && Mathf.Abs(color.b - wanted.b) <= ColorStep;
        }
    }
}
