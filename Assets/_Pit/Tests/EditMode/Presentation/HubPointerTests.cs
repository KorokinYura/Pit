using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Input;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    /// <summary>What the pointer is over in the hub view of the shipped village.</summary>
    public sealed class HubPointerTests
    {
        private VillageStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new VillageStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void Pick_PointOnBuildingStrip_GivesItsKind()
        {
            _stage.ShowHub();

            foreach (var building in new[] { BuildingKind.Storehouse, BuildingKind.Shop, BuildingKind.Tavern, BuildingKind.QuestBoard, BuildingKind.Forge })
            {
                var hit = _stage.Pointer.Pick(_stage.PointOn(building));

                Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Building), building.ToString());
                Assert.That(hit.Building, Is.EqualTo(building));
                Assert.That(hit.Unit, Is.EqualTo(Entity.Null));
            }
        }

        [Test]
        public void Pick_PlainBuildingOrObject_GivesNone()
        {
            _stage.ShowHub();

            var house = _stage.Pointer.Pick(_stage.PointOn(BuildingKind.None));
            var well = _stage.Pointer.Pick(_stage.PointOnObject("well_tile"));

            Assert.That(house.Kind, Is.EqualTo(PointerHitKind.None), "a plain house doesn't react");
            Assert.That(well.Kind, Is.EqualTo(PointerHitKind.None), "an object doesn't react");
            Assert.That(house.Building, Is.EqualTo(BuildingKind.None));
        }

        [Test]
        public void Pick_InLocation_GivesNothing()
        {
            _stage.ShowHub();
            var tavern = _stage.PointOn(BuildingKind.Tavern);
            var group = _stage.Sim.CreateGroup(_stage.Sim.Hire("a", "warrior"));
            _stage.Sim.SendGroup(group, "field");
            _stage.Sim.Observe(group);
            _stage.Sim.Tick();

            _stage.Draw();

            Assert.That(_stage.Watched.IsLocation, Is.True, "precondition: the field is watched");
            Assert.That(_stage.Pointer.Pick(tavern).Kind, Is.EqualTo(PointerHitKind.None));
        }
    }
}
