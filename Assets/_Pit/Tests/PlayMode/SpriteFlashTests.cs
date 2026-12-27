using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Hits;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the flash's shader draws, read back from the screen's pixels (an EditMode run has no graphics): an enemy hit in
    /// the real game and the hero's bare, tinted body, each alone on a plain background, against the same sprite as its own
    /// material draws it.
    /// </summary>
    public sealed class SpriteFlashTests
    {
        private const int Size = 512;
        // No object of the game is on it.
        private const int EmptyLayer = 31;
        // World units of the picture's height: a sheet's pixel is two of the picture's.
        private const float PictureHeight = 2f;
        // Long enough that a flash stays on its first step while the test looks at it.
        private const float StillSeconds = 1e6f;
        private const float WaitSeconds = 30f;
        private const int Tries = 20;
        // The picture's colors are bytes, blended in linear space: a dark channel comes back a few steps off.
        private const int ColorStep = 6;

        private readonly Color32 _background = new Color32(0, 0, 255, 255);
        private readonly GameScenes _game = new GameScenes();
        private float _timeScale;
        private bool _decisionsOff;
        private PresentationConfig? _config;
        private float _flashStepSeconds;
        private Camera? _camera;
        private RenderTexture? _target;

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

            if (_config != null)
            {
                _config.FlashStepSeconds = _flashStepSeconds;
                _config = null;
            }

            if (_camera != null)
            {
                Object.Destroy(_camera.gameObject);
                _camera = null;
            }

            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
                _target = null;
            }
        }

        [UnityTest]
        public IEnumerator Flash_MixesTowardItsColor_AlphaAndTintKept()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var container = _game.Container;
            var watched = container.Resolve<WatchedLocation>();
            var units = container.Resolve<UnitViews>();
            var materials = container.Resolve<FlashMaterials>();
            var entityManager = _game.World.EntityManager;
            var hero = entityManager.GetBuffer<GroupMemberEntry>(watched.Group, true)[0].Character;
            var enemy = Entity.Null;
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (enemy == Entity.Null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                enemy = _game.Living(watched.Index).FirstOrDefault(unit => entityManager.GetComponentData<Team>(unit).Value == TeamKind.Enemies);
            }

            Assert.That(enemy, Is.Not.EqualTo(Entity.Null), $"an enemy in the field within {WaitSeconds} s");
            _game.SetDecisions(false);
            _decisionsOff = true;
            _config = container.Resolve<PresentationConfig>();
            _flashStepSeconds = _config.FlashStepSeconds;
            _config.FlashStepSeconds = StillSeconds;

            // After a slow frame several ticks run in one, and only the last one's hits are seen.
            var flash = materials.Of(FlashKind.Enemy, 0);
            for (int i = 0; i < Tries && !(units.TryGetView(enemy, out var tried) && tried.Body.sharedMaterial == flash); i++)
            {
                // Far from dying of the tries.
                entityManager.SetComponentData(enemy, new Health { Current = Tries * 2 * StatRules.Point });
                entityManager.AddComponentData(entityManager.CreateEntity(), new DamageRequest { Target = enemy, Source = hero, Amount = StatRules.Point });
                yield return _game.NextTick();
                yield return null;
            }

            // Paused: the sprites photographed stand still.
            Time.timeScale = 0f;
            yield return null;
            Assert.That(units.TryGetView(enemy, out var enemyView), Is.True);
            Assert.That(enemyView!.Body.sharedMaterial, Is.SameAs(flash), "the enemy hit in the game flashes");
            AssertEveryStep(enemyView, materials, "the enemy");

            Assert.That(units.TryGetView(hero, out var heroView), Is.True);
            heroView!.Body.color = new Color(0.9f, 0.6f, 0.4f);
            AssertEveryStep(heroView, materials, "the hero's tinted body");
            heroView.Body.color = heroView.BodyTint;
        }

        /// <summary>
        /// The body with each flash material, whole and half faded, against the body with its own: every pixel the config's
        /// share of the way to the flash's color (in sRGB), with the alpha it had. The body gets its material back.
        /// </summary>
        private void AssertEveryStep(UnitView view, FlashMaterials materials, string what)
        {
            var body = view.Body;
            var drawn = body.sharedMaterial;
            var tint = body.color;
            body.sharedMaterial = view.OwnMaterial;
            var own = Photograph(body);
            Assert.That(own.Distinct().Count(), Is.GreaterThan(4), $"{what}: a sprite is in the picture");
            var flashes = new[]
            {
                (FlashKind.Enemy, _config!.EnemyFlashColor, _config.EnemyFlashSteps),
                (FlashKind.Character, _config.CharacterFlashColor, _config.CharacterFlashSteps),
                (FlashKind.Heal, _config.HealFlashColor, _config.HealFlashSteps),
            };
            foreach (var (kind, color, steps) in flashes)
            {
                for (int step = 0; step < steps.Length; step++)
                {
                    float share = steps[step];
                    body.sharedMaterial = materials.Of(kind, step);
                    AssertMixed(own, Photograph(body), color, share, 1f, $"{what}, {kind}, step {step}");
                    body.color = new Color(tint.r, tint.g, tint.b, tint.a * 0.5f);
                    AssertMixed(own, Photograph(body), color, share, 0.5f, $"{what}, {kind}, step {step}, half faded");
                    body.color = tint;
                }
            }

            body.sharedMaterial = drawn;
        }

        private void AssertMixed(Color32[] own, Color32[] flashing, Color color, float share, float alpha, string what)
        {
            for (int i = 0; i < own.Length; i++)
            {
                // The background: nothing of the sprite, which must not flash either.
                var wanted = own[i].Equals(own[0]) ? (Color)own[0] : Color.Lerp(((Color)own[0]).linear, Color.Lerp(own[i], color, share).linear, alpha).gamma;
                if (!IsNear(flashing[i], wanted))
                {
                    Assert.Fail($"{what}: pixel {i % Size}, {i / Size} is {flashing[i]}, wanted {(Color32)wanted}, its own {own[i]}");
                }
            }
        }

        /// <summary>The picture's pixels: the renderer alone on the background.</summary>
        private Color32[] Photograph(SpriteRenderer renderer)
        {
            if (_camera == null)
            {
                _target = new RenderTexture(Size, Size, 24);
                _camera = new GameObject("FlashCamera").AddComponent<Camera>();
                _camera.enabled = false;
                _camera.orthographic = true;
                _camera.orthographicSize = PictureHeight * 0.5f;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = _background;
                _camera.cullingMask = 1 << EmptyLayer;
                _camera.targetTexture = _target;
            }

            _camera.transform.position = new Vector3(renderer.bounds.center.x, renderer.bounds.center.y, -10f);
            int layer = renderer.gameObject.layer;
            renderer.gameObject.layer = EmptyLayer;
            var picture = _game.Capture(_camera);
            try
            {
                return picture.GetPixels32();
            }
            finally
            {
                renderer.gameObject.layer = layer;
                Object.Destroy(picture);
            }
        }

        private bool IsNear(Color32 color, Color32 wanted)
        {
            return Mathf.Abs(color.r - wanted.r) <= ColorStep && Mathf.Abs(color.g - wanted.g) <= ColorStep && Mathf.Abs(color.b - wanted.b) <= ColorStep;
        }
    }
}
