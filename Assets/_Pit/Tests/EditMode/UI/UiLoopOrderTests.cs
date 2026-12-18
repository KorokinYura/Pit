using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Quests;
using Pit.UI.Windowing;
using VContainer;
using UnityEngine;
using VContainer.Unity;

namespace Pit.Tests.UI
{
    public sealed class UiLoopOrderTests
    {
        /// <summary>VContainer documents no order between late tickables but the registration's, so it is pinned here, by type.</summary>
        [Test]
        public void UiLoop_RunsAfterPresentationLoop()
        {
            var loops = LoopsOf<ILateTickable>();

            Assert.That(loops, Has.Member(typeof(PresentationLoop)).And.Member(typeof(UiLoop)));
            Assert.That(loops.IndexOf(typeof(UiLoop)), Is.GreaterThan(loops.IndexOf(typeof(PresentationLoop))));
        }

        /// <summary>They take a press before the EventSystem hands it to the pressed control: VContainer ticks before the scripts' Update.</summary>
        [Test]
        public void PressReaders_RunInUpdate()
        {
            Assert.That(LoopsOf<ITickable>(), Has.Member(typeof(WindowFocus)).And.Member(typeof(ItemCardDismissal)));
        }

        /// <summary>The UI names the keys in its tooltips at its start, which needs the input actions started first.</summary>
        [Test]
        public void UiStart_AfterTheInputStart()
        {
            var starts = LoopsOf<IStartable>();

            Assert.That(starts, Has.Member(typeof(Controls)).And.Member(typeof(UiLoop)));
            Assert.That(starts.IndexOf(typeof(UiLoop)), Is.GreaterThan(starts.IndexOf(typeof(Controls))));
        }

        /// <summary>One set of the content's facts, read by the UI loop, for every tooltip.</summary>
        [Test]
        public void ContentFacts_OneForTheWholeUi_ReadByTheLoop()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            var builder = new ContainerBuilder();
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, TestSettings.Make(), stage.Config, stage.Canvas).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            using var container = builder.Build();
            var facts = container.Resolve<ContentFacts>();
            Assert.That(container.Resolve<ContentFacts>(), Is.SameAs(facts));
            Assert.That(facts.Skill(new ContentId("battle_cry")), Is.Empty, "nothing before the first frame");

            container.Resolve<IReadOnlyList<ILateTickable>>().OfType<UiLoop>().Single().LateTick();

            Assert.That(facts.Skill(new ContentId("battle_cry")), Is.Not.Empty);
        }

        /// <summary>
        /// One quests read for the window and the panel's mark, read by the UI loop before either draws: a quest made ready
        /// shows on both in the frame that read it, and the mark shows with the window closed too.
        /// </summary>
        [Test]
        public void QuestsReader_SyncedOnce_BeforeWindowsAndPanel()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new ContainerBuilder();
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, TestSettings.Make(), stage.Config, stage.Canvas).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            using var container = builder.Build();
            var reader = container.Resolve<QuestsReader>();
            Assert.That(container.Resolve<QuestsReader>(), Is.SameAs(reader), "one for the whole UI");
            var loop = container.Resolve<IReadOnlyList<ILateTickable>>().OfType<UiLoop>().Single();
            var mark = container.Resolve<GroupPanelView>().QuestsMark;
            var hero = sim.Hire("hero", "warrior");
            sim.Tick();
            loop.LateTick();
            Assert.That(reader.Snapshot.Value.Available, Is.Not.Empty, "read by the loop");
            Assert.That(mark.gameObject.activeSelf, Is.False);

            sim.SetLevel(hero, 3);
            sim.TakeQuest("veteran");
            sim.Tick();
            uint version = reader.Snapshot.Version;
            loop.LateTick();
            Assert.That(reader.Snapshot.Version, Is.EqualTo(version + 1), "read once");
            Assert.That(mark.gameObject.activeSelf, Is.True, "the panel drew the read of its frame, the window closed");

            var windows = container.Resolve<WindowStack>();
            windows.Open(WindowId.Quests);
            var view = stage.Canvas.GetComponentsInChildren<QuestsView>().Single();
            sim.TakeQuest("rat_hunt");
            sim.Tick();
            loop.LateTick();
            Assert.That(view.Count.text, Is.EqualTo("Taken 2/5"), "the window drew the read of its frame");
        }

        /// <summary>
        /// The game's installer has the load's status (SimInstaller's); without the save's session nothing finishes it, so a
        /// container without one never opens the tavern by itself, in a world with no character.
        /// </summary>
        [Test]
        public void WithoutSaveSession_LoadNeverDone_TavernNeverOpensByItself()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new ContainerBuilder();
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, TestSettings.Make(), stage.Config, stage.Canvas).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            for (int i = 0; i < 3; i++)
            {
                sim.Tick();
                foreach (var loop in loops)
                {
                    loop.LateTick();
                }
            }

            Assert.That(container.Resolve<LoadStatus>().IsDone, Is.False);
            Assert.That(container.Resolve<RosterReader>().Snapshot.Value.CharacterCount, Is.Zero, "precondition: no character");
            Assert.That(container.Resolve<WindowStack>().IsOpen(WindowId.Tavern), Is.False);
        }

        /// <summary>The types of the game's entry points of one kind, in order.</summary>
        private List<Type> LoopsOf<T>() where T : class
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            var builder = new ContainerBuilder();
            // What PitLifetimeScope installs.
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, TestSettings.Make(), stage.Config, stage.Canvas).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            using var container = builder.Build();
            return container.Resolve<IReadOnlyList<T>>().Select(loop => loop.GetType()).ToList();
        }
    }
}
