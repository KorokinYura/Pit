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
            _loot = new LootViews(_sim.World, _watched, _projection, new LootViewFactory(_rig.Scene, _rig.Config), _rig.Assets, _rig.Destroyer);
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
        public void Item_ShowsItsOwnIcon()
        {
            var bookPlace = new float2(8.5f, 6.5f);
            var tailPlace = new float2(12.5f, 9.5f);
            _sim.DropItem(Spellbook, 1, "field", bookPlace);
            _sim.DropItem(Tail, 1, "field", tailPlace);

            Draw();

            Assert.That(ActiveViews(), Has.Count.EqualTo(2));
            var book = IconAt(bookPlace);
            Assert.That(book.sprite, Is.SameAs(IconOf(Spellbook)));
            Assert.That(IconAt(tailPlace).sprite, Is.SameAs(IconOf(Tail)));
            Assert.That(book.color, Is.EqualTo(Color.white), "in its own colors, whatever its rarity");
            Assert.That(book.sortingLayerName, Is.EqualTo(_rig.Config.GroundLayer));
            Assert.That(book.sharedMaterial, Is.SameAs(_rig.Config.MarkMaterial), "seen in tall grass");
            AssertLootSize(book);
        }

        [Test]
        public void ItemWithoutIcon_ShowsPlaceholder()
        {
            var place = new float2(8.5f, 6.5f);
            _sim.DropItem("no_such_item", 1, "field", place);

            Draw();

            var icon = IconAt(place);
            Assert.That(icon.sprite, Is.SameAs(_rig.Config.LootSprite));
            Assert.That(icon.color, Is.EqualTo(Color.white));
            AssertLootSize(icon);
        }

        /// <summary>The placeholder is half as wide as an icon here, so a scale left from the item before would show.</summary>
        [Test]
        public void PooledView_TakesNewIcon()
        {
            var shared = _rig.Config.LootSprite;
            var narrow = Sprite.Create(shared.texture, shared.rect, new Vector2(0.5f, 0.5f), shared.pixelsPerUnit * 2f);
            try
            {
                _rig.Config.LootSprite = narrow;
                var place = new float2(8.5f, 6.5f);
                var first = _sim.DropItem("no_such_item", 1, "field", place);
                Draw();
                var pooled = ViewAt(place);

                _sim.EntityManager.DestroyEntity(first);
                Draw();
                _sim.DropItem(Tail, 1, "field", place);
                Draw();

                Assert.That(ViewAt(place), Is.SameAs(pooled), "precondition: the pooled view");
                Assert.That(IconAt(place).sprite, Is.SameAs(IconOf(Tail)));
                AssertLootSize(IconAt(place));
            }
            finally
            {
                _rig.Config.LootSprite = shared;
                Object.DestroyImmediate(narrow);
            }
        }

        [Test]
        public void Icon_SortsAboveFloor()
        {
            var place = new float2(8.5f, 6.5f);
            _sim.DropItem(Tail, 1, "field", place);

            Draw();

            var icon = IconAt(place);
            Assert.That(_rig.Assets.TryGetLocation(new ContentId("field"), out var field), Is.True);
            var floor = field!.Map!.Ground.GetComponent<TilemapRenderer>();
            Assert.That(icon.sortingLayerID, Is.EqualTo(floor.sortingLayerID), "same layer: the order decides");
            Assert.That(icon.sortingOrder, Is.GreaterThan(floor.sortingOrder));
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
            Assert.That(IconAt(new float2(5.5f, 5.5f)).sprite, Is.SameAs(IconOf(Spellbook)));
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
            Assert.That(IconAt(place).sprite, Is.SameAs(IconOf(Spellbook)));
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
            var loot = new LootViews(sim.World, watched, new IsoProjection(rig.Scene), new LootViewFactory(rig.Scene, rig.Config), rig.Assets, rig.Destroyer);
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

        private SpriteRenderer IconAt(float2 localPosition)
        {
            return ViewAt(localPosition).GetComponentInChildren<SpriteRenderer>();
        }

        private Sprite IconOf(string itemKey)
        {
            var icon = _rig.Assets.ItemIcon(new ContentId(itemKey));
            Assert.That(icon, Is.Not.Null, $"{itemKey} has an icon");
            return icon!;
        }

        private void AssertLootSize(SpriteRenderer icon)
        {
            Assert.That(icon.bounds.size.x, Is.EqualTo(_rig.Config.LootSize * _rig.Scene.Grid.cellSize.x).Within(1e-4f));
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
