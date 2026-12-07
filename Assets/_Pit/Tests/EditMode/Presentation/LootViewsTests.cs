using NUnit.Framework;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Sim.Loot;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Presentation
{
    public sealed class LootViewsTests
    {
        private const string Tail = "rat_tail";
        private const string Spellbook = "rare_spellbook";

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private IsoProjection _projection = null!;
        private LootViews _loot = null!;
        private Entity _hero;
        private Entity _group;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _watched = new WatchedLocation(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _loot = new LootViews(_sim.World, _watched, _projection, new LootViewFactory(_rig.Scene, _rig.Config), _rig.Config, _rig.Destroyer);
            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _sim.Tick();
        }

        [TearDown]
        public void DisposeWorld()
        {
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void GroundItems_ShownTintedByRarity()
        {
            var rarePlace = new float2(8.5f, 6.5f);
            var commonPlace = new float2(12.5f, 9.5f);
            _sim.DropItem(Spellbook, 1, "field", rarePlace);
            _sim.DropItem(Tail, 1, "field", commonPlace);

            Draw();

            Assert.That(ActiveViews(), Has.Count.EqualTo(2));
            var rare = ViewAt(rarePlace);
            var common = ViewAt(commonPlace);
            Assert.That(rare.GetComponentInChildren<SpriteRenderer>().color, Is.EqualTo(_rig.Config.RarityColors[2]));
            Assert.That(common.GetComponentInChildren<SpriteRenderer>().color, Is.EqualTo(_rig.Config.RarityColors[0]));
            var icon = rare.GetComponentInChildren<SpriteRenderer>();
            Assert.That(icon.sortingLayerName, Is.EqualTo(_rig.Config.GroundLayer));
            Assert.That(icon.bounds.size.x, Is.EqualTo(_rig.Config.LootSize * _rig.Scene.Grid.cellSize.x).Within(1e-4f));
        }

        [Test]
        public void Icon_SortsAboveFloor()
        {
            var place = new float2(8.5f, 6.5f);
            _sim.DropItem(Tail, 1, "field", place);

            Draw();

            var icon = ViewAt(place).GetComponentInChildren<SpriteRenderer>();
            Assert.That(_rig.Assets.TryGetLocation(new ContentId("field"), out var field), Is.True);
            var floor = field!.Map!.Ground.GetComponent<TilemapRenderer>();
            Assert.That(icon.sortingLayerID, Is.EqualTo(floor.sortingLayerID), "same layer: the order decides");
            Assert.That(icon.sortingOrder, Is.GreaterThan(floor.sortingOrder));
        }

        [Test]
        public void ItemMissingFromContent_TakesFirstColor()
        {
            var place = new float2(8.5f, 6.5f);
            _sim.DropItem("no_such_item", 1, "field", place);

            Draw();

            Assert.That(ViewAt(place).GetComponentInChildren<SpriteRenderer>().color, Is.EqualTo(_rig.Config.RarityColors[0]));
        }

        [Test]
        public void StillThere_SameViewNextFrame()
        {
            var place = new float2(8.5f, 6.5f);
            _sim.DropItem(Tail, 1, "field", place);
            Draw();
            var view = ViewAt(place);

            Draw();

            Assert.That(ActiveViews(), Is.EqualTo(new[] { view }));
        }

        [Test]
        public void PickedUp_ViewReleased()
        {
            var tail = _sim.DropItem(Tail, 1, "field", _sim.LocalPosition(_hero));
            Draw();
            Assert.That(ActiveViews(), Has.Count.EqualTo(1), "precondition: one loot view");

            for (int i = 0; i < 20 && _sim.EntityManager.Exists(tail); i++)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.Exists(tail), Is.False, "the hero picked the tail up");
            Draw();

            Assert.That(ActiveViews(), Is.Empty);
        }

        [Test]
        public void Despawned_ViewReleased()
        {
            var tail = _sim.DropItem(Tail, 1, "field", new float2(18.5f, 18.5f));
            Draw();
            Assert.That(ActiveViews(), Has.Count.EqualTo(1), "precondition: one loot view");

            uint despawnTick = _sim.EntityManager.GetComponentData<GroundItem>(tail).DespawnTick;
            while (_sim.CurrentTick <= despawnTick)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.Exists(tail), Is.False, "the item despawned");
            Draw();

            Assert.That(ActiveViews(), Is.Empty);
        }

        [Test]
        public void OtherLocationLoot_NotShown()
        {
            _sim.DropItem(Tail, 1, "cellar", new float2(5.5f, 5.5f));

            Draw();

            Assert.That(ActiveViews(), Is.Empty);
        }

        // An item belongs to one location for good, so unlike a unit it can't be in both the old and the new one: the
        // early release (before the query) can't be observed here. EntityViewSet keeps it for units, which can.
        [Test]
        public void WatchedLocationChanged_ReleasesViewsOfTheOldOne()
        {
            _sim.DropItem(Tail, 1, "field", new float2(8.5f, 6.5f));
            Draw();
            Assert.That(ActiveViews(), Has.Count.EqualTo(1), "precondition: one loot view");
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            _sim.DropItem(Spellbook, 1, "cellar", new float2(5.5f, 5.5f));

            _sim.Observe(otherGroup);
            _sim.Tick();
            Draw();

            Assert.That(ActiveViews(), Has.Count.EqualTo(1), "precondition: one loot view");
            Assert.That(ViewAt(new float2(5.5f, 5.5f)).GetComponentInChildren<SpriteRenderer>().color, Is.EqualTo(_rig.Config.RarityColors[2]));
        }

        [Test]
        public void HubView_DrawsNoLoot()
        {
            _sim.DropItem(Tail, 1, "field", new float2(8.5f, 6.5f));
            Draw();
            Assert.That(ActiveViews(), Has.Count.EqualTo(1), "precondition: one loot view");

            _sim.Observe(Entity.Null);
            Draw();

            Assert.That(ActiveViews(), Is.Empty);
        }

        [Test]
        public void HubViewAndBack_LootShownAgain()
        {
            var place = new float2(8.5f, 6.5f);
            _sim.DropItem(Tail, 1, "field", place);
            Draw();
            _sim.Observe(Entity.Null);
            Draw();
            Assert.That(ActiveViews(), Is.Empty, "precondition: the hub view draws no loot");

            _sim.Observe(_group);
            Draw();

            Assert.That(ActiveViews(), Is.EqualTo(new[] { ViewAt(place) }));
        }

        [Test]
        public void LootDroppedAfterAnUnchangedFrame_Shown()
        {
            _sim.DropItem(Tail, 1, "field", new float2(8.5f, 6.5f));
            Draw();
            Draw();

            var place = new float2(12.5f, 9.5f);
            _sim.DropItem(Spellbook, 1, "field", place);
            Draw();

            Assert.That(ActiveViews(), Has.Count.EqualTo(2));
            Assert.That(ViewAt(place).GetComponentInChildren<SpriteRenderer>().color, Is.EqualTo(_rig.Config.RarityColors[2]));
        }

        // Outside play mode (as here, and as when Unity has just left it) Object.Destroy logs an error.
        [Test]
        public void Dispose_DestroysDrawnAndPooledViewsWithoutErrors()
        {
            var tail = _sim.DropItem(Tail, 1, "field", new float2(8.5f, 6.5f));
            _sim.DropItem(Spellbook, 1, "field", new float2(12.5f, 9.5f));
            Draw();
            _sim.EntityManager.DestroyEntity(tail);
            Draw();
            Assert.That(ActiveViews(), Has.Count.EqualTo(1), "precondition: one view drawn");
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(2), "precondition: one view in the pool");

            _loot.Dispose();

            LogAssert.NoUnexpectedReceived();
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(0));
        }

        [Test]
        public void ViewSync_DoesNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withViews: true), Is.EqualTo(RunWatchedField(withViews: false)));
        }

        /// <summary>A warrior on autobattle in the watched field for 600 ticks, with an item on the ground; the state hash at the end.</summary>
        private ulong RunWatchedField(bool withViews)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            var watched = new WatchedLocation(sim.World);
            var loot = new LootViews(sim.World, watched, new IsoProjection(rig.Scene), new LootViewFactory(rig.Scene, rig.Config), rig.Config, rig.Destroyer);
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.DropItem(Spellbook, 1, "field", new float2(15.5f, 15.5f));
            for (int tick = 0; tick < 600; tick++)
            {
                sim.Tick();
                if (withViews)
                {
                    watched.Refresh();
                    loot.Sync();
                }
            }

            return new SimStateHasher().Hash(sim);
        }

        private void Draw()
        {
            _watched.Refresh();
            _loot.Sync();
        }

        private System.Collections.Generic.List<GameObject> ActiveViews()
        {
            var views = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                if (child.gameObject.activeSelf)
                {
                    views.Add(child.gameObject);
                }
            }

            return views;
        }

        /// <summary>The active view standing where a local position projects to.</summary>
        private GameObject ViewAt(float2 localPosition)
        {
            var expected = _projection.ToView(localPosition);
            foreach (var view in ActiveViews())
            {
                if (Vector3.Distance(view.transform.localPosition, expected) < 1e-3f)
                {
                    return view;
                }
            }

            throw new AssertionException($"No active view at {expected} (local {localPosition}).");
        }
    }
}
