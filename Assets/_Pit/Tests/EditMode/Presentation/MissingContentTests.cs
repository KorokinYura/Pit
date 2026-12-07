using System.Collections.Generic;
using NUnit.Framework;
using Pit.App;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The content singleton can be gone for a frame: in the editor, a SubScene whose baked artifact changed is unloaded
    /// and streamed in again during play, while the runtime entities (units, locations, groups) stay. Presentation and the
    /// debug panel freeze for that frame, keeping everything drawn and selected, and redraw from the content once it is
    /// back.
    /// </summary>
    public sealed class MissingContentTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private GameObject _documentObject = null!;
        private PanelSettings _panelSettings = null!;
        private DevToolsConfig _config = null!;
        private IObjectResolver _container = null!;
        private EntityQuery _content;
        private BlobAssetReference<ContentBlob> _replacement;
        private Entity _second;
        private LocationMap _drawnMap = null!;
        private int _drawnUnits;
        private int _drawnViews;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _config = ScriptableObject.CreateInstance<DevToolsConfig>();
            _config.RefreshPerSecond = 4;
            _config.RejectionCount = 10;
            _documentObject = new GameObject("DebugPanel");
            _documentObject.SetActive(false);
            var document = _documentObject.AddComponent<UIDocument>();
            document.panelSettings = _panelSettings;
            _documentObject.SetActive(true);

            var builder = new ContainerBuilder();
            new SimInstaller(_sim.World).Install(builder);
            new PresentationInstaller(_rig.Scene, _rig.Config, _rig.Catalog, new DisplaySettings()).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            new DevToolsInstaller(document, _config).Install(builder);
            _container = builder.Build();
            _content = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            // A re-bake of the same content: a new content entity and blob.
            _replacement = new ContentBlobBuilder().Build(new TestContent().Create());

            // The player picked the second hero and panned away from it.
            var first = _sim.Hire("first", "warrior");
            _second = _sim.Hire("second", "warrior");
            var group = _sim.CreateGroup(first, _second);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.DropItem("rat_tail", 1, "field", new float2(12.5f, 9.5f));
            Loop().LateTick();
            Assert.That(Selection().Selected, Is.EqualTo(first), "precondition: watching selects the first hero");
            Assert.That(Selection().TrySelect(_second), Is.True, "precondition: the second hero can be selected");
            Loop().LateTick();
            Camera().Pan(new Vector2(40f, 0f));
            TickPanel();

            _drawnMap = Map().Instance!;
            _drawnUnits = _container.Resolve<UnitViews>().Visible.Count;
            _drawnViews = ActiveViews();
            Assert.That(_drawnMap != null, Is.True, "precondition: the field's map is drawn");
            Assert.That(_drawnUnits, Is.GreaterThan(1), "precondition: the heroes (and the field's enemies) are drawn");
            Assert.That(_drawnViews, Is.EqualTo(_drawnUnits + 1), "precondition: the units and the loot are drawn");
            Assert.That(Camera().IsFollowing, Is.False, "precondition: panned away");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _container.Dispose();
            if (_documentObject != null)
            {
                Object.DestroyImmediate(_documentObject);
            }

            Object.DestroyImmediate(_panelSettings);
            Object.DestroyImmediate(_config);
            _rig.Dispose();
            _sim.Dispose();
            _replacement.Dispose();
        }

        [Test]
        public void ContentGone_EverythingStaysAsDrawn()
        {
            RemoveContent();
            // Loot dropped during the gap waits for the content.
            _sim.DropItem("rat_tail", 1, "field", new float2(14.5f, 9.5f));

            Assert.DoesNotThrow(() => Loop().LateTick());
            Assert.DoesNotThrow(TickPanel);

            LogAssert.NoUnexpectedReceived();
            var watched = _container.Resolve<WatchedLocation>();
            Assert.That(watched.IsLocation, Is.True);
            Assert.That(watched.Changed, Is.False);
            Assert.That(Map().Instance, Is.SameAs(_drawnMap));
            Assert.That(_drawnMap != null, Is.True, "the drawn map is kept");
            Assert.That(_container.Resolve<UnitViews>().Visible, Has.Count.EqualTo(_drawnUnits));
            Assert.That(ActiveViews(), Is.EqualTo(_drawnViews));
            Assert.That(Selection().Selected, Is.EqualTo(_second));
            Assert.That(Camera().IsFollowing, Is.False);
        }

        [Test]
        public void ContentBack_RedrawsMapAndKeepsSelection()
        {
            RemoveContent();
            Loop().LateTick();
            TickPanel();
            _sim.DropItem("rat_tail", 1, "field", new float2(14.5f, 9.5f));

            AddContent(_replacement);
            Loop().LateTick();

            Assert.That(_container.Resolve<WatchedLocation>().Changed, Is.True);
            AssertNewMap();
            Assert.That(_container.Resolve<UnitViews>().Visible, Has.Count.EqualTo(_drawnUnits));
            Assert.That(ActiveViews(), Is.EqualTo(_drawnViews + 1), "the loot dropped during the gap is drawn now");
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

            Assert.That(_container.Resolve<WatchedLocation>().Changed, Is.True);
            AssertNewMap();
        }

        [Test]
        public void LocationChangedDuringGap_HubView()
        {
            var other = _sim.CreateGroup(_sim.Hire("other", "warrior"));
            _sim.SendGroup(other, "cellar");
            _sim.Observe(other);
            RemoveContent();

            Assert.DoesNotThrow(() => Loop().LateTick());
            Assert.DoesNotThrow(TickPanel);

            LogAssert.NoUnexpectedReceived();
            var watched = _container.Resolve<WatchedLocation>();
            Assert.That(watched.IsLocation, Is.False, "the cellar's size can't be read without content");
            Assert.That(watched.Group, Is.EqualTo(other));
            Assert.That(Map().Instance == null, Is.True);
            Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(0));
            Assert.That(_container.Resolve<UnitViews>().Visible, Is.Empty);
            Assert.That(ActiveViews(), Is.EqualTo(0));
            Assert.That(Selection().Selected, Is.EqualTo(Entity.Null));
        }

        /// <summary>Destroys the content entity, as a SubScene unload does; the blob stays with the test world.</summary>
        private void RemoveContent()
        {
            _sim.EntityManager.DestroyEntity(_content.GetSingletonEntity());
        }

        private void AddContent(BlobAssetReference<ContentBlob> blob)
        {
            var entity = _sim.EntityManager.CreateEntity();
            _sim.EntityManager.AddComponentData(entity, new ContentDatabase { Blob = blob });
        }

        /// <summary>The field's map drawn again from its prefab (a re-bake follows a repaint): a new instance, the old one gone.</summary>
        private void AssertNewMap()
        {
            Assert.That(_drawnMap == null, Is.True, "the old map is destroyed");
            Assert.That(Map().Instance != null, Is.True);
            Assert.That(_rig.Scene.MapRoot.childCount, Is.EqualTo(1));
        }

        private MapView Map()
        {
            return _container.Resolve<MapView>();
        }

        private Selection Selection()
        {
            return _container.Resolve<Selection>();
        }

        private CameraRig Camera()
        {
            return _container.Resolve<CameraRig>();
        }

        private ILateTickable Loop()
        {
            return _container.Resolve<IReadOnlyList<ILateTickable>>()[0];
        }

        /// <summary>One debug panel frame: the first builds the panel and reads the world.</summary>
        private void TickPanel()
        {
            foreach (var tickable in _container.Resolve<IReadOnlyList<ITickable>>())
            {
                if (tickable is DebugPanel panel)
                {
                    panel.Tick();
                    return;
                }
            }

            throw new AssertionException("No DebugPanel registered.");
        }

        private int ActiveViews()
        {
            int count = 0;
            foreach (Transform child in _rig.Scene.ViewRoot)
            {
                count += child.gameObject.activeSelf ? 1 : 0;
            }

            return count;
        }
    }
}
