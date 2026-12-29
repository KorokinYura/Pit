using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.NewGame;
using Pit.UI.Quests;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using VContainer;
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
            var builder = new GameContainer(sim, rig, stage).Builder;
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
            var builder = new GameContainer(sim, rig, stage).Builder;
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
        /// container without one never opens the creation screen, in a world with no character.
        /// </summary>
        [Test]
        public void WithoutSaveSession_LoadNeverDone_NoCreationScreen()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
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
            Assert.That(container.Resolve<NewGameScreen>().IsOpen, Is.False);
        }

        /// <summary>A new game's first frame after the load shows the creation screen, drawn, and no window.</summary>
        [Test]
        public void LoadDone_NoCharacter_CreationScreenDrawn_TavernClosed()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            container.Resolve<LoadStatus>().Finish(true);
            sim.Tick();
            foreach (var loop in loops)
            {
                loop.LateTick();
            }

            var screen = container.Resolve<NewGameScreen>();
            Assert.That(screen.IsOpen, Is.True);
            Assert.That(screen.View!.Name.Text, Is.Not.Empty, "drawn the same frame");
            Assert.That(container.Resolve<WindowStack>().IsOpen(WindowId.Tavern), Is.False);
        }

        /// <summary>Until the save is loaded nothing says what the player may see: the interface is there but neither drawn nor clicked.</summary>
        [Test]
        public void BeforeTheLoad_TheInterfaceIsHidden()
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var shown = stage.Canvas.GetComponent<CanvasGroup>();
            Assert.That((shown.alpha, shown.blocksRaycasts), Is.EqualTo((0f, false)), "from the first frame on");
            Frame();
            Assert.That((shown.alpha, shown.blocksRaycasts), Is.EqualTo((0f, false)));

            container.Resolve<LoadStatus>().Finish(true);
            Frame();
            Assert.That(container.Resolve<NewGameScreen>().IsOpen, Is.True, "it covers what is shown now");
            Assert.That((shown.alpha, shown.blocksRaycasts), Is.EqualTo((1f, true)));

            void Frame()
            {
                sim.Tick();
                foreach (var loop in loops)
                {
                    loop.LateTick();
                }
            }
        }

        /// <summary>
        /// The game's own readers of the keys, with a selected character in its location, so that each key has something to do:
        /// nothing happens while a screen covers the game, and it does without one.
        /// </summary>
        [Test]
        public void ScreenOverTheGame_ItsKeysDoNothing([Values(Key.G, Key.I, Key.Digit1, Key.Space)] Key key)
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            using var input = new EditModeInput();
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            stage.UseShippedWindows();
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            var loops = container.Resolve<IReadOnlyList<ILateTickable>>();
            var world = container.Resolve<IReadOnlyList<ITickable>>().OfType<WorldInput>().Single();
            var controls = container.Resolve<Controls>();
            var windows = container.Resolve<WindowStack>();
            var aiming = container.Resolve<Aiming>();
            controls.Start();
            var hero = sim.Hire("Mira", "warrior");
            sim.SetControlMode(hero, ControlMode.Manual);
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            sim.Observe(group);
            sim.Tick();
            Frame();
            Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(hero), "precondition");
            var before = State();

            controls.OpenScreen();
            input.Press(key);
            Frame();
            Assert.That(State(), Is.EqualTo(before), "under the screen");
            input.Release();

            controls.CloseScreen();
            input.Press(key);
            Frame();
            Assert.That(State(), Is.Not.EqualTo(before), "the key does something");
            input.Release();

            void Frame()
            {
                world.Tick();
                foreach (var loop in loops)
                {
                    loop.LateTick();
                }
            }

            // The windows a key opens, the orders it sends and the skill it aims.
            (bool Groups, bool Inventory, int Modes, int Uses, bool IsAiming) State()
            {
                return (windows.IsOpen(WindowId.Groups), windows.IsOpen(WindowId.Inventory, hero), sim.CountEntitiesWith<SetControlModeRequest>(), sim.CountEntitiesWith<UseSkillBarSlotRequest>(), aiming.IsOn);
            }
        }

        /// <summary>The types of the game's entry points of one kind, in order.</summary>
        private List<Type> LoopsOf<T>() where T : class
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            // What PitLifetimeScope installs.
            var builder = new GameContainer(sim, rig, stage).Builder;
            using var container = builder.Build();
            return container.Resolve<IReadOnlyList<T>>().Select(loop => loop.GetType()).ToList();
        }
    }
}
