using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Presentation
{
    /// <summary>The shipped cellar's walls around its map: what they are drawn over and under. Where each stands: <see cref="MapSurroundingsTests"/>.</summary>
    public sealed class EdgeWallsTests
    {
        /// <summary>
        /// The walls lie on the ground layer over the floor and the darkness, under the paths and so under the loot and the
        /// shadows (<see cref="MainSceneTests"/>), and the units have a layer above: no wall, near or far, hides any of them.
        /// </summary>
        [Test]
        public void ShippedOrder_UnderPathsLootAndUnits()
        {
            var config = new ShippedPresentation().LoadConfig();
            var assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            Assert.That(assets.TryGetLocation(new ContentId("cellar"), out var cellar), Is.True);
            var map = Object.Instantiate(cellar!.Map!);
            try
            {
                var bounds = map.Ground.cellBounds;
                new EdgeWalls(config).Draw(map, cellar.Edges, new int2(bounds.xMax, bounds.yMax));

                var walls = map.transform.Find("EdgeWalls").GetComponent<TilemapRenderer>();
                var floor = map.Ground.GetComponent<TilemapRenderer>();
                Assert.That(walls.sortingLayerName, Is.EqualTo(config.GroundLayer));
                Assert.That(walls.sortingOrder, Is.EqualTo(config.EdgeWallsOrder));
                Assert.That(config.EdgeWallsOrder, Is.GreaterThan(config.EdgeShadeOrder), "above the darkness");
                Assert.That(config.EdgeWallsOrder, Is.LessThan(config.PathOrder), "below the paths");
                Assert.That(SortingLayer.GetLayerValueFromName(config.GroundLayer), Is.LessThan(SortingLayer.GetLayerValueFromName(config.UnitLayer)));
                Assert.That(walls.sharedMaterial, Is.SameAs(floor.sharedMaterial), "the floor's: what stands on Walls may sway");
                Assert.That(walls.mode, Is.EqualTo(TilemapRenderer.Mode.Individual), "batched by the SRP Batcher");
                Assert.That(walls.transform.localToWorldMatrix, Is.EqualTo(map.Walls.transform.localToWorldMatrix));
            }
            finally
            {
                Object.DestroyImmediate(map.gameObject);
            }
        }
    }
}
