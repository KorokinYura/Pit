using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The path line, its goal ring, the aimed skill's shape and the edge of an area that landed on the ground in a meadow of the
    /// field, as the game draws them: no blade covers one of their pixels and every blade beside them stands as without them. The
    /// pictures compared are all of one frame, so nothing else can have moved.
    /// </summary>
    public sealed class MarkPictureTests
    {
        private const int Width = 1280;
        private const int Height = 720;
        // Steps of a color's channel, of 255: less is the camera's last copy, which mixes a little of the next pixel into one.
        private const int Same = 3;
        // From so many on a pixel is a mark's.
        private const int Marked = 12;
        // The alphas of a landed area's picture: up to the first its faint inner band, from the second on its edge.
        private const float Faint = 0.28f;
        private const float Edge = 0.35f;
        // Less is nothing, and one minus it is opaque.
        private const float Trace = 0.01f;
        private const int SwingTicks = 6;

        private readonly int2 _half = new int2(9, 9);
        private readonly float2 _middle = new float2(53.5f, 37.5f);
        private readonly GameScenes _game = new GameScenes();
        private PresentationConfig _config = null!;
        private PresentationScene _scene = null!;
        private Location _location;
        private Entity _hero;
        private RenderTexture? _target;
        private Action? _restore;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            _restore?.Invoke();
            _restore = null;
            yield return null;
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
                _target = null;
            }
        }

        /// <summary>A circle, a cone and the range's ring around them; what the shape is filled with lies under the blades.</summary>
        [UnityTest]
        public IEnumerator AimedShape_NoBladeOverItsLines([Values("meadow_grass_tile", "meadow_grass_high_tile", "wheat_tile")] string tile, [Values(false, true)] bool isFar)
        {
            yield return StandInMeadow(tile, isFar);
            // Too clear to be drawn: only the lines are left.
            _config.AimFillColor = Color.clear;
            var aiming = _game.Container.Resolve<Aiming>();
            var shape = _game.Container.Resolve<AimShape>();
            foreach (bool isCone in new[] { false, true })
            {
                Aim(isCone);
                shape.Sync();
                Assert.That(shape.IsShown, Is.True, "precondition: aimed");
                var root = _scene.ViewRoot.GetComponentsInChildren<MeshFilter>().Single(filter => filter.sharedMesh == shape.Mesh).gameObject;

                AssertSeen(isCone ? "the cone" : "the circle", root.SetActive);

                aiming.TryCancel();
                shape.Sync();
            }
        }

        [UnityTest]
        public IEnumerator PathAndItsRing_NoBladeOverThem([Values("meadow_grass_tile", "meadow_grass_high_tile", "wheat_tile")] string tile, [Values(false, true)] bool isFar)
        {
            yield return StandInMeadow(tile, isFar);
            _game.Container.Resolve<GameSettings>().Paths = PathDisplay.Selected;
            _game.Container.Resolve<Selection>().TrySelect(_hero);
            // The enemies still stand.
            _game.SetDecisions(true);
            _game.SetEnemyDecisions(false);
            _game.Container.Resolve<ISimCommandSender>().OrderMove(_hero, _location.Origin + _middle + new float2(4f, -1.5f));
            var lines = _game.Container.Resolve<PathLines>();
            PathLine? line = null;
            for (int tick = 0; tick < 5 && !lines.TryGet(_hero, out line); tick++)
            {
                yield return _game.NextTick();
            }

            Assert.That(line, Is.Not.Null, "precondition: it walks");
            Assert.That(line!.HasRing, Is.True, "precondition: to a goal");

            AssertSeen("the line", isShown => line.Renderer.enabled = isShown);
            AssertSeen("the ring", isShown => line.Ring.enabled = isShown);
        }

        /// <summary>
        /// The taunt's wave half way and in its last, faded frame: no blade over its edge, the blades whole over the faint band
        /// inside it, and the band drawn on bare ground.
        /// </summary>
        [UnityTest]
        public IEnumerator LandedArea_NoBladeOverItsEdge_BladesOverItsBand([Values("meadow_grass_tile", "meadow_grass_high_tile", "wheat_tile")] string tile, [Values(false, true)] bool isFar)
        {
            yield return StandInMeadow(tile, isFar);
            var skill = AreaOnGround();
            var clip = _game.Container.Resolve<ContentAssetIndex>().AreaClip(skill)!;
            StartSwing(skill);
            SpriteRenderer? wave = null;
            for (int tick = 0; tick < 3 * SwingTicks && wave == null; tick++)
            {
                yield return _game.NextTick();
                wave = _scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().FirstOrDefault(renderer => Array.IndexOf(clip.Frames, renderer.sprite) >= 0);
            }

            Assert.That(wave, Is.Not.Null, "precondition: it landed");
            var shown = wave!.sprite;
            foreach (int frame in new[] { clip.Frames.Length / 2, clip.Frames.Length - 1 })
            {
                wave.sprite = clip.Frames[frame];

                AssertAreaSeen(wave, $"frame {frame}");
            }

            wave.sprite = shown;
        }

        private void AssertAreaSeen(SpriteRenderer area, string name)
        {
            var map = _game.Container.Resolve<MapView>().Instance!;
            var meadows = new DrawnMeadows(map);
            ShowOthers(map, false);
            var seen = Take();
            area.enabled = false;
            var grass = Take();
            var blades = TakeAlphas(area);
            meadows.Show(false);
            var ground = Take();
            area.enabled = true;
            var alone = Take();
            var alphas = TakeAlphas(area);
            meadows.Show(true);
            ShowOthers(map, true);

            int edge = 0;
            int covered = 0;
            int underBlades = 0;
            int cut = 0;
            int band = 0;
            int lost = 0;
            int changed = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                bool isBlade = blades[i] > 1f - Trace;
                int step = Step(alone[i], ground[i]);
                // Decor over the ground hides it too, the area or none under it: there the area makes no difference.
                if (alphas[i] >= Edge && step > Same)
                {
                    // Counted where a blade would be: elsewhere nothing could cover it.
                    edge += isBlade ? 1 : 0;
                    covered += Step(seen[i], alone[i]) > Same ? 1 : 0;
                }
                else if (alphas[i] > Trace && alphas[i] < Faint)
                {
                    band++;
                    if (isBlade)
                    {
                        underBlades++;
                        cut += Step(seen[i], grass[i]) > Same ? 1 : 0;
                    }
                    else if (blades[i] < Trace)
                    {
                        lost += Step(seen[i], alone[i]) > Same ? 1 : 0;
                    }
                }
                else if (step == 0)
                {
                    changed += Step(seen[i], grass[i]) > Same ? 1 : 0;
                }
            }

            Assert.That(edge, Is.GreaterThan(5), $"precondition, {name}: its edge runs through the grass");
            Assert.That(underBlades, Is.GreaterThan(5), $"precondition, {name}: its band lies under the grass");
            Assert.That(band, Is.GreaterThan(5), $"{name}: its band is drawn on bare ground");
            Assert.That(covered, Is.Zero, $"{name}: covered pixels of its edge, of {edge} in the grass");
            Assert.That(cut, Is.Zero, $"{name}: pixels of its band that lost their grass, of {underBlades}");
            Assert.That(lost, Is.Zero, $"{name}: pixels of its band between the blades not as on bare ground");
            Assert.That(changed, Is.Zero, $"{name}: pixels beside it that lost their grass");
        }

        /// <summary>
        /// How much of the ground right under a landed area each pixel hides, 0 to 1, by what is drawn from there up: the
        /// same picture over a white ground and over a black one.
        /// </summary>
        private float[] TakeAlphas(SpriteRenderer area)
        {
            var white = Texture2D.whiteTexture;
            var sprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
            var backdrop = new GameObject("Backdrop") { layer = area.gameObject.layer };
            try
            {
                backdrop.transform.position = area.transform.position;
                // Past the picture's edges at any zoom.
                backdrop.transform.localScale = new Vector3(200f, 200f, 1f);
                var renderer = backdrop.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingLayerID = area.sortingLayerID;
                renderer.sortingOrder = area.sortingOrder - 1;
                var overWhite = Take();
                renderer.color = Color.black;
                var overBlack = Take();
                // Blended in linear light.
                return overWhite.Select((pixel, i) => 1f - Mathf.GammaToLinearSpace(pixel.g / 255f) + Mathf.GammaToLinearSpace(overBlack[i].g / 255f)).ToArray();
            }
            finally
            {
                // At once: the next picture is taken in the same frame.
                Object.DestroyImmediate(backdrop);
                Object.DestroyImmediate(sprite);
            }
        }

        /// <summary>The content's first skill whose area lies on the ground.</summary>
        private ContentId AreaOnGround()
        {
            var assets = _game.Container.Resolve<ContentAssetIndex>();
            using var query = _game.World.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var skills = ref query.GetSingleton<ContentDatabase>().Blob.Value.Skills;
            for (int i = 0; i < skills.Length; i++)
            {
                if (assets.IsAreaOnGround(skills[i].Id) && assets.AreaClip(skills[i].Id) != null)
                {
                    return skills[i].Id;
                }
            }

            Assert.Fail("a skill whose area lies on the ground");
            return default;
        }

        /// <summary>The hero swings a skill around itself, whether it could use it or not; the area lands with nobody in it too.</summary>
        private void StartSwing(ContentId skill)
        {
            var entityManager = _game.World.EntityManager;
            using var clock = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            uint start = clock.GetSingleton<SimClock>().Tick + 1;
            entityManager.SetComponentData(_hero, new Swing { SkillId = skill, Target = _hero, Level = 1, StartTick = start, ImpactTick = start + SwingTicks });
            entityManager.SetComponentEnabled<Swing>(_hero, true);
        }

        private void AssertSeen(string mark, Action<bool> show)
        {
            var map = _game.Container.Resolve<MapView>().Instance!;
            var meadows = new DrawnMeadows(map);
            ShowOthers(map, false);
            var seen = Take();
            show(false);
            var grass = Take();
            meadows.Show(false);
            var ground = Take();
            show(true);
            var alone = Take();
            meadows.Show(true);
            ShowOthers(map, true);

            int marked = 0;
            int covered = 0;
            int changed = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                int step = Step(alone[i], ground[i]);
                if (step >= Marked)
                {
                    marked++;
                    covered += Step(seen[i], alone[i]) > Same ? 1 : 0;
                }
                else if (step == 0)
                {
                    changed += Step(seen[i], grass[i]) > Same ? 1 : 0;
                }
            }

            Assert.That(marked, Is.GreaterThan(5), $"precondition: {mark} is in the picture");
            Assert.That(covered, Is.Zero, $"covered of {marked} pixels of {mark}");
            Assert.That(changed, Is.Zero, $"pixels beside {mark} that lost their grass");
        }

        /// <summary>
        /// The units and what stands on the map. A mark cuts the blades before a unit's feet or a fence too, and there no picture
        /// tells which pixels are the mark's.
        /// </summary>
        private void ShowOthers(LocationMap map, bool isShown)
        {
            map.Walls.gameObject.SetActive(isShown);
            var units = _game.Container.Resolve<UnitViews>();
            foreach (var unit in units.Visible)
            {
                if (units.TryGetView(unit.Entity, out var view))
                {
                    view!.Root.SetActive(isShown);
                }
            }
        }

        private Color32[] Take()
        {
            var image = _game.Capture(_scene.Camera);
            var pixels = image.GetPixels32();
            Object.Destroy(image);
            return pixels;
        }

        private int Step(Color32 one, Color32 other)
        {
            return Mathf.Max(Mathf.Abs(one.r - other.r), Mathf.Abs(one.g - other.g), Mathf.Abs(one.b - other.b));
        }

        /// <summary>The hero aims the content's first shot with an area, or its first cone, at a place beside it, whether it could use it or not.</summary>
        private void Aim(bool isCone)
        {
            var entityManager = _game.World.EntityManager;
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var skills = ref query.GetSingleton<ContentDatabase>().Blob.Value.Skills;
            int index = 0;
            while (isCone ? skills[index].Target != SkillTarget.EnemiesInCone : !skills[index].IsShot || skills[index].AreaRadius <= 0f)
            {
                index++;
            }

            var aiming = _game.Container.Resolve<Aiming>();
            aiming.Begin(_hero, 0, new SkillBarSlot { SkillId = skills[index].Id });
            var place = _middle + new float2(2f, -0.5f);
            aiming.Point(_scene.Camera.WorldToScreenPoint(_scene.ViewRoot.TransformPoint(_game.Container.Resolve<IsoProjection>().ToView(place))), isOverUi: false);
        }

        /// <summary>The hero on manual control in the middle of a patch of tall grass on the field, the camera over it.</summary>
        private IEnumerator StandInMeadow(string tile, bool isFar)
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            _game.SetDecisions(false);
            var container = _game.Container;
            _config = container.Resolve<PresentationConfig>();
            _scene = container.Resolve<PresentationScene>();
            var settings = container.Resolve<GameSettings>();
            var fill = _config.AimFillColor;
            var paths = settings.Paths;
            float zoom = _game.SetZoom(isFar ? _config.MaxZoom : _config.DefaultZoom);
            _target = new RenderTexture(Width, Height, 24);
            _scene.Camera.targetTexture = _target;
            _restore = () =>
            {
                _config.AimFillColor = fill;
                settings.Paths = paths;
                _scene.Camera.targetTexture = null;
                container.Resolve<Aiming>().TryCancel();
                container.Resolve<CameraRig>().Follow();
                _game.SetZoom(zoom);
                _game.SetDecisions(true);
            };

            var watched = container.Resolve<WatchedLocation>();
            _location = _game.FindLocation(watched.Index);
            var entityManager = _game.World.EntityManager;
            _hero = _game.Living(watched.Index).First(entityManager.HasComponent<Character>);
            var control = entityManager.GetComponentData<Control>(_hero);
            _restore += () => entityManager.SetComponentData(_hero, control);
            entityManager.SetComponentData(_hero, new Control { Mode = ControlMode.Manual });
            // Back where it was: play mode keeps the hero for the next fixtures, and no enemy to fight is near this meadow.
            var before = entityManager.GetComponentData<LocalTransform>(_hero).Position.xy;
            _restore += () => _game.Stand(_hero, before);
            _game.Stand(_hero, _location.Origin + _middle);
            var painter = new MeadowPainter();
            Assert.That(container.Resolve<ContentAssetIndex>().TryGetLocation(new ContentId("hub"), out var village), Is.True);
            var painted = tile == "wheat_tile" ? village!.Map! : _game.PaintedMap();
            var map = container.Resolve<MapView>().Instance!;
            painter.PaintPatch(map, _game.PaintedMap(), painter.FindTile(painted, tile), (int2)math.floor(_middle), _half);
            container.Resolve<MeadowStrips>().Draw(map);
            yield return _game.NextTick();
            yield return null;
            var screen = new MapScreen(_scene, _config, container.Resolve<IsoProjection>(), container.Resolve<CameraRig>());
            screen.LookAt(_middle);
            yield return screen.Settle(() => null);
        }
    }
}
