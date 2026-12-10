using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation;
using Pit.Presentation.Settings;
using Pit.Tests.Support;
using Pit.UI;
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
            using var sim = new SimTestWorld();
            using var rig = new PresentationRig();
            using var stage = new UiStage();
            var builder = new ContainerBuilder();
            // What PitLifetimeScope installs.
            new GameInstaller(sim.World, rig.Scene, rig.Config, rig.Catalog, new DisplaySettings(), stage.Config, stage.Canvas).Install(builder);
            using var container = builder.Build();

            var loops = container.Resolve<IReadOnlyList<ILateTickable>>().Select(loop => loop.GetType()).ToList();

            Assert.That(loops, Has.Member(typeof(PresentationLoop)).And.Member(typeof(UiLoop)));
            Assert.That(loops.IndexOf(typeof(UiLoop)), Is.GreaterThan(loops.IndexOf(typeof(PresentationLoop))));
        }
    }
}
