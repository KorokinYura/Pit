using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.Presentation
{
    public sealed class UnitViewsTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private Frame _frame = null!;
        private Entity _hero;
        private Entity _group;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new Frame(_sim, _rig);
            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void WatchedUnits_GetViewsAtTheirPositions()
        {
            var rat = TickUntilEnemyIn("field");

            DrawAtAlpha(1f);

            var units = UnitsIn("field");
            Assert.That(units, Has.Member(_hero).And.Member(rat));
            Assert.That(VisibleEntities(), Is.EquivalentTo(units));
            Assert.That(ActiveViewCount(), Is.EqualTo(units.Count));
            foreach (var unit in units)
            {
                AssertViewAt(unit, _sim.LocalPosition(unit));
            }

            var hero = FindVisible(_hero);
            Assert.That(hero.IsCharacter, Is.True);
            Assert.That(hero.Team, Is.EqualTo(TeamKind.Players));
            Assert.That(hero.Radius, Is.EqualTo(_sim.EntityManager.GetComponentData<BodyRadius>(_hero).Value));
            Assert.That(math.distance(hero.LocalPosition, _sim.LocalPosition(_hero)), Is.LessThan(1e-5f));
            Assert.That(FindVisible(rat).IsCharacter, Is.False);
            Assert.That(FindVisible(rat).Team, Is.EqualTo(TeamKind.Enemies));
        }

        [Test]
        public void Views_InterpolateBetweenTicks()
        {
            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var before = _sim.LocalPosition(_hero);

            _sim.Tick();
            var after = _sim.LocalPosition(_hero);
            Assert.That(math.distance(before, after), Is.GreaterThan(0.01f), "the hero moves in one tick");
            DrawAtAlpha(0.5f);

            AssertViewAt(_hero, math.lerp(before, after, 0.5f));
        }

        [Test]
        public void SeveralTicksInOneFrame_NoOvershoot()
        {
            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            var before = _sim.LocalPosition(_hero);

            _sim.Tick(3);
            var newest = _sim.LocalPosition(_hero);
            Assert.That(math.distance(before, newest), Is.GreaterThan(0.01f), "the hero moves");
            Assert.That(math.distance(before, newest), Is.LessThan(_rig.Config.SnapDistance), "a slide, not a snap");

            // Halfway through: between the last drawn tick and the newest one.
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + TickSeconds * 0.5f);
            AssertViewAt(_hero, math.lerp(before, newest, 0.5f));

            // A long frame: never past the newest position.
            _frame.Sync(_now + 10f);
            AssertViewAt(_hero, newest);
        }

        [Test]
        public void FarJump_Snaps()
        {
            DrawAtAlpha(1f);

            _sim.Teleport(_hero, _sim.LocalPosition(_hero) + new float2(10f, 0f));
            _sim.Tick();
            DrawAtAlpha(0f);

            AssertViewAt(_hero, _sim.LocalPosition(_hero));
        }

        [Test]
        public void HealthBar_ShowsHealthFraction()
        {
            int maxHp = _sim.EntityManager.GetComponentData<FinalStats>(_hero).Value.MaxHp;
            _sim.EntityManager.SetComponentData(_hero, new Health { Current = maxHp / 2 });

            DrawAtAlpha(1f);

            var view = ViewOf(_hero);
            var fill = view.transform.Find("HealthBar/Fill");
            Assert.That(fill.localScale.x, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(view.transform.Find("Body").GetComponent<SpriteRenderer>().color, Is.EqualTo(_rig.Config.CharacterColor));
        }

        [Test]
        public void HealthBar_EmptyWhenMaxHpIsZero()
        {
            var stats = _sim.EntityManager.GetComponentData<FinalStats>(_hero);
            stats.Value.MaxHp = 0;
            _sim.EntityManager.SetComponentData(_hero, stats);

            DrawAtAlpha(1f);

            Assert.That(ViewOf(_hero).transform.Find("HealthBar/Fill").localScale.x, Is.EqualTo(0f));
        }

        [Test]
        public void ViewSize_ComesFromBodyRadius()
        {
            var rat = TickUntilEnemyIn("field");

            DrawAtAlpha(1f);

            // The footprint's widest points on screen lie along the ground direction that points screen-right.
            float radius = _sim.EntityManager.GetComponentData<BodyRadius>(rat).Value;
            var screenRight = _frame.Projection.ToLocalDirection(Vector2.right);
            float footprintWidth = _frame.Projection.ToView(screenRight * radius).x - _frame.Projection.ToView(-screenRight * radius).x;
            var body = ViewOf(rat).transform.Find("Body").GetComponent<SpriteRenderer>();
            Assert.That(body.bounds.size.x, Is.EqualTo(footprintWidth).Within(1e-4f));
            Assert.That(footprintWidth, Is.EqualTo(radius * math.SQRT2).Within(1e-4f), "a ground diameter is √2/2 as wide on screen on the rig's 2:1 grid");
            Assert.That(body.color, Is.EqualTo(_rig.Config.EnemyColor));
            Assert.That(body.sortingLayerName, Is.EqualTo(_rig.Config.UnitLayer));

            var bar = ViewOf(rat).transform.Find("HealthBar");
            var back = bar.Find("Back").GetComponent<SpriteRenderer>();
            Assert.That(back.bounds.size.x, Is.EqualTo(_rig.Config.HealthBarSize.x).Within(1e-4f));
            Assert.That(back.bounds.size.y, Is.EqualTo(_rig.Config.HealthBarSize.y).Within(1e-4f));
            Assert.That(back.bounds.min.y - body.bounds.max.y, Is.EqualTo(_rig.Config.HealthBarOffset).Within(1e-4f));
            Assert.That(back.bounds.center.x, Is.EqualTo(body.bounds.center.x).Within(1e-4f));
            Assert.That(back.sortingLayerName, Is.EqualTo(_rig.Config.OverlayLayer));
        }

        [Test]
        public void PooledView_RestyledForItsNewUnit()
        {
            DrawHeroAndPooledRat();
            int viewCount = _rig.Scene.ViewRoot.childCount;
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            const float radius = 0.45f;
            _sim.EntityManager.SetComponentData(other, new BodyRadius { Value = radius });

            DrawAtAlpha(1f);

            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(viewCount), "the newcomer took the rat's pooled view");
            var body = ViewOf(other).transform.Find("Body").GetComponent<SpriteRenderer>();
            Assert.That(body.color, Is.EqualTo(_rig.Config.CharacterColor));
            Assert.That(body.bounds.size.x, Is.EqualTo(radius * math.SQRT2).Within(1e-4f), "a ground diameter is √2/2 as wide on screen on the rig's 2:1 grid");
        }

        [Test]
        public void DeadEnemy_ViewReleased()
        {
            var rat = TickUntilEnemyIn("field");
            DrawAtAlpha(1f);
            var ratView = ViewOf(rat);

            RequestDamage(rat, 1000);
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(ratView.activeSelf, Is.False, "back in the pool");
            Assert.That(ratView.transform.parent, Is.EqualTo(_rig.Scene.ViewRoot));
            Assert.That(VisibleEntities(), Has.No.Member(rat));
            Assert.That(_frame.Units.TryGetViewPosition(rat, out _), Is.False);
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
        }

        [Test]
        public void DeadUnitInAChunkOfLivingOnes_NotDrawn()
        {
            // Without death outcomes the dead rat stays in its chunk, next to the living rats, with Dead enabled.
            _sim.DisableSystem<EnemyDeathSystem>();
            var doomed = _sim.SpawnEnemy("rat", "field", new float2(1.5f, 6.5f));
            var first = _sim.SpawnEnemy("rat", "field", new float2(1.5f, 15.5f));
            var second = _sim.SpawnEnemy("rat", "field", new float2(3.5f, 15.5f));
            Assert.That(_sim.EntityManager.GetChunk(doomed), Is.EqualTo(_sim.EntityManager.GetChunk(first)).And.EqualTo(_sim.EntityManager.GetChunk(second)), "precondition: the rats share one chunk");
            DrawAtAlpha(1f);
            var doomedView = ViewOf(doomed);

            RequestDamage(doomed, 1000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.Exists(doomed) && _sim.EntityManager.IsComponentEnabled<Dead>(doomed), Is.True, "precondition: the rat is dead and still exists");
            DrawAtAlpha(1f);

            Assert.That(doomedView.activeSelf, Is.False, "back in the pool");
            Assert.That(_frame.Units.TryGetViewPosition(doomed, out _), Is.False);
            Assert.That(VisibleEntities(), Has.No.Member(doomed).And.Member(first).And.Member(second).And.Member(_hero));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
        }

        // Outside play mode (as here, and as when Unity has just left it) Object.Destroy logs an error.
        [Test]
        public void Dispose_DestroysDrawnAndPooledViewsWithoutErrors()
        {
            DrawHeroAndPooledRat();

            _frame.Units.Dispose();

            LogAssert.NoUnexpectedReceived();
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(0));
        }

        [Test]
        public void Dispose_AfterTheSceneIsGone_LogsNothing()
        {
            DrawHeroAndPooledRat();
            // Leaving play mode destroys the scene, with every view under the view root, before the views are disposed.
            Object.DestroyImmediate(_rig.Scene.ViewRoot.gameObject);

            _frame.Units.Dispose();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ReusedEntityIndex_FreshViewNoSlide()
        {
            var rat = TickUntilEnemyIn("field");
            DrawAtAlpha(1f);

            Assert.That(math.distance(_sim.LocalPosition(rat), new float2(3.5f, 15.5f)), Is.GreaterThan(0.1f), "the newcomer stands elsewhere");
            _sim.EntityManager.DestroyEntity(rat);
            var newcomer = CreateUnitAtIndex(rat.Index, "field", new float2(3.5f, 15.5f));
            Assert.That(newcomer.Index, Is.EqualTo(rat.Index));
            Assert.That(newcomer.Version, Is.Not.EqualTo(rat.Version));
            DrawAtAlpha(0f);

            Assert.That(_frame.Units.TryGetViewPosition(rat, out _), Is.False);
            AssertViewAt(newcomer, new float2(3.5f, 15.5f));
            Assert.That(VisibleEntities(), Has.Member(newcomer).And.No.Member(rat));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
        }

        [Test]
        public void SwitchWatchedGroup_ReleasesOldViewsAndRedrawsMap()
        {
            TickUntilEnemyIn("field");
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            TickUntilEnemyIn("cellar");
            DrawAtAlpha(1f);
            Assert.That(VisibleEntities(), Has.Member(_hero), "precondition: the hero is drawn");

            _sim.Observe(otherGroup);
            _sim.Tick();
            DrawAtAlpha(1f);

            var cellarUnits = UnitsIn("cellar");
            Assert.That(cellarUnits, Has.Member(other));
            Assert.That(VisibleEntities(), Is.EquivalentTo(cellarUnits));
            Assert.That(ActiveViewCount(), Is.EqualTo(cellarUnits.Count));
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out _), Is.False);
            foreach (var unit in cellarUnits)
            {
                AssertViewAt(unit, _sim.LocalPosition(unit));
            }

            // The cellar is 12×12: its far corner is drawn, nothing of the 20×20 field beyond it is left.
            var floor = _rig.Scene.FloorTilemap;
            Assert.That(floor.HasTile(new Vector3Int(11, 11, 0)), Is.True);
            Assert.That(floor.HasTile(new Vector3Int(12, 0, 0)), Is.False);
            Assert.That(floor.HasTile(new Vector3Int(19, 19, 0)), Is.False);
        }

        [Test]
        public void SameUnitInAnotherLocationWithinOneFrame_FreshView()
        {
            // One tile from the cellar's entry: close enough to slide if the old view were kept.
            _sim.Teleport(_hero, new float2(2.5f, 1.5f));
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(math.distance(_sim.LocalPosition(_hero), new float2(2.5f, 1.5f)), Is.LessThan(0.01f), "precondition: the hero is at the cellar entry");

            // Recalled and sent to the cellar between two frames: presentation never sees the hub.
            _sim.Recall(_group);
            _sim.SendGroup(_group, "cellar");
            _sim.Tick();
            var cellarPosition = _sim.LocalPosition(_hero);
            Assert.That(math.distance(cellarPosition, new float2(2.5f, 1.5f)), Is.InRange(0.1f, _rig.Config.SnapDistance), "a slide if the view were kept");
            DrawAtAlpha(0f);

            Assert.That(_sim.EntityManager.GetSharedComponent<LocationId>(_hero).Index, Is.EqualTo(LocationIndex("cellar")));
            AssertViewAt(_hero, cellarPosition);
            Assert.That(VisibleEntities(), Is.EquivalentTo(UnitsIn("cellar")));
            Assert.That(ActiveViewCount(), Is.EqualTo(_frame.Units.Visible.Count));
        }

        [Test]
        public void WatchedGroupRecalled_ClearsViewsAndMap()
        {
            TickUntilEnemyIn("field");
            DrawAtAlpha(1f);
            Assert.That(ActiveViewCount(), Is.GreaterThan(0), "precondition: views are active");

            _sim.Recall(_group);
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(ActiveViewCount(), Is.EqualTo(0));
            Assert.That(_frame.Units.Visible, Is.Empty);
            Assert.That(_rig.Scene.FloorTilemap.GetUsedTilesCount(), Is.EqualTo(0));
            Assert.That(_rig.Scene.WallTilemap.GetUsedTilesCount(), Is.EqualTo(0));
        }

        [Test]
        public void WatchedGroupWipedOut_ClearsViews()
        {
            TickUntilEnemyIn("field");
            DrawAtAlpha(1f);

            RequestDamage(_hero, 100000);
            for (int i = 0; i < 10 && _sim.EntityManager.HasComponent<LocalTransform>(_hero); i++)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.HasComponent<LocalTransform>(_hero), Is.False, "the hero died and is back in the hub");
            Assert.DoesNotThrow(() => DrawAtAlpha(1f));

            Assert.That(ActiveViewCount(), Is.EqualTo(0));
            Assert.That(_frame.Units.Visible, Is.Empty);
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out _), Is.False);
        }

        [Test]
        public void HubView_DrawsNoUnits()
        {
            TickUntilEnemyIn("field");
            DrawAtAlpha(1f);

            _sim.Observe(Entity.Null);
            DrawAtAlpha(1f);

            Assert.That(ActiveViewCount(), Is.EqualTo(0));
            Assert.That(_frame.Units.Visible, Is.Empty);
        }

        [Test]
        public void ViewSync_DoesNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withViews: true), Is.EqualTo(RunWatchedField(withViews: false)));
        }

        /// <summary>A warrior on autobattle in the watched field for 600 ticks; the state hash at the end.</summary>
        private ulong RunWatchedField(bool withViews)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            var frame = new Frame(sim, rig);
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            for (int tick = 0; tick < 600; tick++)
            {
                sim.Tick();
                if (withViews)
                {
                    frame.Observe(tick * TickSeconds);
                    frame.Sync(tick * TickSeconds + TickSeconds * 0.5f);
                }
            }

            if (withViews)
            {
                Assert.That(frame.Units.Visible.Count, Is.GreaterThan(0), "the views drew something");
            }

            return new SimStateHasher().Hash(sim);
        }

        /// <summary>A frame at a fixed alpha of the newest tick: refresh, map, clock, then the unit views.</summary>
        private void DrawAtAlpha(float alpha)
        {
            _now += 1f;
            _frame.Observe(_now);
            _frame.Sync(_now + alpha * TickSeconds);
        }

        private Entity TickUntilEnemyIn(string locationKey)
        {
            for (int i = 0; i < 20; i++)
            {
                foreach (var unit in UnitsIn(locationKey))
                {
                    if (_sim.EntityManager.HasComponent<EnemyUnit>(unit))
                    {
                        return unit;
                    }
                }

                _sim.Tick();
            }

            throw new AssertionException($"No enemy appeared in {locationKey}.");
        }

        private int LocationIndex(string locationKey)
        {
            return _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(locationKey)).Index;
        }

        /// <summary>Living units (not Dead) in a location.</summary>
        private List<Entity> UnitsIn(string locationKey)
        {
            int index = LocationIndex(locationKey);
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<Team>(), ComponentType.ReadOnly<LocationId>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            var units = new List<Entity>();
            foreach (var entity in entities)
            {
                bool isDead = _sim.EntityManager.IsComponentEnabled<Dead>(entity);
                if (!isDead && _sim.EntityManager.GetSharedComponent<LocationId>(entity).Index == index)
                {
                    units.Add(entity);
                }
            }

            return units;
        }

        /// <summary>
        /// An enemy-like unit (the components the views read) on a freed entity index. The allocator doesn't hand a freed
        /// index out to the very next entity, so bare entities are created until it does; they hold no components and
        /// are left alone.
        /// </summary>
        private Entity CreateUnitAtIndex(int index, string locationKey, float2 localPosition)
        {
            var entityManager = _sim.EntityManager;
            for (int i = 0; i < 100000; i++)
            {
                var entity = entityManager.CreateEntity();
                if (entity.Index != index)
                {
                    continue;
                }

                var location = entityManager.GetComponentData<Location>(_sim.GetLocation(locationKey));
                entityManager.AddComponentData(entity, LocalTransform.FromPosition(new float3(location.Origin + localPosition, 0f)));
                entityManager.AddComponentData(entity, new Team { Value = TeamKind.Enemies });
                entityManager.AddComponentData(entity, new BodyRadius { Value = 0.3f });
                entityManager.AddComponentData(entity, new Health { Current = 10 });
                entityManager.AddComponentData(entity, new FinalStats { Value = new StatBlock { MaxHp = 10 } });
                entityManager.AddSharedComponent(entity, new LocationId { Index = location.Index });
                return entity;
            }

            Assert.Inconclusive($"Entity index {index} was not handed out again.");
            return Entity.Null;
        }

        private void RequestDamage(Entity target, int amount)
        {
            var request = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(request, new DamageRequest { Target = target, Amount = amount });
        }

        /// <summary>The hero's view drawn and a dead rat's view back in the pool.</summary>
        private void DrawHeroAndPooledRat()
        {
            var rat = TickUntilEnemyIn("field");
            DrawAtAlpha(1f);
            RequestDamage(rat, 1000);
            _sim.Tick();
            DrawAtAlpha(1f);
            Assert.That(VisibleEntities(), Has.Member(_hero), "precondition: the hero's view is drawn");
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.GreaterThan(ActiveViewCount()), "precondition: the rat's view is in the pool");
        }

        private List<Entity> VisibleEntities()
        {
            var entities = new List<Entity>();
            foreach (var unit in _frame.Units.Visible)
            {
                entities.Add(unit.Entity);
            }

            return entities;
        }

        private VisibleUnit FindVisible(Entity entity)
        {
            foreach (var unit in _frame.Units.Visible)
            {
                if (unit.Entity == entity)
                {
                    return unit;
                }
            }

            throw new AssertionException($"{entity} is not visible.");
        }

        private int ActiveViewCount()
        {
            int count = 0;
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                count += child.gameObject.activeSelf ? 1 : 0;
            }

            return count;
        }

        /// <summary>The active view object of a unit: the one standing where UnitViews says the unit's view is.</summary>
        private GameObject ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetViewPosition(unit, out var position), Is.True, $"{unit} has a view");
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf && child.localPosition == position)
                {
                    return child.gameObject;
                }
            }

            throw new AssertionException($"No active view object of {unit}.");
        }

        private void AssertViewAt(Entity unit, float2 localPosition)
        {
            Assert.That(_frame.Units.TryGetViewPosition(unit, out var position), Is.True, $"{unit} has a view");
            var expected = _frame.Projection.ToView(localPosition);
            Assert.That(Vector3.Distance(position, expected), Is.LessThan(1e-3f), $"{unit}: view at {position}, expected {expected}");
        }

        /// <summary>The presentation classes of one frame, in the loop's order.</summary>
        private sealed class Frame
        {
            private readonly WatchedLocation _watched;
            private readonly MapView _map;
            private readonly TickClock _clock;

            public Frame(SimTestWorld sim, PresentationRig rig)
            {
                _watched = new WatchedLocation(sim.World);
                _map = new MapView(sim.World, _watched, rig.Scene, rig.Config);
                _clock = new TickClock(sim.World);
                Projection = new IsoProjection(rig.Scene);
                Units = new UnitViews(sim.World, _watched, Projection, _clock, new UnitViewFactory(rig.Scene, rig.Config, Projection), rig.Config);
            }

            public IsoProjection Projection { get; }

            public UnitViews Units { get; }

            /// <summary>Everything before the unit views: watched location, map and clock.</summary>
            public void Observe(float now)
            {
                _watched.Refresh();
                _map.Sync();
                _clock.Observe(now);
            }

            public void Sync(float now)
            {
                Units.Sync(now);
            }
        }
    }
}
