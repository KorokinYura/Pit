using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>The grass of the game's own meadows while the game is paused: like the wind it goes by real time.</summary>
    public sealed class PausedGrassTests
    {
        // Far more than the grass takes to rise.
        private const float RiseSeconds = 5f;
        // Tall grass all around the hero, so that only it is pressed.
        private const int AroundCells = 2;

        private readonly GameScenes _game = new GameScenes();
        private Action? _restore;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            _restore?.Invoke();
            _restore = null;
        }

        [UnityTest]
        public IEnumerator Paused_GrassRisesWhereTheHeroStood()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var container = _game.Container;
            var config = container.Resolve<PresentationConfig>();
            var camera = container.Resolve<CameraRig>();
            _game.SetDecisions(false);
            float zoom = _game.SetZoom(config.DefaultZoom);
            var watched = container.Resolve<WatchedLocation>();
            var hero = _game.Living(watched.Index).First(_game.World.EntityManager.HasComponent<Character>);
            var heroPlace = _game.World.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy;
            _restore = () =>
            {
                _game.Stand(hero, heroPlace);
                camera.Follow();
                _game.SetZoom(zoom);
                _game.SetDecisions(true);
            };
            var place = PlaceInAMeadow();
            _game.Stand(hero, watched.Origin + place);
            yield return _game.NextTick();
            var screen = new MapScreen(container.Resolve<PresentationScene>(), config, container.Resolve<IsoProjection>(), camera);
            screen.LookAt(place);
            yield return screen.Settle(() => null);
            Time.timeScale = 0f;
            yield return null;
            yield return null;
            var pressed = new PressedPlaces(container.Resolve<GrassPress>());
            int before = pressed.Count();
            Assert.That(before, Is.GreaterThan(0), "precondition: the hero stands in the grass");

            // One tick only, so the screen shows it elsewhere: too far to walk there, so it is there at once.
            _game.Stand(hero, watched.Origin + watched.Entry);
            yield return _game.NextTick();
            yield return null;
            float paused = Time.time;
            float deadline = Time.realtimeSinceStartup + RiseSeconds;
            while (pressed.Count() >= before && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(pressed.Count(), Is.LessThan(before), "the grass has risen");
            Assert.That(Time.time, Is.EqualTo(paused), "precondition: the game stood still");
        }

        /// <summary>The middle of the watched map's first cell with tall grass all around it and nothing that blocks.</summary>
        private float2 PlaceInAMeadow()
        {
            var map = _game.PaintedMap();
            foreach (var cell in map.Decor.cellBounds.allPositionsWithin)
            {
                if (IsInside(cell))
                {
                    return new float2(cell.x + 0.5f, cell.y + 0.5f);
                }
            }

            Assert.Fail("a meadow on the map");
            return default;

            bool IsInside(Vector3Int middle)
            {
                foreach (var step in new BoundsInt(-AroundCells, -AroundCells, 0, 2 * AroundCells + 1, 2 * AroundCells + 1, 1).allPositionsWithin)
                {
                    if (map.Decor.GetTile(middle + step) is not MapTile { Clumps: { Length: > 0 } } || map.Walls.HasTile(middle + step))
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
