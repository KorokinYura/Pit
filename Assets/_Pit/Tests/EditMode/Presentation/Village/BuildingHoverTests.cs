using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation.Village
{
    /// <summary>
    /// The hovered building with a window lights up on the drawn village: its strips show their lit copies (the shipped
    /// hub's HoverSprite) and come back when the pointer leaves; plain buildings, objects and the UI light nothing.
    /// </summary>
    public sealed class BuildingHoverTests
    {
        private VillageStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new VillageStage();
            try
            {
                _stage.ShowHub();
            }
            catch
            {
                _stage.Dispose();
                throw;
            }
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void Hover_KindBuilding_AllItsStripsLit_LeaveRestores()
        {
            var tavern = _stage.StripCells(BuildingKind.Tavern);
            var shop = _stage.StripCells(BuildingKind.Shop);
            Assert.That(tavern, Is.Not.Empty, "precondition: the tavern's strips");

            Frame(_stage.PointOn(BuildingKind.Tavern));

            Assert.That(_stage.Hovered.Kind, Is.EqualTo(BuildingKind.Tavern));
            foreach (var cell in tavern)
            {
                Assert.That(_stage.Walls.GetSprite(cell), Is.SameAs(Painted(cell).HoverSprite), $"tavern strip {cell} lit");
            }

            AssertAsPainted(shop, "the shop stays");

            Frame(new Vector2(-10000f, -10000f));

            Assert.That(_stage.Hovered.Kind, Is.EqualTo(BuildingKind.None));
            AssertAsPainted(tavern, "the tavern back as painted");
        }

        [Test]
        public void Hover_SameBuilding_NoWrites()
        {
            var tavern = _stage.PointOn(BuildingKind.Tavern);
            Frame(tavern);
            int writes = _stage.Hover.Writes;
            Assert.That(writes, Is.GreaterThan(0), "precondition: lit");

            Frame(tavern);
            Frame(tavern + new Vector2(1f, 0f));

            Assert.That(_stage.Hover.Writes, Is.EqualTo(writes), "the same building: nothing written");

            Frame(_stage.PointOn(BuildingKind.Shop));

            Assert.That(_stage.Hover.Writes, Is.EqualTo(writes + 2), "another building: the old one put back and the new one lit, one write each");
            AssertAsPainted(_stage.StripCells(BuildingKind.Tavern), "the tavern back as painted");
        }

        [Test]
        public void Hover_Held_StaysLit_ClickOpens_NoAllocation()
        {
            var opener = new TestBuildingOpener();
            _stage.Openers.Add(opener);
            var forge = _stage.PointOn(BuildingKind.Forge);
            var strips = _stage.StripCells(BuildingKind.Forge);
            Frame(forge);
            Frame(forge);

            Assert.That(() =>
            {
                _stage.Orders.Hover(forge);
                _stage.Hover.Sync();
            }, Is.Not.AllocatingGCMemory());

            _stage.Orders.Click(forge);
            Frame(forge);

            Assert.That(opener.Opened, Is.EqualTo(new[] { BuildingKind.Forge }));
            foreach (var cell in strips)
            {
                Assert.That(_stage.Walls.GetSprite(cell), Is.SameAs(Painted(cell).HoverSprite), $"forge strip {cell} still lit");
            }
        }

        [Test]
        public void Hover_PlainBuildingOrObject_NothingLit()
        {
            Frame(_stage.PointOn(BuildingKind.None));
            Frame(_stage.PointOnObject("well_tile"));

            Assert.That(_stage.Hovered.Kind, Is.EqualTo(BuildingKind.None));
            Assert.That(_stage.Hover.Writes, Is.EqualTo(0));
        }

        [Test]
        public void Hover_OverUi_NothingLit()
        {
            _stage.Ui.IsOver = true;

            Frame(_stage.PointOn(BuildingKind.Tavern));

            Assert.That(_stage.Hovered.Kind, Is.EqualTo(BuildingKind.None));
            Assert.That(_stage.Hover.Writes, Is.EqualTo(0));

            _stage.Ui.IsOver = false;
            Frame(_stage.PointOn(BuildingKind.Tavern));
            _stage.Ui.IsOver = true;
            Frame(_stage.PointOn(BuildingKind.Tavern));

            AssertAsPainted(_stage.StripCells(BuildingKind.Tavern), "the pointer went onto the UI over it: put back");
        }

        [Test]
        public void MapGone_HoverTilesDestroyed()
        {
            var cell = _stage.StripCells(BuildingKind.Tavern)[0];
            Frame(_stage.PointOn(BuildingKind.Tavern));
            var lit = _stage.Walls.GetTile(cell);
            Assert.That(lit, Is.Not.Null.And.Not.InstanceOf<MapTile>(), "precondition: a runtime tile lights the strip");
            var group = _stage.Sim.CreateGroup(_stage.Sim.Hire("a", "warrior"));
            _stage.Sim.SendGroup(group, "field");
            _stage.Sim.Observe(group);
            _stage.Sim.Tick();

            Frame(_stage.PointOn(BuildingKind.Tavern));

            Assert.That(_stage.Watched.IsLocation, Is.True, "precondition: the field is watched");
            Assert.That(lit == null, Is.True, "the village's runtime tiles are destroyed with its map");
            Assert.That(_stage.Hovered.Kind, Is.EqualTo(BuildingKind.None), "nothing to hover in a location");
        }

        /// <summary>A frame with the pointer resting at a screen point: sampled in Update, then the presentation loop.</summary>
        private void Frame(Vector2 pointer)
        {
            _stage.Orders.Hover(pointer);
            _stage.Draw();
        }

        private MapTile Painted(Vector3Int cell)
        {
            return (MapTile)_stage.HubPrefab.Walls.GetTile(cell);
        }

        private void AssertAsPainted(Vector3Int[] cells, string message)
        {
            foreach (var cell in cells)
            {
                Assert.That(_stage.Walls.GetTile(cell), Is.SameAs(Painted(cell)), $"{message}: {cell}");
                Assert.That(_stage.Walls.GetSprite(cell), Is.SameAs(Painted(cell).sprite), $"{message}: {cell}");
            }
        }
    }
}
