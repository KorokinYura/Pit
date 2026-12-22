using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Presentation;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Collections;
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
        public void Loop_SendsEverySliderEditOncePerFrame()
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

        /// <summary>
        /// The reactions come after the unit views: an enemy killed this tick flashes as the corpse it has just become, which
        /// starts clean.
        /// </summary>
        [Test]
        public void Loop_EnemyKilled_ItsCorpseFlashesInTheSameFrame()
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
            var units = container.Resolve<UnitViews>();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            var rat = sim.SpawnEnemy("rat", "field", new float2(12.5f, 12.5f));
            sim.Tick();
            loop.LateTick();
            Assert.That(units.TryGetView(rat, out var view), Is.True, "precondition: drawn alive");

            sim.RequestDamage(rat, 100000, source: hero);
            sim.Tick();
            loop.LateTick();

            Assert.That(units.CorpseCount, Is.EqualTo(1), "precondition: it fell");
            Assert.That(view!.Flash, Is.EqualTo(FlashKind.Enemy));
            Assert.That(view.Body.sharedMaterial, Is.Not.SameAs(view.OwnMaterial));
        }

        /// <summary>
        /// The effects come after the unit views and the tick's events: in the frame that first sees a killing blow its
        /// effects are drawn, at the feet of the corpse drawn in that frame.
        /// </summary>
        [Test]
        public void Loop_EnemyKilled_EffectsInTheSameFrame()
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
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            var rat = sim.SpawnEnemy("rat", "field", new float2(12.5f, 12.5f));
            sim.Tick();
            loop.LateTick();
            Assert.That(container.Resolve<UnitViews>().TryGetView(rat, out var view), Is.True, "precondition: drawn alive");

            sim.RequestDamage(rat, 100000, source: hero);
            sim.Tick();
            loop.LateTick();

            Assert.That(container.Resolve<HitEffects>().ActiveCount, Is.GreaterThan(0));
            var dust = rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>().Single(renderer => rig.Config.HitEffects.Dust.Frames.Contains(renderer.sprite));
            Assert.That(dust.transform.position, Is.EqualTo(view!.Root.transform.position));
        }

        /// <summary>The shake comes after the tick's events: the frame that first sees a crit already shakes, killing blow or not.</summary>
        [Test]
        public void Loop_Crit_ViewShakesInTheSameFrame()
        {
            using var sim = new SimTestWorld(decisions: false);
            using var rig = new PresentationRig();
            var settings = TestSettings.Make();
            settings.ShakeOnCrit = true;
            var builder = new ContainerBuilder();
            new SimInstaller(sim.World).Install(builder);
            new PresentationInstaller(rig.Scene, rig.Config, rig.Catalog, settings).Install(builder);
            builder.RegisterInstance<ISettingsStore>(new RecordingSettingsStore());
            builder.RegisterInstance(rig.NameColors);
            using var container = builder.Build();
            var loop = container.Resolve<IReadOnlyList<ILateTickable>>().OfType<PresentationLoop>().Single();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            var rat = sim.SpawnEnemy("rat", "field", new float2(12.5f, 12.5f));
            sim.Tick();
            loop.LateTick();
            Assert.That(rig.Scene.CameraOffset.Offset, Is.EqualTo(Vector3.zero), "precondition: at rest");

            sim.RequestDamage(rat, 100000, isCritical: true, source: hero);
            sim.Tick();
            loop.LateTick();

            Assert.That(rig.Scene.CameraOffset.Offset, Is.Not.EqualTo(Vector3.zero));
        }

        private (ThresholdKind Kind, int Percent)[] ThresholdsAsked(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SetThresholdRequest>());
            using var requests = query.ToComponentDataArray<SetThresholdRequest>(Allocator.Temp);
            return requests.ToArray().Select(request => (request.Kind, request.Percent)).ToArray();
        }
    }
}
