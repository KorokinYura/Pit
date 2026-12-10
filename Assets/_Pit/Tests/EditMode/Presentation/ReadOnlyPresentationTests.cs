using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    public sealed class ReadOnlyPresentationTests
    {
        private const int Ticks = 600;
        private const int KillTick = 100;

        [Test]
        public void PresentationAndDebugReads_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true), Is.EqualTo(RunWatchedField(withReads: false)));
        }

        /// <summary>A member dies while the loop runs and its body is drawn: the presentation still changes nothing.</summary>
        [Test]
        public void PresentationAndDebugReads_AMemberDiesAndItsBodyIsDrawn_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true, killsMember: true), Is.EqualTo(RunWatchedField(withReads: false, killsMember: true)));
        }

        /// <summary>
        /// A warrior on autobattle in the watched field; with reads, the whole presentation loop and the debug panel's
        /// reads run after every tick. The state hash at the end.
        /// </summary>
        private ulong RunWatchedField(bool withReads, bool killsMember = false)
        {
            using var sim = new SimTestWorld(seed: 3);
            using var rig = new PresentationRig();
            var config = ScriptableObject.CreateInstance<DevToolsConfig>();
            config.RefreshPerSecond = 4;
            config.RejectionCount = 10;
            var builder = new ContainerBuilder();
            new SimInstaller(sim.World).Install(builder);
            new PresentationInstaller(rig.Scene, rig.Config, rig.Catalog, new DisplaySettings()).Install(builder);
            using var container = builder.Build();
            try
            {
                var loop = container.Resolve<IReadOnlyList<ILateTickable>>().OfType<PresentationLoop>().Single();
                var reader = new DebugSnapshotReader(sim.World, new ContentKeys(sim.World), config);
                var draft = new GroupDraft();
                var hero = sim.Hire("hero", "warrior");
                var member = killsMember ? sim.Hire("member", "warrior") : Entity.Null;
                var group = killsMember ? sim.CreateGroup(hero, member) : sim.CreateGroup(hero);
                sim.SendGroup(group, "field");
                sim.Observe(group);
                DebugSnapshot? snapshot = null;
                for (int tick = 0; tick < Ticks; tick++)
                {
                    if (killsMember && tick == KillTick)
                    {
                        sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DamageRequest { Target = member, Amount = 100000 });
                    }

                    sim.Tick();
                    if (withReads)
                    {
                        loop.LateTick();
                        reader.CollectRejections();
                        snapshot = reader.Read();
                        draft.Sync(snapshot);
                    }
                }

                if (withReads)
                {
                    Assert.That(container.Resolve<UnitViews>().Visible.Count, Is.GreaterThan(0), "the views drew something");
                    Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(hero), "the hero was selected");
                    var heroRow = snapshot!.Characters[0];
                    Assert.That(heroRow.Xp > 0 || heroRow.Level > 1, Is.True, "the hero fought while read");
                    if (killsMember)
                    {
                        Assert.That(container.Resolve<Bodies>().Count, Is.EqualTo(1), "the dead member's body is drawn");
                    }
                }

                return new SimStateHasher().Hash(sim);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
