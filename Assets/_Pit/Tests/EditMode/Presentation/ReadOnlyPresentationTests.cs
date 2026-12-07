using System.Collections.Generic;
using NUnit.Framework;
using Pit.App;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Tests.Support;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.Tests.Presentation
{
    public sealed class ReadOnlyPresentationTests
    {
        private const int Ticks = 600;

        [Test]
        public void PresentationAndDebugReads_DoNotChangeSimulation()
        {
            Assert.That(RunWatchedField(withReads: true), Is.EqualTo(RunWatchedField(withReads: false)));
        }

        /// <summary>
        /// A warrior on autobattle in the watched field; with reads, the whole presentation loop and the debug panel's
        /// reads run after every tick. The state hash at the end.
        /// </summary>
        private ulong RunWatchedField(bool withReads)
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
                var loop = container.Resolve<IReadOnlyList<ILateTickable>>()[0];
                var reader = new DebugSnapshotReader(sim.World, new ContentKeys(sim.World), config);
                var draft = new GroupDraft();
                var group = sim.CreateGroup(sim.Hire("hero", "warrior"));
                sim.SendGroup(group, "field");
                sim.Observe(group);
                DebugSnapshot? snapshot = null;
                for (int tick = 0; tick < Ticks; tick++)
                {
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
                    Assert.That(container.Resolve<Selection>().Selected, Is.EqualTo(sim.FindCharacter("hero")), "the hero was selected");
                    var hero = snapshot!.Characters[0];
                    Assert.That(hero.Xp > 0 || hero.Level > 1, Is.True, "the hero fought while read");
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
