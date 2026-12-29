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
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The outpost opens in the real game (Plan 08 M2): a group sent there stands on its painted map, among its people, by its dummy,
    /// and goes down into the rat cellar through the ruins' door and back up.
    /// Run it through tools/run-editmode-tests.ps1 -Platform PlayMode, as the other PlayMode tests; the tear-down recalls the group.
    /// </summary>
    public sealed class OutpostTests
    {
        private const string OutpostKey = "outpost";
        private const string CellarKey = "cellar";
        /// <summary>In cells, a walk to the passage's place.</summary>
        private const float WalkDistance = 3f;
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

            yield return EnterOutpost();
            var watched = _game.Container.Resolve<WatchedLocation>();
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

        /// <summary>Each way the map is drawn anew, with the group on it and the arrow over the way back.</summary>
        [UnityTest]
        public IEnumerator Door_LeadsToTheCellar_AndBack()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return EnterOutpost();
            yield return GoThroughTo(CellarKey);
            yield return GoThroughTo(OutpostKey);

            LogAssert.NoUnexpectedReceived();
        }

        private IEnumerator EnterOutpost()
        {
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
        }

        /// <summary>One of the group walks up to the open passage, by hand, and all of it is on the other side.</summary>
        private IEnumerator GoThroughTo(string target)
        {
            var watched = _game.Container.Resolve<WatchedLocation>();
            var sender = _game.Container.Resolve<ISimCommandSender>();
            var marks = _game.Container.Resolve<PassageMarks>();
            var entityManager = _game.World.EntityManager;
            var id = new ContentId(target);
            var hero = _game.Living(watched.Index).First(entityManager.HasComponent<Character>);
            sender.SetControlMode(hero, ControlMode.Manual);
            yield return _game.NextTick();

            var passage = marks.Visible.Single(mark => mark.Target == id);
            var place = watched.Origin + passage.LocalPosition;
            _game.Stand(hero, place + WalkableStep(watched.Index, place));
            yield return _game.NextTick();
            sender.OrderApproach(hero, passage.Entity);
            yield return WaitUntil(() => watched.IsLocation && watched.Id == id, $"the group is in {target}");
            yield return _game.FadeEnd();
            yield return _game.NextTick();
            yield return null;

            Assert.That(_game.Container.Resolve<MapView>().Instance != null, Is.True, $"{target} is drawn");
            foreach (var member in _game.Living(watched.Index).Where(entityManager.HasComponent<Character>))
            {
                Assert.That(_game.Container.Resolve<UnitViews>().TryGetView(member, out _), Is.True, $"its people are drawn in {target}");
            }

            Assert.That(entityManager.GetSharedComponent<LocationId>(hero).Index, Is.EqualTo(watched.Index));
        }

        /// <summary>From the place to open ground some cells away along one of the axes.</summary>
        private float2 WalkableStep(int location, float2 place)
        {
            var grid = _game.NavGrid(_game.FindLocation(location));
            return new[] { new float2(1f, 0f), new float2(-1f, 0f), new float2(0f, 1f), new float2(0f, -1f) }
                .Select(side => side * WalkDistance)
                .First(step => Enumerable.Range(1, 6).All(part => grid.IsWalkable(grid.ToCell(place + (step * part / 6f)))));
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
