using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class SendableLocationsTests
    {
        private SimTestWorld _sim = null!;
        private ContentCatalog _catalog = null!;
        private SendableLocations _locations = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(ticks: 1);
            _catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            foreach (string key in new[] { "arena", "cellar", "field", "hub" })
            {
                var location = ScriptableObject.CreateInstance<LocationAsset>();
                location.name = key;
                location.DisplayName = "The " + key;
                _catalog.Assets.Add(location);
            }

            _locations = new SendableLocations(_sim.World, new ContentAssetIndex(_catalog));
        }

        [TearDown]
        public void DisposeWorld()
        {
            foreach (var asset in _catalog.Assets)
            {
                Object.DestroyImmediate(asset);
            }

            Object.DestroyImmediate(_catalog);
            _sim.Dispose();
        }

        [Test]
        public void LocationOrder_WithoutHub_DisplayNames()
        {
            // The order of the test content; the catalog above lists them in another.
            Assert.That(_locations.All.Select(location => location.DisplayName), Is.EqualTo(new[] { "The field", "The cellar", "The arena" }));
            Assert.That(_locations.All[0].Id, Is.EqualTo(new ContentId("field")));
        }

        /// <summary>A new game shows the one place that is open; the others and the hub come when they open.</summary>
        [Test]
        public void ClosedLocations_NotListedUntilTheyOpen()
        {
            using var sim = new SimTestWorld(ticks: 1, startLocation: "arena");
            var locations = new SendableLocations(sim.World, new ContentAssetIndex(_catalog));
            Assert.That(locations.All.Select(location => location.DisplayName), Is.EqualTo(new[] { "The arena" }));
            Assert.That((locations.IsHubOpen, locations.AreAllOpen), Is.EqualTo((false, false)));

            sim.Queue(new OpenLocationsRequest());
            sim.Tick();

            Assert.That(locations.All.Select(location => location.DisplayName), Is.EqualTo(new[] { "The field", "The cellar", "The arena" }));
            Assert.That((locations.IsHubOpen, locations.AreAllOpen), Is.EqualTo((true, true)));
        }

        [Test]
        public void RebuiltOnlyWhenTheContentEntityChanges()
        {
            var first = _locations.All[0].DisplayName;
            var content = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var database = content.GetSingleton<ContentDatabase>();
            _catalog.Assets.OfType<LocationAsset>().Single(location => location.name == "field").DisplayName = "The meadow";
            Assert.That(_locations.All[0].DisplayName, Is.EqualTo(first), "the same content: not read again");

            _sim.EntityManager.DestroyEntity(content.GetSingletonEntity());
            Assert.That(_locations.All, Has.Count.EqualTo(3), "gone for a frame: the list stays");

            _sim.EntityManager.AddComponentData(_sim.EntityManager.CreateEntity(), database);
            Assert.That(_locations.All, Has.Count.EqualTo(3));
            Assert.That(_locations.All[0].DisplayName, Is.EqualTo("The meadow"));
        }
    }
}
