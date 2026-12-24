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
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The path line, its goal ring and the aimed skill's shape in a meadow of the field, as the game draws them: no blade covers
    /// one of their pixels and every blade beside them stands as without them. The pictures compared are all of one frame, so
    /// nothing else can have moved.
    /// </summary>
    public sealed class MarkPictureTests
    {
        private const int Width = 1280;
        private const int Height = 720;
        // Steps of a color's channel, of 255: less is the camera's last copy, which mixes a little of the next pixel into one.
        private const int Same = 3;
        // From so many on a pixel is a mark's.
        private const int Marked = 12;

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

        /// <summary>A circle, a cone and the range's ring around them; what the shape is filled with is seen between the blades only.</summary>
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

        private void AssertSeen(string mark, Action<bool> show)
        {
            var map = _game.Container.Resolve<MapView>().Instance!;
            var meadows = new DrawnMeadows(map);
            // A mark cuts the blades before a unit's feet or a fence too, and there no picture tells which pixels are the mark's.
            ShowUnits(false);
            map.Walls.gameObject.SetActive(false);
            var seen = Take();
            show(false);
            var grass = Take();
            meadows.Show(false);
            var ground = Take();
            show(true);
            var alone = Take();
            meadows.Show(true);
            ShowUnits(true);
            map.Walls.gameObject.SetActive(true);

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

        private void ShowUnits(bool isShown)
        {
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
            entityManager.SetComponentData(_hero, new Control { Mode = ControlMode.Manual });
            _game.Stand(_hero, _location.Origin + _middle);
            var painter = new MeadowPainter();
            Assert.That(container.Resolve<ContentAssetIndex>().TryGetLocation(new ContentId("hub"), out var village), Is.True);
            var painted = tile == "wheat_tile" ? village!.Map! : _game.PaintedMap();
            var map = container.Resolve<MapView>().Instance!;
            painter.PaintPatch(map, painter.FindTile(painted, tile), (int2)math.floor(_middle), _half);
            container.Resolve<MeadowStrips>().Draw(map);
            yield return _game.NextTick();
            yield return null;
            var screen = new MapScreen(_scene, _config, container.Resolve<IsoProjection>(), container.Resolve<CameraRig>());
            screen.LookAt(_middle);
            yield return screen.Settle(() => null);
        }
    }
}
