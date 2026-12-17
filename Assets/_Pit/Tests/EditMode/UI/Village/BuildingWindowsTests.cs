using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Tests.Support;
using Pit.UI.Forge;
using Pit.UI.Quests;
using Pit.UI.Tavern;
using Pit.UI.Village;
using Pit.UI.Windowing;

namespace Pit.Tests.UI.Village
{
    /// <summary>The windows the village's buildings open; the storehouse's and the shop's are in their controllers' tests.</summary>
    public sealed class BuildingWindowsTests
    {
        private InventoryStage _stage = null!;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>Decision 32: the quest board opens the quests window on Available, also with a quest taken.</summary>
        [Test]
        public void QuestBoard_OpensQuests()
        {
            _stage.Tick();
            _stage.Sim.TakeQuest("rat_hunt");
            _stage.Refresh();

            new BuildingWindows(_stage.Panel.Windows, _stage.Panel.Assets).Open(BuildingKind.QuestBoard);
            _stage.Refresh();

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Quests), Is.True);
            Assert.That(_stage.Panel.Ui.Canvas.GetComponentsInChildren<QuestsView>().Single().Tab, Is.EqualTo(QuestsTab.Available));
        }

        /// <summary>Decision 40: the forge opens the forge window, on Craft.</summary>
        [Test]
        public void Forge_OpensForge()
        {
            _stage.Tick();

            new BuildingWindows(_stage.Panel.Windows, _stage.Panel.Assets).Open(BuildingKind.Forge);
            _stage.Refresh();

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Forge), Is.True);
            Assert.That(_stage.Panel.Ui.Canvas.GetComponentsInChildren<ForgeView>().Single().Tab, Is.EqualTo(ForgeTab.Craft));
        }

        /// <summary>Decision 45: the tavern opens the tavern window on Hire, also when it was open on Looks.</summary>
        [Test]
        public void Tavern_OpensTavern()
        {
            _stage.Tick();
            var buildings = new BuildingWindows(_stage.Panel.Windows, _stage.Panel.Assets);

            buildings.Open(BuildingKind.Tavern);
            _stage.Refresh();

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Tavern), Is.True);
            var view = _stage.Panel.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
            Assert.That(view.Tab, Is.EqualTo(TavernTab.Hire));

            _stage.Click(view.Tabs[(int)TavernTab.Looks]);
            _stage.Refresh();
            Assert.That(view.Tab, Is.EqualTo(TavernTab.Looks), "precondition");
            buildings.Open(BuildingKind.Tavern);
            _stage.Refresh();
            Assert.That(view.Tab, Is.EqualTo(TavernTab.Hire));
        }
    }
}
