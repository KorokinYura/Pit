using System.Collections;
using NUnit.Framework;
using Pit.Sim.Core;
using Unity.Entities;
using Unity.Scenes;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The real game, its save loaded and running: the Simulation subscene unloaded and streamed in again (as the editor
    /// does when it re-imports the subscene after entering play mode) leaves the clock, the random state and the id counter
    /// as they were, and the simulation goes on from them. Play mode lasts the whole run: the subscene is back and the
    /// simulation running when it ends.
    /// </summary>
    public sealed class SubsceneRestreamTests
    {
        private const float StreamSeconds = 10f;

        private readonly GameScenes _game = new GameScenes();
        private FixedStepSimulationSystemGroup? _fixedStep;

        private World? _world;
        private Entity _scene;

        /// <summary>
        /// Gives back what the test changed, also after a failure midway: the subscene streamed in again if it is out,
        /// then the simulation running.
        /// </summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_world != null && _scene != Entity.Null)
            {
                using var config = _world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
                if (config.IsEmpty)
                {
                    SceneSystem.LoadSceneAsync(_world.Unmanaged, _scene);
                    yield return WaitUntil(() => !config.IsEmpty, "the subscene was streamed in again");
                }
            }

            _world = null;
            _scene = Entity.Null;
            if (_fixedStep != null)
            {
                _fixedStep.Enabled = true;
                _fixedStep = null;
            }
        }

        [UnityTest]
        public IEnumerator Restream_KeepsClockRandomAndIds()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var world = _game.World;
            var entityManager = world.EntityManager;
            using var config = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            using var clocks = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            using var randoms = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimRandom>());
            using var ids = entityManager.CreateEntityQuery(ComponentType.ReadOnly<PersistentIdAllocator>());

            // The simulation stands while the subscene is out and back, so the three are compared exactly.
            _fixedStep = world.GetExistingSystemManaged<FixedStepSimulationSystemGroup>();
            _fixedStep.Enabled = false;
            uint tick = clocks.GetSingleton<SimClock>().Tick;
            uint randomState = randoms.GetSingleton<SimRandom>().Value.state;
            ulong nextId = ids.GetSingleton<PersistentIdAllocator>().NextValue;
            Assert.That(tick, Is.GreaterThan(0u), "the game has run");

            var subScene = Object.FindAnyObjectByType<SubScene>();
            Assert.That(subScene, Is.Not.Null, "the Simulation subscene is in the main scene");
            _world = world;
            _scene = SceneSystem.GetSceneEntity(world.Unmanaged, subScene.SceneGUID);
            SceneSystem.UnloadScene(world.Unmanaged, _scene);
            yield return WaitUntil(() => config.IsEmpty, "the subscene was unloaded");
            SceneSystem.LoadSceneAsync(world.Unmanaged, _scene);
            yield return WaitUntil(() => !config.IsEmpty, "the subscene was streamed in again");

            Assert.That(clocks.GetSingleton<SimClock>().Tick, Is.EqualTo(tick), "the clock");
            Assert.That(randoms.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomState), "the random state");
            Assert.That(ids.GetSingleton<PersistentIdAllocator>().NextValue, Is.EqualTo(nextId), "the id counter");

            _fixedStep.Enabled = true;
            yield return WaitUntil(() => clocks.CalculateEntityCount() != 1 || clocks.GetSingleton<SimClock>().Tick > tick, "the simulation ran on");

            Assert.That(clocks.CalculateEntityCount(), Is.EqualTo(1), "one clock after the simulation ran on");
            Assert.That(clocks.GetSingleton<SimClock>().Tick, Is.GreaterThan(tick), "the clock goes on from where it was");
        }

        private IEnumerator WaitUntil(System.Func<bool> isDone, string what)
        {
            float deadline = Time.realtimeSinceStartup + StreamSeconds;
            while (!isDone() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isDone(), Is.True, $"{what} within {StreamSeconds} s");
        }
    }
}
