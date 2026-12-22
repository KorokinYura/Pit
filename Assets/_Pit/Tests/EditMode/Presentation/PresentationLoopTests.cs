using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    public sealed class PresentationLoopTests
    {
        [Test]
        public void Loop_SendsEverySliderEditOncePerFrame()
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
            var mana = container.Resolve<ManaThresholdEdits>();
            var search = container.Resolve<SearchRadiusEdits>();
            var hero = sim.Hire("hero", "warrior");

            heal.Want(hero, 30);
            mana.Want(hero, 20);
            search.Want(hero, 7f);
            loop.LateTick();
            Assert.That(ThresholdsAsked(sim), Is.EquivalentTo(new[] { (ThresholdKind.Heal, 30), (ThresholdKind.Mana, 20) }));
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));

            heal.Want(hero, 35);
            mana.Want(hero, 25);
            search.Want(hero, 8f);
            loop.LateTick();
            Assert.That(ThresholdsAsked(sim), Has.Length.EqualTo(2), "none more in this tick");
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));

            sim.Tick();
            loop.LateTick();
            Assert.That(ThresholdsAsked(sim), Is.EquivalentTo(new[] { (ThresholdKind.Heal, 35), (ThresholdKind.Mana, 25) }), "the newest");
            Assert.That(sim.CountEntitiesWith<SetSearchRadiusRequest>(), Is.EqualTo(1));
        }

        private (ThresholdKind Kind, int Percent)[] ThresholdsAsked(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SetThresholdRequest>());
            using var requests = query.ToComponentDataArray<SetThresholdRequest>(Allocator.Temp);
            return requests.ToArray().Select(request => (request.Kind, request.Percent)).ToArray();
        }
    }
}
