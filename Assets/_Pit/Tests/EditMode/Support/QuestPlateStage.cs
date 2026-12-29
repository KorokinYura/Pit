using System;
using System.Linq;
using System.Text.RegularExpressions;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Training;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shipped quest plate over the shipped training, its input started; nobody decides anything. A throw while building
    /// disposes what was built.
    /// </summary>
    public sealed class QuestPlateStage : IDisposable
    {
        private readonly BottomBarReader _bar = null!;

        public QuestPlateStage()
        {
            Panel = new GroupPanelStage(content: new ShippedContent().Create());
            try
            {
                _bar = new CharacterReads(Panel.Sim.World).CreateBar(Panel.Selection, Panel.Parts.Looks, Panel.Assets, Panel.Roster);
                Controller = Panel.CreatePlate(_bar);
                Panel.Controls.Start();
            }
            catch
            {
                Panel.Dispose();
                throw;
            }
        }

        public GroupPanelStage Panel { get; }

        public QuestPlateController Controller { get; } = null!;

        public QuestPlateView View => Panel.Plate;

        public SimTestWorld Sim => Panel.Sim;

        private TrainingStep[] Steps => Panel.Ui.Config.TrainingSteps;

        public void Dispose()
        {
            // The generated Dispose destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            Panel.Controls.Dispose();
            Panel.Dispose();
        }

        /// <summary>A watched group of warriors out in the outpost; the first is selected.</summary>
        public Entity[] Hire(int count = 1)
        {
            var group = Panel.CreateGroup(count, "outpost");
            Sim.Observe(group);
            return Enumerable.Range(0, count).Select(i => Panel.Member(group, i)).ToArray();
        }

        /// <summary>The quest log once this step is taken, with this progress; past the last one the training is over.</summary>
        public void Begin(int step, int4 progress = default)
        {
            var log = Log();
            log.Clear();
            if (step < Steps.Length)
            {
                log.Add(new ActiveQuest { QuestId = new ContentId(Steps[step].Quest.name), Progress = progress });
            }

            var completed = Sim.EntityManager.GetBuffer<CompletedQuest>(Sim.QuestLogEntity);
            completed.Clear();
            foreach (var done in Steps.Take(step))
            {
                completed.Add(new CompletedQuest { QuestId = new ContentId(done.Quest.name) });
            }
        }

        public DynamicBuffer<ActiveQuest> Log()
        {
            return Sim.EntityManager.GetBuffer<ActiveQuest>(Sim.QuestLogEntity);
        }

        public void Frame()
        {
            Panel.Refresh();
            _bar.Read();
            Controller.Refresh();
        }

        /// <summary>What the shown controls say, from the top.</summary>
        public string[] ShownWords()
        {
            return View.Controls.Where(row => row.gameObject.activeSelf).Select(row => row.Words.text).ToArray();
        }

        /// <summary>The shown objectives with their counters, from the top.</summary>
        public (string Words, string Counter)[] ShownObjectives()
        {
            return View.Objectives.Where(row => row.gameObject.activeSelf).Select(row => (row.Words.text, row.Counter.text)).ToArray();
        }
    }
}
