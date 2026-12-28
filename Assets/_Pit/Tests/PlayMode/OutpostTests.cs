using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The outpost opens in the real game (Plan 08 M2): a group sent there stands on its painted map, among its people, by its dummy.
    /// Run it through tools/run-editmode-tests.ps1 -Platform PlayMode, as the other PlayMode tests; the tear-down recalls the group.
    /// </summary>
    public sealed class OutpostTests
    {
        private const string OutpostKey = "outpost";
        private const float WaitSeconds = 30f;
        private const float PlaySeconds = 3f;

        private readonly GameScenes _game = new GameScenes();
        private Entity _group;
        private float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _group = Entity.Null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_group != Entity.Null)
            {
                var watched = _game.Container.Resolve<WatchedLocation>();
                _game.Container.Resolve<ISimCommandSender>().RecallGroup(_group);
                yield return WaitUntil(() => watched.IsHub, "the group is recalled");
            }

            Time.timeScale = _timeScale;
        }

        [UnityTest]
        public IEnumerator Outpost_Opens_ItsPeopleStandInIt()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var watched = _game.Container.Resolve<WatchedLocation>();
            var sender = _game.Container.Resolve<ISimCommandSender>();
            var outpost = new ContentId(OutpostKey);
            Time.timeScale = 1f;
            _group = watched.Group;
            sender.RecallGroup(_group);
            yield return WaitUntil(() => watched.IsHub, "the group is recalled");
            sender.SendGroup(_group, outpost);
            yield return WaitUntil(() => watched.IsLocation && watched.Id == outpost, "the group is in the outpost");
            yield return _game.FadeEnd();

            var entityManager = _game.World.EntityManager;
            var dummy = Entity.Null;
            yield return WaitUntil(() => (dummy = _game.Living(watched.Index).FirstOrDefault(entityManager.HasComponent<Dummy>)) != Entity.Null, "the dummy stands");
            yield return _game.NextTick();
            yield return null;

            var map = _game.Container.Resolve<MapView>().Instance;
            Assert.That(map != null && map.Ground.GetUsedTilesCount() > 0, Is.True, "its painted map is drawn");
            using var npcs = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Npc>(), ComponentType.ReadOnly<LocationId>());
            npcs.SetSharedComponentFilter(new LocationId { Index = watched.Index });
            Assert.That(npcs.CalculateEntityCount(), Is.Positive);
            Assert.That(_game.Container.Resolve<NpcViews>().Visible.Count, Is.EqualTo(npcs.CalculateEntityCount()), "every one of its people is drawn");
            Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(dummy, out _), Is.True, "and the dummy");

            entityManager.AddComponentData(entityManager.CreateEntity(), new DamageRequest { Target = dummy, Amount = 100_000 * StatRules.Point });
            float end = Time.time + PlaySeconds;
            while (Time.time < end)
            {
                yield return null;
            }

            Assert.That(entityManager.Exists(dummy) && _game.Container.Resolve<UnitViews>().TryGetView(dummy, out _), Is.True, "no hit fells it");
            LogAssert.NoUnexpectedReceived();
        }

        private IEnumerator WaitUntil(Func<bool> isDone, string what)
        {
            float deadline = Time.realtimeSinceStartup + WaitSeconds;
            while (!isDone() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(isDone(), Is.True, what);
        }
    }
}
