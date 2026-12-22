using System.Runtime.InteropServices;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Entities.Serialization;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Content
{
    /// <summary>What the shipped locations have past their maps, and that none of it reaches the content blob.</summary>
    public sealed class MapEdgeContentTests
    {
        private const string EdgesFolder = "Assets/_Pit/Content/Locations/Edges";
        // Of a serialized blob asset, before its data.
        private const int HeaderBytes = 32;

        [TestCase("field")]
        [TestCase("hub")]
        public void FieldAndHub_ForestOnEverySide(string key)
        {
            var edges = Location(key).Edges;

            var forest = AssetDatabase.LoadAssetAtPath<MapEdgeAsset>(EdgesFolder + "/forest.asset");
            Assert.That(forest, Is.Not.Null);
            Assert.That(new[] { edges.TopLeft, edges.TopRight, edges.BottomRight, edges.BottomLeft }, Has.All.SameAs(forest), "the same on every side (Yura, 2026-12-22)");
            Assert.That(edges.EndRadius, Is.GreaterThan(0f), "no sharp corner");
            Assert.That(edges.SideRadius, Is.GreaterThan(edges.EndRadius), "a wide arc at the left and the right, a small one at the top and the bottom");
        }

        [Test]
        public void ShippedEdges_TilesOnTheirLayers()
        {
            var edges = AssetDatabase.FindAssets("t:MapEdgeAsset", new[] { EdgesFolder });

            Assert.That(edges, Is.Not.Empty);
            foreach (var guid in edges)
            {
                var edge = AssetDatabase.LoadAssetAtPath<MapEdgeAsset>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(edge.Depth, Is.GreaterThanOrEqualTo(1), edge.name);
                Assert.That(edge.Density, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), $"{edge.name}: density");
                Assert.That(edge.StandSize, Is.GreaterThanOrEqualTo(1f), $"{edge.name}: stand size");
                Assert.That(edge.PropShift, Is.InRange(0f, 0.5f), $"{edge.name}: prop shift");
                Assert.That(edge.Props, Is.Not.Empty, $"{edge.name}: props");
                if (edge.Ground != null)
                {
                    Assert.That(edge.Ground.Layer, Is.EqualTo(MapLayer.Ground), edge.name);
                }

                foreach (var prop in edge.Props)
                {
                    Assert.That(prop.Tile, Is.Not.Null, $"{edge.name}: an entry without a tile");
                    Assert.That(prop.Tile!.Layer, Is.EqualTo(MapLayer.Walls), $"{edge.name}: {prop.Tile.name}");
                    Assert.That(prop.Tile.sprite, Is.Not.Null, $"{edge.name}: {prop.Tile.name}");
                    Assert.That(prop.Weight, Is.GreaterThan(0f), $"{edge.name}: {prop.Tile.name}");
                }
            }
        }

        [Test]
        public void ShippedLocations_NoNegativeRadius()
        {
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is LocationAsset location)
                {
                    Assert.That(location.Edges.SideRadius, Is.GreaterThanOrEqualTo(0f), $"{location.name}: side radius");
                    Assert.That(location.Edges.EndRadius, Is.GreaterThanOrEqualTo(0f), $"{location.name}: end radius");
                }
            }
        }

        [Test]
        public void Roads_StartOnRoadTilesAtTheMapsEnd()
        {
            int roads = 0;
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is not LocationAsset { Map: { } map } location)
                {
                    continue;
                }

                var bounds = map.Ground.cellBounds;
                foreach (var road in location.Edges.Roads)
                {
                    roads++;
                    string where = $"{location.name}: the road at {road.Cell}";
                    var tile = map.Ground.GetTile(new Vector3Int(road.Cell.x, road.Cell.y, 0));
                    Assert.That(tile != null ? tile.name : "none", Is.EqualTo("road_tile"), where);
                    var next = road.Cell + road.Step;
                    Assert.That(bounds.Contains(new Vector3Int(next.x, next.y, 0)), Is.False, $"{where} leaves the map at its first step");
                    Assert.That(math.cmax(math.abs(road.Step)), Is.EqualTo(1), $"{where}: cell by cell");
                }
            }

            Assert.That(roads, Is.GreaterThan(0));
            Assert.That(Location("hub").Edges.Roads, Is.Not.Empty, "the village's road leaves by the gate");
        }

        /// <summary>The surroundings are presentation only: another edge bakes the same blob, byte for byte.</summary>
        [Test]
        public void EdgeAsset_ChangesNoBlob()
        {
            var edges = Location("hub").Edges;
            var edge = edges.TopLeft;
            Assert.That(edge, Is.Not.Null, "precondition: the hub has an edge");
            var shipped = BakedBytes();
            int depth = edge!.Depth;
            float radius = edges.SideRadius;
            var topRight = edges.TopRight;
            try
            {
                edge.Depth = depth + 3;
                edges.SideRadius = radius + 5f;
                edges.TopRight = null;

                Assert.That(BakedBytes(), Is.EqualTo(shipped));
            }
            finally
            {
                // The shipped assets themselves, never saved.
                edge.Depth = depth;
                edges.SideRadius = radius;
                edges.TopRight = topRight;
            }
        }

        private byte[] BakedBytes()
        {
            using var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(new ShippedContent().LoadCatalog().Assets));
            // Written only for its length, which the reference doesn't tell: the blob after its header.
            using var writer = new MemoryBinaryWriter();
            writer.Write(blob);
            int length = writer.Length - HeaderBytes;
            return MemoryMarshal.CreateReadOnlySpan(ref UnsafeUtility.As<ContentBlob, byte>(ref blob.Value), length).ToArray();
        }

        private LocationAsset Location(string key)
        {
            var location = new ShippedContent().LoadCatalog().Assets.Find(asset => asset is LocationAsset && asset.name == key) as LocationAsset;
            Assert.That(location, Is.Not.Null, key);
            return location!;
        }
    }
}
