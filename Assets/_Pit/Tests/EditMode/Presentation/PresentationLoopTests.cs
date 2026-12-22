using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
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
            builder.RegisterInstance(rig.NameColors);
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

        /// <summary>
        /// One frame with Alt held: the key is read before the names are drawn, and after the watched location; the icons are
        /// drawn before the names, which keep clear of them.
        /// </summary>
        [Test]
        public void Loop_AltHeld_NamesTheLootInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            using var input = new EditModeInput();
            var builder = new ContainerBuilder();
            new SimInstaller(sim.World).Install(builder);
            new PresentationInstaller(rig.Scene, rig.Config, rig.Catalog, TestSettings.Make()).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            builder.RegisterInstance(rig.NameColors);
            // The generated Dispose, which the container calls, destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            using var container = builder.Build();
            var loop = container.Resolve<IReadOnlyList<ILateTickable>>().OfType<PresentationLoop>().Single();
            var labels = container.Resolve<LootLabels>();
            container.Resolve<Controls>().Start();
            var place = new float2(12.5f, 12.5f);
            var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
            sim.SendGroup(group, "field");
            sim.Observe(group);
            sim.Tick();
            sim.DropItem("rat_tail", 1, "field", place);
            // Up the screen, where the first one's name would stand.
            sim.DropItem("rat_tail", 1, "field", place + 0.5f);
            rig.Scene.Camera.transform.position = rig.Scene.ViewRoot.TransformPoint(new IsoProjection(rig.Scene).ToView(place)) + new Vector3(0f, 0f, -10f);

            input.Press(Key.LeftAlt);
            loop.LateTick();

            Assert.That(labels.Count, Is.EqualTo(2));
            var sprites = rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>();
            var icons = sprites.Where(sprite => sprite.name == "Icon").ToList();
            Assert.That(icons, Has.Count.EqualTo(2), "precondition: both icons drawn");
            foreach (var plate in sprites.Where(sprite => sprite.name == "Plate"))
            {
                Assert.That(icons.Any(icon => icon.bounds.Intersects(plate.bounds)), Is.False, "a name covers an icon");
            }
        }
    }
}
