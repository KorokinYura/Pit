using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    public sealed class PresentationLoopTests
    {
        [Test]
        public void Loop_SendsBothSliderEditsOncePerFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            var builder = new ContainerBuilder();
            new SimInstaller(sim.World).Install(builder);
            new PresentationInstaller(rig.Scene, rig.Config, rig.Catalog, TestSettings.Make()).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            using var container = builder.Build();
            var loop = container.Resolve<IReadOnlyList<ILateTickable>>().OfType<PresentationLoop>().Single();
            var heal = container.Resolve<HealThresholdEdits>();
            var search = container.Resolve<SearchRadiusEdits>();
            var hero = sim.Hire("hero", "warrior");

            heal.Want(hero, 30);
            search.Want(hero, 7f);
            loop.LateTick();
            Assert.That(sim.CountEntitiesWith<SetHealThresholdRequest>(), Is.EqualTo(1));
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));

            heal.Want(hero, 35);
            search.Want(hero, 8f);
            loop.LateTick();
            Assert.That(sim.CountEntitiesWith<SetHealThresholdRequest>(), Is.EqualTo(1), "none more in this tick");
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));

            sim.Tick();
            loop.LateTick();
            Assert.That(sim.CountEntitiesWith<SetHealThresholdRequest>(), Is.EqualTo(1), "the newest");
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));
        }
    }
}
