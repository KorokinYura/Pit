using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The content singleton can be gone for a frame: in the editor, a SubScene whose baked artifact changed is unloaded
    /// and streamed in again during play, while the runtime entities (units, locations, groups) stay. Presentation and the
    /// Debug window freeze for that frame, keeping everything drawn and selected, and redraw from the content once it is
    /// back.
    /// </summary>
    public sealed class MissingContentTests
    {
        private DebugStage _stage = null!;
        private EntityQuery _content;
        private BlobAssetReference<ContentBlob> _replacement;
        private Entity _second;
        private LocationMap _drawnMap = null!;
        private int _drawnUnits;
        private int _drawnViews;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void CreateWorld()
        {
            _stage = new DebugStage();
            _stage.Start();
            _stage.Open();
            _content = Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            // A re-bake of the same content: a new content entity and blob.
            _replacement = new ContentBlobBuilder().Build(new TestContent().Create());

            // The player picked the second hero and panned away from it.
            var first = Sim.Hire("first", "warrior");
            _second = Sim.Hire("second", "warrior");
            var group = Sim.CreateGroup(first, _second);
            Sim.SendGroup(group, "field");
            Sim.Observe(group);
            Sim.DropItem("rat_tail", 1, "field", new float2(12.5f, 9.5f));
            Loop().LateTick();
            Assert.That(Selection().Selected, Is.EqualTo(first), "precondition: watching selects the first hero");
            Assert.That(Selection().TrySelect(_second), Is.True, "precondition: the second hero can be selected");
            Loop().LateTick();
            Camera().Pan(new Vector2(40f, 0f));
            TickTools();

            _drawnMap = Map().Instance!;
            _drawnUnits = _stage.Container.Resolve<UnitViews>().Visible.Count;
            _drawnViews = ActiveViews();
            Assert.That(_drawnMap != null, Is.True, "precondition: the field's map is drawn");
            Assert.That(_drawnUnits, Is.GreaterThan(1), "precondition: the heroes (and the field's enemies) are drawn");
            Assert.That(_drawnViews, Is.EqualTo(_drawnUnits + 1), "precondition: the units and the loot are drawn");
            Assert.That(Camera().IsFollowing, Is.False, "precondition: panned away");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _stage.Dispose();
            _replacement.Dispose();
        }

        [Test]
        public void ContentGone_EverythingStaysAsDrawn()
        {
            RemoveContent();
            // Drawing loot needs no content singleton: an item's icon comes from its asset.
            Sim.DropItem("rat_tail", 1, "field", new float2(14.5f, 9.5f));

            Assert.DoesNotThrow(() => Loop().LateTick());
            Assert.DoesNotThrow(TickTools);

            LogAssert.NoUnexpectedReceived();
            var watched = _stage.Container.Resolve<WatchedLocation>();
            Assert.That(watched.IsLocation, Is.True);
            Assert.That(watched.Changed, Is.False);
            Assert.That(Map().Instance, Is.SameAs(_drawnMap));
            Assert.That(_drawnMap != null, Is.True, "the drawn map is kept");
            Assert.That(_stage.Container.Resolve<UnitViews>().Visible, Has.Count.EqualTo(_drawnUnits));
            Assert.That(ActiveViews(), Is.EqualTo(_drawnViews + 1), "the loot dropped during the gap is drawn too");
            Assert.That(Selection().Selected, Is.EqualTo(_second));
            Assert.That(Camera().IsFollowing, Is.False);
        }

        [Test]
        public void ContentBack_RedrawsMapAndKeepsSelection()
        {
            RemoveContent();
            Loop().LateTick();
            TickTools();
            Sim.DropItem("rat_tail", 1, "field", new float2(14.5f, 9.5f));

            AddContent(_replacement);
            Loop().LateTick();

            Assert.That(_stage.Container.Resolve<WatchedLocation>().Changed, Is.True);
            AssertNewMap();
            Assert.That(_stage.Container.Resolve<UnitViews>().Visible, Has.Count.EqualTo(_drawnUnits));
            Assert.That(ActiveViews(), Is.EqualTo(_drawnViews + 1), "the loot dropped during the gap stays drawn");
            Assert.That(Selection().Selected, Is.EqualTo(_second));
            Assert.That(Camera().IsFollowing, Is.False);
        }

        [Test]
        public void ContentReplacedBetweenFrames_RedrawsMap()
        {
            // A re-bake inside one frame: the old content goes and the new one comes before the next presentation frame.
            RemoveContent();
            AddContent(_replacement);
            Loop().LateTick();

            Assert.That(_stage.Container.Resolve<WatchedLocation>().Changed, Is.True);
            AssertNewMap();
        }

        [Test]
        public void LocationChangedDuringGap_HubView()
        {
            var other = Sim.CreateGroup(Sim.Hire("other", "warrior"));
            Sim.SendGroup(other, "cellar");
            Sim.Observe(other);
            RemoveContent();

            Assert.DoesNotThrow(() => Loop().LateTick());
            Assert.DoesNotThrow(TickTools);

            LogAssert.NoUnexpectedReceived();
            var watched = _stage.Container.Resolve<WatchedLocation>();
            Assert.That(watched.IsLocation, Is.False, "the cellar's size can't be read without content");
            Assert.That(watched.Group, Is.EqualTo(other));
            Assert.That(Map().Instance == null, Is.True);
            Assert.That(_stage.Rig.Scene.MapRoot.childCount, Is.EqualTo(0));
            Assert.That(_stage.Container.Resolve<UnitViews>().Visible, Is.Empty);
            Assert.That(ActiveViews(), Is.EqualTo(0));
            Assert.That(Selection().Selected, Is.EqualTo(Entity.Null));
        }

        /// <summary>Destroys the content entity, as a SubScene unload does; the blob stays with the test world.</summary>
        private void RemoveContent()
        {
            Sim.EntityManager.DestroyEntity(_content.GetSingletonEntity());
        }

        private void AddContent(BlobAssetReference<ContentBlob> blob)
        {
            var entity = Sim.EntityManager.CreateEntity();
            Sim.EntityManager.AddComponentData(entity, new ContentDatabase { Blob = blob });
        }

        /// <summary>The field's map drawn again from its prefab (a re-bake follows a repaint): a new instance, the old one gone.</summary>
        private void AssertNewMap()
        {
            Assert.That(_drawnMap == null, Is.True, "the old map is destroyed");
            Assert.That(Map().Instance != null, Is.True);
            Assert.That(_stage.Rig.Scene.MapRoot.childCount, Is.EqualTo(1));
        }

        private MapView Map()
        {
            return _stage.Container.Resolve<MapView>();
        }

        private Selection Selection()
        {
            return _stage.Container.Resolve<Selection>();
        }

        private CameraRig Camera()
        {
            return _stage.Container.Resolve<CameraRig>();
        }

        private ILateTickable Loop()
        {
            return _stage.Container.Resolve<IReadOnlyList<ILateTickable>>().OfType<PresentationLoop>().Single();
        }

        /// <summary>One frame of the dev tools and of the UI, with the Debug window open.</summary>
        private void TickTools()
        {
            _stage.Tools.Tick();
            _stage.Container.Resolve<IReadOnlyList<ILateTickable>>().OfType<UiLoop>().Single().LateTick();
        }

        private int ActiveViews()
        {
            int count = 0;
            foreach (Transform child in _stage.Rig.Scene.ViewRoot)
            {
                count += child.gameObject.activeSelf ? 1 : 0;
            }

            return count;
        }
    }
}
