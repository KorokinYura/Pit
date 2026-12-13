using System.Collections.Generic;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test content with the shipped hub's baked cells in place of its small hub (the same key, so the shipped village
    /// is drawn): its size, its blocked cells and its entry by the gate, as the bake reads them from the painted map, so the
    /// walkers' walk spots lie on the hub the simulation knows.
    /// </summary>
    public sealed class ShippedHub
    {
        public ContentDefinitions CreateContent()
        {
            var content = new TestContent().Create();
            var hub = Asset();
            var cells = new MapReader().Read(hub.Map!, hub.name, new MapTile[0], isHub: true);
            int index = content.Locations.FindIndex(location => location.IsHub);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "the test content has a hub");
            content.Locations[index] = new LocationDefinition
            {
                Key = content.Locations[index].Key,
                Size = cells.Size,
                BlockedCells = new List<int2>(cells.BlockedCells),
                EntryPosition = hub.EntryPosition,
                IsHub = true,
            };
            return content;
        }

        /// <summary>The shipped hub's location asset.</summary>
        public LocationAsset Asset()
        {
            var hub = new ShippedContent().LoadCatalog().Assets.Find(asset => asset is LocationAsset { IsHub: true }) as LocationAsset;
            Assert.That(hub, Is.Not.Null, "the shipped catalog has a hub");
            return hub!;
        }
    }
}
