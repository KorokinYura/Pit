using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// What a point of the view is over, from the drawn map's props: on a map built in code at the view's origin (cells a
    /// quarter unit apart in height per step of x + y), each prop's 64×64 sprite pivoted a quarter up from its bottom, so its
    /// rect runs from 0.25 below its cell's center to 0.75 above it, half a unit to each side; the tree's crown is 144 pixels wide.
    /// </summary>
    public sealed class PropIndexTests
    {
        private TestMaps _maps = null!;

        [SetUp]
        public void CreateMaps()
        {
            _maps = new TestMaps();
        }

        [TearDown]
        public void DestroyMaps()
        {
            _maps.Dispose();
        }

        [Test]
        public void FindAt_BuildingsOnly_FrontMostStripWins_TreeInFrontSkipped_NoneOnEmptyPoint()
        {
            var map = _maps.Create(new int2(6, 6));
            var back = _maps.CreateTile("tavern_s03_tile", MapLayer.Walls, 64);
            back.Building = BuildingKind.Tavern;
            back.HoverSprite = _maps.CreateTile("lit", MapLayer.Walls, 64).sprite;
            var front = _maps.CreateTile("shop_s02_tile", MapLayer.Walls, 64);
            front.Building = BuildingKind.Shop;
            _maps.Paint(map.Walls, new int2(3, 3), back);
            _maps.Paint(map.Walls, new int2(2, 2), front);
            _maps.Paint(map.Walls, new int2(1, 1), _maps.CreateTile("tree_tile", MapLayer.Walls, 144));
            var index = new PropIndex();

            index.Build(map.Walls, map.Walls.transform.localToWorldMatrix);

            // Points over the front strip's center (cell (2, 2)), which the others' centers are 0.5 above and below.
            var center = (Vector2)map.Walls.GetCellCenterLocal(new Vector3Int(2, 2, 0));
            // On both strips: the shop's, at x + y = 4, is drawn in front of the tavern's at 6.
            int both = index.FindAt(center + new Vector2(0f, 0.6f), buildingsOnly: true);
            Assert.That(both, Is.GreaterThanOrEqualTo(0));
            Assert.That(index.KindOf(both), Is.EqualTo(BuildingKind.Shop));
            Assert.That(index.CellOf(both), Is.EqualTo(new Vector3Int(2, 2, 0)));
            Assert.That(index.HoverSpriteOf(both), Is.Null, "the shop's strip has none");
            int backOnly = index.FindAt(center + new Vector2(0f, 1.1f), buildingsOnly: true);
            Assert.That(index.KindOf(backOnly), Is.EqualTo(BuildingKind.Tavern));
            Assert.That(index.HoverSpriteOf(backOnly), Is.SameAs(back.HoverSprite));
            // On the shop's strip and the tree's crown, which is in front of it.
            int crown = index.FindAt(center + new Vector2(0f, 0.1f), buildingsOnly: false);
            Assert.That(index.CellOf(crown), Is.EqualTo(new Vector3Int(1, 1, 0)), "any prop: the crown in front");
            Assert.That(index.KindOf(crown), Is.EqualTo(BuildingKind.None));
            int behindCrown = index.FindAt(center + new Vector2(0f, 0.1f), buildingsOnly: true);
            Assert.That(index.KindOf(behindCrown), Is.EqualTo(BuildingKind.Shop), "buildings only: the crown doesn't take it");
            Assert.That(index.FindAt(center + new Vector2(0f, -0.7f), buildingsOnly: true), Is.EqualTo(-1), "only the crown there");
            Assert.That(index.FindAt(center + new Vector2(2.5f, 0f), buildingsOnly: false), Is.EqualTo(-1), "nothing there");
            Assert.That(index.FindAt(new Vector2(40f, -30f), buildingsOnly: false), Is.EqualTo(-1), "off the map");
        }

        /// <summary>Two units under the same props each find all of them, each once, though a crown lies in several buckets.</summary>
        [Test]
        public void FindCovering_EveryUnitItsOwn()
        {
            var map = _maps.Create(new int2(8, 8));
            var tree = _maps.CreateTile("tree_tile", MapLayer.Walls, 144);
            _maps.Paint(map.Walls, new int2(3, 3), tree);
            _maps.Paint(map.Walls, new int2(4, 2), tree);
            var index = new PropIndex();
            index.Build(map.Walls, map.Walls.transform.localToWorldMatrix);
            var feet = (Vector2)map.Walls.GetCellCenterLocal(new Vector3Int(4, 4, 0));
            // Between the two crowns and wider than a bucket.
            var body = new Rect(feet.x - 1.5f, feet.y - 0.2f, 3f, 0.4f);
            var first = new List<int>();
            var second = new List<int>();

            index.FindCovering(body, feet, first);
            index.FindCovering(body, feet, second);

            Assert.That(first, Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(second, Is.EquivalentTo(first));
        }

        /// <summary>A tile standing off its cell's center (its own transform) is found, and compared in depth, where it is drawn.</summary>
        [Test]
        public void ShiftedTile_RectFollows()
        {
            var map = _maps.Create(new int2(6, 6));
            var cell = new Vector3Int(3, 3, 0);
            _maps.Paint(map.Walls, new int2(3, 3), _maps.CreateTile("tree_tile", MapLayer.Walls, 64));
            // 0.4 of a cell on along both axes: straight up the screen by 0.8 of a row (a quarter unit each).
            map.Walls.SetTransformMatrix(cell, Matrix4x4.Translate(new Vector3(0f, 0.2f, 0f)));
            var index = new PropIndex();

            index.Build(map.Walls, map.Walls.transform.localToWorldMatrix);

            var center = (Vector2)map.Walls.GetCellCenterLocal(cell);
            Assert.That(index.FindAt(center + new Vector2(0f, 0.9f), buildingsOnly: false), Is.EqualTo(0), "above the unshifted rect's top at 0.75");
            Assert.That(index.FindAt(center + new Vector2(0f, -0.1f), buildingsOnly: false), Is.EqualTo(-1), "below the shifted one's bottom at -0.05");
            var over = center + new Vector2(0f, 0.5f);
            Assert.That(index.IsDrawnInFront(over, center + new Vector2(0f, 0.25f)), Is.True, "feet farther than the tile's foot");
            Assert.That(index.IsDrawnInFront(over, center + new Vector2(0f, 0.15f)), Is.False, "feet nearer than it, though farther than its cell's center");
        }
    }
}
