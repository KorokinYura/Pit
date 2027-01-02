using System.Collections.Generic;
using System.Linq;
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
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>What the shipped locations have past their maps, and that none of it reaches the content blob.</summary>
    public sealed class MapEdgeContentTests
    {
        private const string EdgesFolder = "Assets/_Pit/Content/Locations/Edges";
        // Of a serialized blob asset, before its data.
        private const int HeaderBytes = 32;

        [TestCase("field", "forest")]
        [TestCase("hub", "forest")]
        [TestCase("outpost", "forest")]
        [TestCase("fields", "forest")]
        [TestCase("old_forest", "old_forest")]
        public void OpenLocation_ForestOnEverySide(string key, string edge)
        {
            var edges = Location(key).Edges;

            var forest = AssetDatabase.LoadAssetAtPath<MapEdgeAsset>($"{EdgesFolder}/{edge}.asset");
            Assert.That(forest, Is.Not.Null);
            Assert.That(new[] { edges.TopLeft, edges.TopRight, edges.BottomRight, edges.BottomLeft }, Has.All.SameAs(forest), "the same on every side (Yura, 2026-12-22)");
            Assert.That(edges.EndRadius, Is.GreaterThan(0f), "no sharp corner");
            Assert.That(edges.SideRadius, Is.GreaterThan(edges.EndRadius), "a wide arc at the left and the right, a small one at the top and the bottom");
        }

        /// <summary>
        /// The cellar's walls: tall ones with a torch now and then on the far sides, low ones on the near sides, darkness behind them. The
        /// far right row has the stairs up in it, so it is as long as the side and nothing of it comes twice.
        /// </summary>
        [Test]
        public void Cellar_WallsOnEverySide()
        {
            var edges = Location("cellar").Edges;

            AssertHall(edges.TopLeft, "hall_wall_top_left", isFar: true, "hall_wall_corner_top");
            AssertHall(edges.TopRight, "hall_wall_top_right", isFar: true, "hall_wall_corner_right");
            AssertHall(edges.BottomRight, "hall_wall_bottom_right", isFar: false, "hall_wall_corner_bottom");
            AssertHall(edges.BottomLeft, "hall_wall_bottom_left", isFar: false, "hall_wall_corner_left");
            Assert.That(edges.SideRadius, Is.EqualTo(0f), "walls meet in sharp corners");
            Assert.That(edges.EndRadius, Is.EqualTo(0f));
            Assert.That(edges.Roads, Is.Empty);

            void AssertHall(MapEdgeAsset? edge, string wall, bool isFar, string corner)
            {
                Assert.That(edge != null, Is.True, wall);
                Assert.That(edge!.Depth, Is.EqualTo(1), wall);
                Assert.That(edge.Ground == null, Is.True, $"{wall}: no ground");
                var pattern = isFar ? new[] { wall + "_a", wall + "_b", wall + "_a", wall + "_torch", wall + "_a", wall + "_b" } : new[] { wall };
                bool hasStairs = edge == edges.TopRight;
                int length = hasStairs ? Location("cellar").Map!.Ground.cellBounds.size.y : pattern.Length;
                var row = Enumerable.Range(0, length).Select(i => pattern[i % pattern.Length]).ToArray();
                if (hasStairs)
                {
                    row[(int)Location("cellar").Passages.Single().Position.y] = "hall_stairs_up";
                }

                Assert.That(edge.Row.ConvertAll(tile => tile.sprite.texture.name), Is.EqualTo(row));
                Assert.That(edge.Corner != null, Is.True, wall);
                Assert.That(edge.Corner!.sprite.texture.name, Is.EqualTo(corner));
            }
        }

        /// <summary>A near wall is cut low, so that the floor behind it stays in sight.</summary>
        [Test]
        public void NearWalls_Low()
        {
            var edges = Location("cellar").Edges;
            var near = new List<MapTile>();
            foreach (var edge in new[] { edges.BottomRight, edges.BottomLeft })
            {
                Assert.That(edge != null, Is.True);
                near.AddRange(edge!.Row);
            }

            // Not BottomLeft's corner, the left one: it joins the far wall beside it at full height.
            near.Add(edges.BottomRight!.Corner!);
            Assert.That(near, Has.Count.GreaterThanOrEqualTo(3));
            foreach (var tile in near)
            {
                Assert.That(tile.sprite.rect.height, Is.LessThanOrEqualTo(48f), tile.name);
            }
        }

        /// <summary>One stands on the strip's cells by chance, the other in a line: an edge is a wood or a wall.</summary>
        [Test]
        public void Edge_RowOrProps_NotBoth()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:MapEdgeAsset", new[] { EdgesFolder }))
            {
                var edge = AssetDatabase.LoadAssetAtPath<MapEdgeAsset>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(edge.Row.Count > 0, Is.Not.EqualTo(edge.Props.Count > 0), edge.name);
                Assert.That(edge.Corner == null || edge.Row.Count > 0, Is.True, $"{edge.name}: a corner without a wall");
            }
        }

        /// <summary>A row runs straight along the map's side to the corner cell: a rounded outline would leave it.</summary>
        [Test]
        public void LocationWithARow_SharpCorners()
        {
            int halls = 0;
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                if (asset is not LocationAsset { Edges: { } edges })
                {
                    continue;
                }

                var sides = new[] { edges.TopLeft, edges.TopRight, edges.BottomRight, edges.BottomLeft };
                if (sides.Any(edge => edge != null && edge.Row.Count > 0))
                {
                    halls++;
                    Assert.That(edges.SideRadius, Is.EqualTo(0f), $"{asset.name}: side radius");
                    Assert.That(edges.EndRadius, Is.EqualTo(0f), $"{asset.name}: end radius");
                }
            }

            Assert.That(halls, Is.GreaterThan(0));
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
                if (edge.Props.Count > 0)
                {
                    Assert.That(edge.Density, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), $"{edge.name}: density");
                }

                Assert.That(edge.StandSize, Is.GreaterThanOrEqualTo(1f), $"{edge.name}: stand size");
                Assert.That(edge.PropShift, Is.InRange(0f, 0.5f), $"{edge.name}: prop shift");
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

                foreach (var tile in edge.Corner != null ? edge.Row.Append(edge.Corner) : edge.Row)
                {
                    Assert.That(tile != null, Is.True, $"{edge.name}: a wall without a tile");
                    Assert.That(tile!.Layer, Is.EqualTo(MapLayer.Walls), $"{edge.name}: {tile.name}");
                    Assert.That(tile.color, Is.EqualTo(Color.white), $"{edge.name}: {tile.name}");
                    Assert.That(tile.colliderType, Is.EqualTo(Tile.ColliderType.None), $"{edge.name}: {tile.name}");
                    // One cell of a wall, its foot in the middle of the cell: the sprite's bottom is the wall's nearest corner.
                    Assert.That(tile.sprite.rect.width, Is.EqualTo(64f), $"{edge.name}: {tile.name}");
                    Assert.That(tile.sprite.pivot, Is.EqualTo(new Vector2(32f, 18f)), $"{edge.name}: {tile.name}");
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

        /// <summary>The old forest goes on past its map: the same floor, under trees of the map's own kinds.</summary>
        [Test]
        public void OldForest_ItsOwnTreesPastTheMap()
        {
            var location = Location("old_forest");
            var edge = location.Edges.TopLeft!;
            var walls = location.Map!.Walls;
            var painted = new HashSet<TileBase>();
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                if (walls.GetTile(cell) is { } tile)
                {
                    painted.Add(tile);
                }
            }

            Assert.That(edge.Ground != null ? edge.Ground.name : "none", Is.EqualTo("forest_floor_a_tile"));
            Assert.That(edge.Props, Is.Not.Empty);
            Assert.That(edge.Props.Select(prop => prop.Tile), Is.SubsetOf(painted));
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
                    Assert.That(tile != null ? tile.name : "none", Is.EqualTo(location.name == "old_forest" ? PlaceholderTiles.ForestPath : PlaceholderTiles.Road), where);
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
