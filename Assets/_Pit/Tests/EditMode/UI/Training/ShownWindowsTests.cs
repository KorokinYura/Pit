using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.GroupPanel;
using Pit.UI.Training;
using Pit.UI.Windowing;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.UI.Training
{
    /// <summary>The windows of the shipped training come with their step and never go again.</summary>
    public sealed class ShownWindowsTests
    {
        private static readonly WindowId[] Taught = { WindowId.Inventory, WindowId.Stats, WindowId.Skills, WindowId.Wiki };

        private GroupPanelStage _stage = null!;
        private ShownWindows _windows = null!;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage(content: new ShippedContent().Create());
            _windows = new ShownWindows(new TrainingProgress(_stage.Quests), _stage.Ui.Config);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void EachStep_ShowsWhatWasTaught([Range(0, 10)] int step)
        {
            Begin(step, true);

            var expected = step < 2 ? new WindowId[0] : step < 3 ? new[] { WindowId.Inventory, WindowId.Stats } : step < 5 ? new[] { WindowId.Inventory, WindowId.Stats, WindowId.Skills } : Taught;
            Assert.That(Taught.Where(_windows.IsShown), Is.EqualTo(expected));
            Assert.That(_windows.IsShown(WindowId.Groups), Is.True, "the only place of Rejoin");
            Assert.That(_windows.FreeWindowFirstPlace, Is.EqualTo(_stage.Ui.Config.TrainingWindowFirstPlace));
            Assert.That((_windows.HasPlate, _windows.PlateReach), Is.EqualTo((true, 177f)), "the manifest's questPlate: right and w");
        }

        /// <summary>Between two quests nothing taught goes away, and nothing comes before its quest is taken.</summary>
        [Test]
        public void BetweenTwoQuests_AsAfterTheLastOne([Values(2, 3)] int step)
        {
            Begin(step, false);

            Assert.That(Taught.Where(_windows.IsShown), Is.EqualTo(step == 2 ? new WindowId[0] : new[] { WindowId.Inventory, WindowId.Stats }));
        }

        [Test]
        public void AfterTheTraining_AllShown_AtTheirUsualPlace()
        {
            Begin(_stage.Ui.Config.TrainingSteps.Length, false);

            Assert.That(Taught.Where(_windows.IsShown), Is.EqualTo(Taught));
            Assert.That(_windows.FreeWindowFirstPlace, Is.EqualTo(_stage.Ui.Config.FreeWindowFirstPlace));
            Assert.That((_windows.HasPlate, _windows.PlateReach), Is.EqualTo((false, 0f)));
        }

        [Test]
        public void ContentWithoutATraining_AllShown()
        {
            using var stage = new GroupPanelStage();
            stage.Refresh();

            Assert.That(Taught.Where(new ShownWindows(new TrainingProgress(stage.Quests), stage.Ui.Config).IsShown), Is.EqualTo(Taught));
        }

        /// <summary>In the first frames of a game its quest log can't be read yet: nothing taught is shown until it is known.</summary>
        [Test]
        public void BeforeTheFirstRead_NothingTaughtIsShown()
        {
            Assert.That(Taught.Where(_windows.IsShown), Is.Empty);
            Assert.That(_windows.IsShown(WindowId.Groups), Is.True);

            Begin(_stage.Ui.Config.TrainingSteps.Length, false);
            Assert.That(Taught.Where(_windows.IsShown), Is.EqualTo(Taught));
        }

        /// <summary>The game's own container: the training decides what the window stack opens and which buttons the bar has.</summary>
        [Test]
        public void Game_StackAndBarFollowTheTraining()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1);
            using var rig = new PresentationRig();
            using var ui = new UiStage();
            ui.UseShippedWindows();
            using var container = new GameContainer(sim, rig, ui).Builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var windows = container.Resolve<WindowStack>();
            var bar = container.Resolve<BottomBarView>();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "outpost");
            sim.Observe(group);

            for (int step = 0; step < 6; step++)
            {
                Begin(sim, step, true);
                sim.Tick();
                loops.OfType<PresentationLoop>().Single().LateTick();
                loops.OfType<UiLoop>().Single().LateTick();

                bool hasBag = step >= 2;
                bool hasSkills = step >= 3;
                Assert.That(Taught.Select(windows.CanOpen), Is.EqualTo(new[] { hasBag, hasBag, hasSkills, step >= 5 }), $"step {step + 1}, the stack");
                Assert.That(new[] { bar.InventoryButton, bar.StatsButton, bar.SkillsButton }.Select(button => button.gameObject.activeSelf), Is.EqualTo(new[] { hasBag, hasBag, hasSkills }), $"step {step + 1}, the bar");
                Assert.That(windows.TryOpen(WindowId.Skills, hero), Is.EqualTo(hasSkills));
            }
        }

        /// <summary>The wiki's button over the groups, and its key with it.</summary>
        [Test]
        public void Button_IsHiddenUntilItsTrainingStep()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1);
            using var rig = new PresentationRig();
            using var ui = new UiStage();
            ui.UseShippedWindows();
            using var container = new GameContainer(sim, rig, ui).Builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var panel = container.Resolve<GroupPanelView>();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "outpost");

            for (int step = 4; step < 7; step++)
            {
                Begin(sim, step, true);
                sim.Tick();
                loops.OfType<PresentationLoop>().Single().LateTick();
                loops.OfType<UiLoop>().Single().LateTick();

                Assert.That(panel.WikiButton.gameObject.activeSelf, Is.EqualTo(step >= 5), $"step {step + 1}");
            }
        }

        private void Begin(int step, bool isTaken)
        {
            Begin(_stage.Sim, step, isTaken);
            _stage.Refresh();
        }

        private void Begin(SimTestWorld sim, int step, bool isTaken)
        {
            var steps = _stage.Ui.Config.TrainingSteps;
            var completed = sim.EntityManager.GetBuffer<CompletedQuest>(sim.QuestLogEntity);
            completed.Clear();
            foreach (var done in steps.Take(step))
            {
                completed.Add(new CompletedQuest { QuestId = new ContentId(done.Quest.name) });
            }

            var active = sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity);
            active.Clear();
            if (isTaken)
            {
                active.Add(new ActiveQuest { QuestId = new ContentId(steps[step].Quest.name) });
            }
        }
    }
}
