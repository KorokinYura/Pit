using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Windowing;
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
            var builder = new ContainerBuilder();
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, new DisplaySettings(), stage.Config, stage.Canvas).Install(builder);
            using var container = builder.Build();
            var facts = container.Resolve<ContentFacts>();
            Assert.That(container.Resolve<ContentFacts>(), Is.SameAs(facts));
            Assert.That(facts.Skill(new ContentId("battle_cry")), Is.Empty, "nothing before the first frame");

            container.Resolve<IReadOnlyList<ILateTickable>>().OfType<UiLoop>().Single().LateTick();

            Assert.That(facts.Skill(new ContentId("battle_cry")), Is.Not.Empty);
        }

        /// <summary>The types of the game's entry points of one kind, in order.</summary>
        private List<Type> LoopsOf<T>() where T : class
        {
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            var builder = new ContainerBuilder();
            // What PitLifetimeScope installs.
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, new DisplaySettings(), stage.Config, stage.Canvas).Install(builder);
            using var container = builder.Build();
            return container.Resolve<IReadOnlyList<T>>().Select(loop => loop.GetType()).ToList();
        }
    }
}
