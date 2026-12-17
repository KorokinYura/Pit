using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Tests.Support;
using Pit.UI.Forge;
using Pit.UI.Quests;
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
    }
}
