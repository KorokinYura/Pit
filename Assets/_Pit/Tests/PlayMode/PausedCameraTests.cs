using System;
using System.Collections;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Unity.Cinemachine;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>The camera in the game's own loop while the game is paused: it moves by real time.</summary>
    public sealed class PausedCameraTests
    {
        // The damping leaves a hundredth of the way after one second.
        private const float MoveSeconds = 5f;
        // Cells the camera is panned away: over what its damping would hide, still on the field.
        private const float AwayCells = 15f;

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
        public IEnumerator Paused_CameraMovesBackToTheHero()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var container = _game.Container;
            var camera = container.Resolve<CameraRig>();
            _game.SetDecisions(false);
            _restore = () =>
            {
                camera.Follow();
                _game.SetDecisions(true);
            };
            var watched = container.Resolve<WatchedLocation>();
            var scene = container.Resolve<PresentationScene>();
            var projection = container.Resolve<IsoProjection>();
            var hero = container.Resolve<Selection>().Selected;
            var grid = _game.NavGrid(_game.FindLocation(watched.Index));
            Assert.That(grid.TryFindWalkableCellNear(watched.Size / 2, out var middle), Is.True);
            var before = _game.World.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy;
            _restore += () => _game.Stand(hero, before);
            _game.Stand(hero, grid.ToWorld(middle));
            yield return _game.NextTick();
            var screen = new MapScreen(scene, container.Resolve<PresentationConfig>(), projection, camera);
            screen.LookAt((float2)middle + new float2(AwayCells, -AwayCells));
            yield return screen.Settle(() => null);
            Time.timeScale = 0f;
            yield return null;
            yield return null;
            float away = OffHero();
            Assert.That(away, Is.GreaterThan(1f), "precondition: the camera is not over the hero");
            float paused = Time.time;
            Assert.That(Time.deltaTime, Is.Zero, "precondition: paused");

            camera.Follow();
            float deadline = Time.realtimeSinceStartup + MoveSeconds;
            while (OffHero() > 0.05f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(OffHero(), Is.LessThan(0.05f), $"over the hero again, from {away} away");
            Assert.That(Time.time, Is.EqualTo(paused), "precondition: the game stood still");
            Assert.That(scene.CameraSeconds, Is.EqualTo(Time.unscaledDeltaTime).And.GreaterThan(0f), "the grass ahead is built for the same time");

            foreach (float speed in new[] { 1f, 8f })
            {
                Time.timeScale = speed;
                yield return null;
                yield return null;

                Assert.That(scene.Camera.GetComponent<CinemachineBrain>().IgnoreTimeScale, Is.False, $"at x{speed} the camera goes with the game");
                Assert.That(scene.CameraSeconds, Is.EqualTo(Time.deltaTime).And.GreaterThan(0f));
            }

            float OffHero()
            {
                Assert.That(container.Resolve<UnitViews>().TryGetViewPosition(hero, out var view), Is.True, "precondition: the hero is drawn");
                return Vector2.Distance(scene.Camera.transform.position, scene.ViewRoot.TransformPoint(view));
            }
        }
    }
}
